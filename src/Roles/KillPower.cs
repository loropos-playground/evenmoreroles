using System.Collections.Generic;
using AmongUs.GameOptions;
using HarmonyLib;
using Hazel;
using InnerNet;
using UnityEngine;

namespace EvenMoreRoles.Roles;

/// <summary>
/// Pouvoirs lancés avec le Kill Button. L'hôte valide chaque kill : il peut donc remplacer celui d'un joueur sans mod.
/// Avec le mod, le bouton porte aussi le nom du pouvoir.
/// </summary>
[HarmonyPatch]
internal static class KillPower
{
    // Chez l'hôte.
    private static readonly Dictionary<byte, string> Labels = new();
    private static byte? _realKiller;

    // Heure à partir de laquelle un joueur peut retuer. En temps réel : le temps du jeu prend du retard quand l'image se fige.
    private static readonly Dictionary<byte, float> ReadyToKillAt = new();
    private const float CooldownMargin = 1f;

    // Chez chaque joueur qui a le mod : le texte de son propre bouton.
    private static string _myLabel = "";

    /// <summary>Texte d'un kill normal : le bouton garde alors le dessin du jeu.</summary>
    public const string NormalLabel = "Tuer";

    /// <summary>Le texte envoyé par l'hôte pour le bouton du joueur local.</summary>
    public static string MyLabel => _myLabel;

    public static bool IsLabelNormal => _myLabel is "" or NormalLabel;

    [HarmonyPostfix, HarmonyPatch(typeof(ShipStatus), nameof(ShipStatus.Start))]
    private static void OnGameStart()
    {
        Labels.Clear();
        ReadyToKillAt.Clear();
        _myLabel = "";
    }

    // Après le bouclier anti T1, qui a pu refuser ce kill : toutes les vérifications sont appelées même dans ce cas.
    [HarmonyPrefix, HarmonyPriority(Priority.Low), HarmonyPatch(typeof(PlayerControl), nameof(PlayerControl.CheckMurder))]
    private static bool OnClick(PlayerControl __instance, PlayerControl target, bool __runOriginal)
    {
        if (!__runOriginal || !GameState.AmHost || !GameState.InGame) return true;
        // Un converti est peut-être encore Coéquipier pour le jeu de son allié : le kill est refusé, sans cooldown.
        if (target != null && target.PlayerId != __instance.PlayerId && target.Data != null && CustomRoles.IsImpostor(__instance.Data) && CustomRoles.IsImpostor(target.Data))
        {
            Plugin.Logger.LogInfo($"Kill refusé : {__instance.PlayerId} et {target.PlayerId} sont alliés");
            __instance.isKilling = false;
            ReleaseButton(__instance, target);
            return false;
        }

        if (target != null && Couple.AreLovers(__instance.PlayerId, target.PlayerId))
        {
            Plugin.Logger.LogInfo($"Kill refusé : {__instance.PlayerId} et {target.PlayerId} sont en couple");
            __instance.isKilling = false;
            ReleaseButton(__instance, target);
            StatusLine.Notify(__instance, "Tu ne peux pas tuer ton amoureux", "couple.refus");
            return false;
        }

        // Le jeu croit celui qui tue sur parole : deux clics rapprochés feraient deux morts avant que son cooldown ne reparte.
        if (target != null && ReadyToKillAt.TryGetValue(__instance.PlayerId, out var readyAt) && Time.realtimeSinceStartup < readyAt)
        {
            Plugin.Logger.LogInfo($"{Time.time:0.0} s : kill refusé, {__instance.PlayerId} vise {target.PlayerId} mais son cooldown finit dans {readyAt - Time.realtimeSinceStartup:0.0} s");
            __instance.isKilling = false;
            ReleaseButton(__instance, target);
            return false;
        }

        var role = CustomRoles.Of(__instance.PlayerId);
        if (role is not { ReplacesKill: true } && !CustomRoles.IsConverted(__instance.PlayerId)) return true;

        __instance.isKilling = false;
        PetKill.Restart(__instance);
        if (!CanTarget(__instance, target)) __instance.RpcMurderPlayer(target, false);
        else if (role is { ReplacesKill: true }) role.OnKillClick(__instance, target!);
        else __instance.RpcMurderPlayer(target, true); // Le jeu refuserait le kill d'un joueur qu'il croit Coéquipier.
        return false;
    }

