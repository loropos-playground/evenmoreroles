using System.Collections.Generic;
using HarmonyLib;
using Hazel;
using UnityEngine;

namespace EvenMoreRoles.Roles;

/// <summary>
/// Kill d'un joueur qui n'était pas Imposteur au début : Shérif, Voleur, recruté du Solitaire. Son jeu garde l'équipe reçue au début
/// de la partie et ne lui donne pas de Kill Button. Sans le mod, il caresse son pet pour tuer le joueur le plus proche.
/// Avec le mod, il a un vrai bouton, dessiné ici. L'hôte garde le cooldown et vérifie tout.
/// </summary>
[HarmonyPatch]
internal static class PetKill
{
    private const float TimeBetweenUpdates = 0.25f;
    private const string Source = "pet-kill";

    private sealed class Timer
    {
        public float ReadyAt;
        public bool CanUse;
        public bool Announced;
    }

    // Chez l'hôte, pour chaque joueur concerné.
    private static readonly Dictionary<byte, Timer> Timers = new();
    private static bool _wasPaused;
    private static float _nextUpdate;

    // Chez le joueur local qui a le mod.
    private static bool _mine;
    private static float _myReadyAt;
    private static float _myCooldown = 1f;
    private static bool _drawn;

    /// <summary>Vrai si un rôle activé peut en avoir besoin : tout le monde reçoit alors un pet, pour ne pas désigner ce joueur.</summary>
    public static bool IsNeeded => System.Array.Exists(CustomRoles.All, role => role.Enabled.Enabled && (role.KillsWithPet || role is Loner));

    /// <summary>Vrai si ce joueur tue avec son pet, ou avec le bouton du mod.</summary>
    public static bool IsUser(byte playerId) => CustomRoles.IsConverted(playerId) || CustomRoles.Of(playerId)?.KillsWithPet == true;

    [HarmonyPostfix, HarmonyPatch(typeof(ShipStatus), nameof(ShipStatus.Start))]
    private static void OnGameStart()
    {
        Timers.Clear();
        _wasPaused = _mine = _drawn = false;
    }

    // ---------------------------------------------------------------- chez l'hôte

    [HarmonyPostfix, HarmonyPatch(typeof(HudManager), nameof(HudManager.Update))]
    private static void Update()
    {
        if (!GameState.AmHost || !GameState.InGame || !CustomRoles.IsIntroEnded || Time.time < _nextUpdate && _nextUpdate - Time.time < 1f) return;
        _nextUpdate = Time.time + TimeBetweenUpdates;

        var paused = StatusLine.IsPaused;
        var restarts = _wasPaused && !paused; // Comme le Kill Button, après chaque réunion.
        _wasPaused = paused;
        if (paused) return;

        foreach (var player in PlayerControl.AllPlayerControls)
        {
            if (player == null) continue;
            var id = player.PlayerId;
            if (!KillPower.IsAlive(player) || !IsUser(id))
            {
                if (Timers.Remove(id)) Tell(player, false, 0f);
                continue;
            }

            if (!Timers.TryGetValue(id, out var timer))
            {
                Timers[id] = timer = new Timer();
                Restart(player);
            }
            else if (restarts) Restart(player);

            var canUse = CanUse(id);
            if (canUse != timer.CanUse)
            {
                timer.CanUse = canUse;
                Tell(player, canUse, timer.ReadyAt);
            }

            if (timer.Announced || !canUse || Time.time < timer.ReadyAt) continue;
            timer.Announced = true;
            StatusLine.Notify(player, "Prêt à tuer : caresse ton pet", Source, onScreen: false);
        }
    }

    private static bool CanUse(byte id) => CustomRoles.Of(id) is not { KillsWithPet: true } role || role.CanKillNow;

    private static float CooldownOf(byte id) => CustomRoles.Of(id)?.KillCooldown ?? GameManager.Instance.LogicOptions.GetKillCooldown();

    /// <summary>Le cooldown repart en entier.</summary>
    public static void Restart(PlayerControl player)
    {
        if (!Timers.TryGetValue(player.PlayerId, out var timer)) return;
        timer.ReadyAt = Time.time + CooldownOf(player.PlayerId);
        timer.Announced = false;
        Tell(player, timer.CanUse, timer.ReadyAt);
    }

    private static void Tell(PlayerControl player, bool canUse, float readyAt)
    {
        if (player.Data == null || player.Data.Disconnected) return;
        var left = Mathf.Max(0f, readyAt - Time.time);
        var cooldown = CooldownOf(player.PlayerId);
        if (player.AmOwner) Show(canUse, left, cooldown);
        else
            ModRpc.SendFromHost(ModRpc.Kind.PetKill, writer =>
            {
                writer.Write(canUse);
                writer.Write(left);
                writer.Write(cooldown);
            }, player.OwnerId);
    }