    [HarmonyPostfix, HarmonyPatch(typeof(PlayerControl), nameof(PlayerControl.MurderPlayer))]
    private static void OnMurder(PlayerControl __instance, PlayerControl target, MurderResultFlags resultFlags)
    {
        if (!GameState.AmHost || !GameState.InGame || target == null || (resultFlags & MurderResultFlags.Succeeded) == 0) return;
        Plugin.Logger.LogInfo($"{Time.time:0.0} s : {KillerId(__instance)} tue {target.PlayerId}");
        if (__instance.PlayerId == target.PlayerId) return; // Une mort à distance : le bouton du tueur n'a pas servi.
        var cooldown = CustomRoles.Of(__instance.PlayerId)?.KillCooldown ?? GameManager.Instance.LogicOptions.GetKillCooldown();
        ReadyToKillAt[__instance.PlayerId] = Time.realtimeSinceStartup + cooldown - CooldownMargin;
    }

    // Une réunion relance le cooldown de chacun, parfois plus court que celui du dernier kill.
    [HarmonyPostfix, HarmonyPatch(typeof(MeetingHud), nameof(MeetingHud.Start))]
    private static void OnMeetingStart()
    {
        ReadyToKillAt.Clear();
        if (GameState.AmHost) Plugin.Logger.LogInfo($"{Time.time:0.0} s : début de la réunion");
    }

    private static bool CanTarget(PlayerControl killer, PlayerControl? target) =>
        IsAlive(killer) && IsAlive(target) && !target!.inVent && !target.inMovingPlat && !StatusLine.IsPaused && MeetingHud.Instance == null;

    // Distances de kill du jeu : courte, moyenne et longue.
    private static readonly float[] Distances = { 1f, 1.8f, 2.5f };

    /// <summary>Distance de kill d'un réglage qui va de 1 (courte) à 3 (longue).</summary>
    public static float DistanceOf(Settings.Setting choice) => Distances[(int)choice.Value - 1];

    public static bool IsAlive(PlayerControl? player) =>
        player != null && player.Data != null && !player.Data.IsDead && !player.Data.Disconnected;

    /// <summary>Vrai sur une échelle ou une plateforme : un corps y serait hors d'atteinte.</summary>
    public static bool IsInTransit(PlayerControl player) => player.onLadder || player.inMovingPlat;

    /// <summary>Le joueur meurt sur place, sans que son tueur bouge ni soit montré. Les statistiques gardent le vrai tueur.</summary>
    public static void KillFromAfar(byte killer, PlayerControl victim)
    {
        _realKiller = killer;
        try { victim.RpcMurderPlayer(victim, true); }
        finally { _realKiller = null; }
    }

    /// <summary>Vrai le temps d'une mort sans corps qui n'est pas une éjection.</summary>
    public static bool IsKillingWithoutBody { get; private set; }

    /// <summary>
    /// Le joueur meurt sans animation ni corps : un corps laissé en réunion pourrait être signalé ensuite.
    /// Pour le jeu, c'est une éjection. Les statistiques gardent le tueur.
    /// </summary>
    public static void KillWithoutBody(byte killer, PlayerControl victim)
    {
        Stats.GameTracker.OnKillWithoutBody(killer, victim.PlayerId);
        IsKillingWithoutBody = true;
        try { victim.Exiled(); }
        finally { IsKillingWithoutBody = false; }

        var writer = AmongUsClient.Instance.StartRpcImmediately(victim.NetId, (byte)RpcCalls.Exiled, SendOption.Reliable);
        AmongUsClient.Instance.FinishRpcImmediately(writer);
        Later.Run(0.5f, () =>
        {
            if (victim != null && victim.Data is { Disconnected: false, Role: not null } && !RoleManager.IsGhostRole(victim.Data.Role.Role))
                RoleManager.Instance.AssignRoleOnDeath(victim, false);
        });
    }

    /// <summary>Même chose en réunion : son vote disparaît, et ceux qui ont voté pour lui revotent.</summary>
    public static void KillInMeeting(byte killer, PlayerControl victim)
    {
        KillWithoutBody(killer, victim);
        var meeting = MeetingHud.Instance;
        if (meeting == null) return;
        foreach (var area in meeting.playerStates)
        {
            if (area == null) continue;
            if (area.PlayerId.Value == victim.PlayerId)
            {
                area.UnsetVote();
                area.SetDead(true);
            }
            else if (!area.AmDead && area.DidVote && area.VotedForId.Value == victim.PlayerId)
            {
                area.UnsetVote();
                meeting.RpcClearVote(area.PlayerId);
            }
        }

        meeting.SetDirtyBit(1); // Envoie l'état des cases à tous les joueurs.
        Later.Run(0.5f, () =>
        {
            var current = MeetingHud.Instance;
            if (current != null && current.CurrentState is not (MeetingHud.MeetingStates.Results or MeetingHud.MeetingStates.Proceeding)) current.CheckForEndVoting();
        });
    }

    /// <summary>L'amoureux d'un joueur mort le suit. Ce n'est le kill de personne : l'Appât et les statistiques n'y voient aucun tueur.</summary>
    public static void KillWithLover(PlayerControl victim, bool inMeeting, bool leavesBody)
    {
        Plugin.Logger.LogInfo($"Couple : {victim.PlayerId} suit son amoureux, {(inMeeting ? "en réunion" : leavesBody ? "avec un corps" : "sans corps")}");
        Stats.GameTracker.OnLoverDeath(victim.PlayerId);
        if (inMeeting) KillInMeeting(victim.PlayerId, victim);
        else if (leavesBody) KillFromAfar(victim.PlayerId, victim);
        else KillWithoutBody(victim.PlayerId, victim);
    }

    public static byte KillerId(PlayerControl shownKiller) => _realKiller ?? shownKiller.PlayerId;

    /// <summary>Rend le bouton tout de suite, sans cooldown ni animation. Sans réponse de l'hôte, le jeu croit le kill encore en cours.</summary>
    public static void ReleaseButton(PlayerControl killer, PlayerControl target) => Answer(killer, target, MurderResultFlags.FailedError);

    private static void Answer(PlayerControl killer, PlayerControl target, MurderResultFlags result)
    {
        if (killer.AmOwner)
        {
            killer.MurderPlayer(target, result);
            return;
        }

        var writer = AmongUsClient.Instance.StartRpcImmediately(killer.NetId, (byte)RpcCalls.MurderPlayer, SendOption.Reliable, killer.OwnerId);
        writer.WriteNetObject(target);
        writer.Write((int)result);
        AmongUsClient.Instance.FinishRpcImmediately(writer);
    }

    // ---------------------------------------------------------------- cooldown

    [HarmonyPostfix, HarmonyPatch(typeof(HudManager), nameof(HudManager.OnGameStart))]
    private static void OnIntroEnded()
    {
        if (!GameState.AmHost || !GameState.InGame) return;
        foreach (var player in PlayerControl.AllPlayerControls)
            if (IsAlive(player) && CustomRoles.Of(player.PlayerId) is { SendsOptionsAtStart: true }) SendOptions(player);
    }

    /// <summary>
    /// Relance le cooldown du bouton sans kill. Le seul moyen sans le mod est un kill bloqué par une protection :
    /// le joueur voit le bouclier, et le jeu lui rend la moitié du cooldown. On lui en envoie donc le double, le temps de ce message.
    /// </summary>
    public static void RestartCooldown(PlayerControl killer, PlayerControl target, float cooldown)
    {
        if (killer.AmOwner)
        {
            killer.killTimer = 0f;
            killer.SetKillTimer(cooldown);
            killer.killTimer = cooldown; // Le jeu le limite au cooldown de la partie.
            return;
        }

        // Les messages peuvent arriver dans le désordre s'ils partent ensemble.
        SendOptions(killer, cooldown * 2f);
        Later.Run(0.2f, () => { if (IsAlive(killer)) Answer(killer, target, MurderResultFlags.FailedProtected); });
        Later.Run(0.8f, () => { if (IsAlive(killer)) SendOptions(killer); });
    }

    /// <summary>Envoie à un seul joueur les réglages de la partie, avec le cooldown et la vision de son rôle s'il en a un.</summary>
    public static void SendOptions(PlayerControl player, float? cooldown = null)
    {
        if (player.AmOwner) return; // Pour l'hôte, voir UseOwnCooldown.
        var role = CustomRoles.Of(player.PlayerId);
        var manager = GameManager.Instance;
        var logic = manager.LogicOptions;
        var index = -1;
        for (var i = 0; i < manager.LogicComponents.Count; i++)
            if (manager.LogicComponents[i].Pointer == logic.Pointer) index = i;
        if (index < 0)
        {
            Plugin.Logger.LogWarning("Cooldown du rôle non envoyé : réglages de la partie introuvables");
            return;
        }

        Plugin.Logger.LogInfo($"{Time.time:0.0} s : réglages de {role?.Id ?? "la partie"} envoyés à {player.PlayerId}");
        var writer = MessageWriter.Get(SendOption.Reliable);
        writer.StartMessage(6); // Données de jeu pour un seul joueur.
        writer.Write(AmongUsClient.Instance.GameId);
        writer.WritePacked(player.OwnerId);
        writer.StartMessage(1);
        writer.WritePacked(manager.NetId);
        writer.StartMessage((byte)index);

        var options = logic.currentGameOptions;
        var shared = options.GetFloat(FloatOptionNames.KillCooldown);
        var sharedVision = options.GetFloat(FloatOptionNames.ImpostorLightMod);
        options.SetFloat(FloatOptionNames.KillCooldown, cooldown ?? role?.KillCooldown ?? shared);
        var sharedShapeshift = options.GetFloat(FloatOptionNames.ShapeshifterCooldown);
        options.SetFloat(FloatOptionNames.ShapeshifterCooldown, role?.AbilityCooldown ?? sharedShapeshift);
        options.SetFloat(FloatOptionNames.ImpostorLightMod, role?.ImpostorVision ?? sharedVision);
        try { logic.Serialize(writer); }
        finally
        {
            options.SetFloat(FloatOptionNames.KillCooldown, shared);
            options.SetFloat(FloatOptionNames.ImpostorLightMod, sharedVision);
            options.SetFloat(FloatOptionNames.ShapeshifterCooldown, sharedShapeshift);
        }

        writer.EndMessage();
        writer.EndMessage();
        writer.EndMessage();
        AmongUsClient.Instance.SendOrDisconnect(writer);
        writer.Recycle();
    }