    private static void Use(PlayerControl killer)
    {
        if (!KillPower.IsAlive(killer) || !IsUser(killer.PlayerId) || StatusLine.IsPaused || MeetingHud.Instance != null) return;
        if (!Timers.TryGetValue(killer.PlayerId, out var timer) || !CanUse(killer.PlayerId) || Time.time < timer.ReadyAt)
        {
            Plugin.Logger.LogInfo($"Kill avec le pet refusé : {killer.PlayerId}, pas prêt");
            return;
        }

        var target = FindTarget(killer);
        if (target == null)
        {
            Plugin.Logger.LogInfo($"Kill avec le pet refusé : {killer.PlayerId}, personne à portée");
            return;
        }

        Plugin.Logger.LogInfo($"Kill avec le pet : {killer.PlayerId} vise {target.PlayerId}");
        killer.CheckMurder(target); // Comme un clic sur Kill : bouclier anti T1, puis pouvoir du rôle.
        Restart(killer);
    }

    /// <summary>Le joueur le plus proche à portée de kill, sans les alliés d'un Imposteur.</summary>
    private static PlayerControl? FindTarget(PlayerControl killer)
    {
        PlayerControl? closest = null;
        var isImpostor = CustomRoles.IsImpostor(killer.Data);
        var distance = GameManager.Instance.LogicOptions.GetKillDistance();
        var position = killer.GetTruePosition();
        foreach (var other in PlayerControl.AllPlayerControls)
        {
            if (!KillPower.IsAlive(other) || other.PlayerId == killer.PlayerId || other.inVent || other.inMovingPlat) continue;
            if (isImpostor && (CustomRoles.IsImpostor(other.Data) || DoubleAgent.Fools(other.Data, killer.Data))) continue;
            var otherPosition = other.GetTruePosition();
            var away = Vector2.Distance(position, otherPosition);
            if (away > distance || PhysicsHelpers.AnythingBetween(position, otherPosition, Constants.ShipAndObjectsMask, false)) continue;
            closest = other;
            distance = away;
        }

        return closest;
    }

    // Le jeu envoie la place du joueur et celle de son pet. Le bouton du mod envoie deux fois la même : l'hôte ne montre alors pas de caresse.
    [HarmonyPrefix, HarmonyPatch(typeof(PlayerPhysics), nameof(PlayerPhysics.HandleRpc))]
    private static bool OnPet(PlayerPhysics __instance, byte callId, MessageReader reader)
    {
        if (callId != (byte)RpcCalls.Pet || !GameState.AmHost || !GameState.InGame) return true;
        var start = reader.Position;
        var isButton = NetHelpers.ReadVector2(reader) == NetHelpers.ReadVector2(reader);
        reader.Position = start;
        if (__instance.myPlayer != null) Use(__instance.myPlayer);
        return !isButton;
    }

    // ---------------------------------------------------------------- avec le mod

    public static void Read(MessageReader reader) => Show(reader.ReadBoolean(), reader.ReadSingle(), reader.ReadSingle());

    private static void Show(bool canUse, float left, float cooldown)
    {
        _mine = canUse;
        _myReadyAt = Time.time + left;
        _myCooldown = Mathf.Max(0.1f, cooldown);
    }

    [HarmonyPostfix, HarmonyPatch(typeof(HudManager), nameof(HudManager.Update))]
    private static void DrawButton(HudManager __instance)
    {
        var me = PlayerControl.LocalPlayer;
        var button = __instance.KillButton;
        if (me == null || button == null || !_mine && !_drawn) return;
        var visible = _mine && GameState.InGame && KillPower.IsAlive(me) && MeetingHud.Instance == null && __instance.ReportButton.gameObject.activeSelf;
        if (!visible)
        {
            if (_drawn) button.ToggleVisible(false);
            _drawn = false;
            return;
        }

        _drawn = true;
        if (!button.gameObject.activeSelf) button.ToggleVisible(true);
        button.SetCoolDown(Mathf.Max(0f, _myReadyAt - Time.time), _myCooldown);
        button.SetTarget(me.CanMove ? FindTarget(me) : null);
        // Le jeu réserve sa touche aux Imposteurs. Pendant l'écriture d'un message, CanMove est faux.
        if (me.CanMove && Input.GetKeyDown(KeyCode.Q)) Click(button);
    }

    [HarmonyPrefix, HarmonyPatch(typeof(KillButton), nameof(KillButton.DoClick))]
    private static bool OnButton(KillButton __instance)
    {
        if (!_drawn) return true;
        Click(__instance);
        return false;
    }

    private static void Click(KillButton button)
    {
        var me = PlayerControl.LocalPlayer;
        if (!me.CanMove || button.currentTarget == null || Time.time < _myReadyAt) return;
        if (GameState.AmHost)
        {
            Use(me);
            return;
        }

        // Le message d'une caresse, envoyé seulement à l'hôte : les autres ne voient rien.
        _myReadyAt = Time.time + 1f; // Le temps que l'hôte réponde.
        var writer = AmongUsClient.Instance.StartRpcImmediately(me.MyPhysics.NetId, (byte)RpcCalls.Pet, SendOption.Reliable, AmongUsClient.Instance.HostId);
        NetHelpers.WriteVector2(me.GetTruePosition(), writer);
        NetHelpers.WriteVector2(me.GetTruePosition(), writer);
        AmongUsClient.Instance.FinishRpcImmediately(writer);
    }
}