    // L'hôte garde les réglages de la partie pour lui : son propre cooldown est appliqué au bouton.
    [HarmonyPrefix, HarmonyPatch(typeof(PlayerControl), nameof(PlayerControl.SetKillTimer))]
    private static bool UseOwnCooldown(PlayerControl __instance, float time)
    {
        if (!GameState.AmHost || !GameState.InGame || !__instance.AmOwner) return true;
        if (CustomRoles.Of(__instance.PlayerId)?.KillCooldown is not { } cooldown) return true;

        // Après une réunion, le jeu demande le cooldown de la partie.
        var isRestart = time > __instance.killTimer && Mathf.Approximately(time, GameManager.Instance.LogicOptions.GetKillCooldown());
        __instance.killTimer = isRestart ? cooldown : Mathf.Clamp(time, 0f, cooldown);
        HudManager.Instance.KillButton.SetCoolDown(__instance.killTimer, cooldown);
        return false;
    }

    // ---------------------------------------------------------------- texte du bouton

    public static void SetLabel(PlayerControl player, string text)
    {
        if (Labels.TryGetValue(player.PlayerId, out var current) && current == text) return;
        Labels[player.PlayerId] = text;
        if (player.AmOwner) ShowLabel(text);
        else ModRpc.SendFromHost(ModRpc.Kind.KillLabel, writer => writer.Write(text), player.OwnerId);
    }

    public static void ShowLabel(string text) => _myLabel = text;

    [HarmonyPostfix, HarmonyPatch(typeof(HudManager), nameof(HudManager.Update))]
    private static void DrawLabel(HudManager __instance)
    {
        if (!GameState.InGame || __instance.KillButton == null || __instance.KillButton.buttonLabelText == null) return;
        var label = MarkButton.IsNeeded ? NormalLabel : _myLabel; // Le pouvoir de la Sorcière a son propre bouton.
        ButtonArt.Draw(__instance.KillButton, label is "" or NormalLabel ? "" : CustomRoles.OfLocalPlayer?.Id ?? "");
        if (label != "" && __instance.KillButton.buttonLabelText.text != label) __instance.KillButton.OverrideText(label);
    }

    // ---------------------------------------------------------------- vents

    /// <summary>Fait sortir un joueur du vent où il se cache. Seul son propre jeu connaît ce vent : c'est le plus proche.</summary>
    public static void ExpelFromVent(PlayerControl player)
    {
        Vent? closest = null;
        foreach (var vent in ShipStatus.Instance.AllVents)
            if (closest == null || Distance(vent) < Distance(closest)) closest = vent;
        if (closest != null) player.MyPhysics.RpcBootFromVent(closest.Id);

        float Distance(Vent vent) => Vector2.Distance(vent.transform.position, player.transform.position);
    }

    [HarmonyPrefix, HarmonyPatch(typeof(PlayerPhysics), nameof(PlayerPhysics.CoEnterVent))]
    private static void OnEnterVent(PlayerPhysics __instance, int id)
    {
        var player = __instance.myPlayer;
        if (!GameState.AmHost || !GameState.InGame || player == null || CustomRoles.Of(player.PlayerId) is not { CanVent: false }) return;
        // Le temps d'entrer : le jeu ignore une sortie demandée trop tôt.
        Later.Run(0.5f, () => { if (IsAlive(player)) player.MyPhysics.RpcBootFromVent(id); });
    }
}
