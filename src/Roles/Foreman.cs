using System.Linq;
using AmongUs.GameOptions;
using EvenMoreRoles.Features;
using EvenMoreRoles.Settings;
using HarmonyLib;
using Hazel;
using InnerNet;
using UnityEngine;

namespace EvenMoreRoles.Roles;

/// <summary>
/// Contremaître : il choisit un joueur dans le menu du Métamorphe. Après un délai, ce joueur doit finir une de ses tâches
/// avant la fin du temps, ou rejoindre une salle s'il n'en a pas de vraie. Sinon, il meurt.
/// </summary>
[HarmonyPatch]
internal sealed class Foreman : CustomRole
{
    private const float StayTime = 3f;
    private const float TimeAfterMeeting = 5f;
    private static readonly string[] Arrows = { "→", "↗", "↑", "↖", "←", "↙", "↓", "↘" };

    private readonly Setting _time = Setting.Seconds("deathtask.temps-finir-tache", "Temps pour finir la tâche", 40f, 10f, 120f, 1f);
    private readonly Setting _cooldown = Setting.Seconds("deathtask.cooldown-pouvoir", "Cooldown du pouvoir", 45f, 1f, 120f, 0.5f);
    private readonly Setting _pause = Setting.Toggle("deathtask.compte-rebours-pause-pendant-reunions", "Compte à rebours en pause pendant les réunions", true);
    private readonly Setting _delayMin = Setting.Seconds("deathtask.delay-min", "Délai minimum avant la tâche", 2f, 0f, 20f, 1f);
    private readonly Setting _delayMax = Setting.Seconds("deathtask.delay-max", "Délai maximum avant la tâche", 10f, 0f, 20f, 1f);

    private PlayerControl? _victim;
    private byte _foreman;
    private float _wait;
    private float _left;
    private float _lastTick;
    private float _stayed;
    private NetworkedPlayerInfo.TaskInfo? _task; // Null s'il doit rejoindre une salle.
    private string _order = "";
    private SystemTypes _room;

    public Foreman()
    {
        Options.Add(_time);
        Options.Add(_cooldown);
        Options.Add(_pause);
        Options.Add(_delayMin);
        Options.Add(_delayMax);
    }

    public override string Id => "deathtask";
    public override string Name => "Contremaître";
    public override string Blurb => "Impose une tâche à un joueur : s'il échoue, il meurt";

    public override string Description => "Avec le bouton du Métamorphe, il choisit un joueur et l'oblige à finir une tâche tirée au hasard. " +
        "Si ce joueur ne finit pas à temps, il meurt. Il ne se transforme jamais. En jeu, il tue normalement.";

    public override Team Team => Team.Impostor;
    public override RoleTypes BaseType => RoleTypes.Shapeshifter;
    public override float? ShapeshiftCooldown => _cooldown.Value;

    public override void OnGameStart() => _victim = null;

    // ---------------------------------------------------------------- choix de la victime

    // L'hôte passe par la première méthode, les autres joueurs par la seconde.
    [HarmonyPrefix, HarmonyPatch(typeof(PlayerControl), nameof(PlayerControl.CmdCheckShapeshift))]
    private static bool OnHostChoice(PlayerControl __instance, PlayerControl target) => OnChoice(__instance, target);

    [HarmonyPrefix, HarmonyPatch(typeof(PlayerControl), nameof(PlayerControl.CheckShapeshift))]
    private static bool OnChoice(PlayerControl __instance, PlayerControl target)
    {
        if (!GameState.AmHost || !GameState.InGame || CustomRoles.Of(__instance.PlayerId) is not Foreman role) return true;
        __instance.RpcRejectShapeshift(); // Il ne prend jamais l'apparence de sa cible.
        if (role.Choose(__instance, target)) RestartCooldown(__instance);
        return false;
    }

    private bool Choose(PlayerControl foreman, PlayerControl target)
    {
        if (_victim != null || StatusLine.IsPaused || MeetingHud.Instance != null) return false;
        if (!KillPower.IsAlive(foreman) || !KillPower.IsAlive(target) || target.PlayerId == foreman.PlayerId || FirstDeathShield.IsProtected(target)) return false;

        _victim = target;
        _foreman = foreman.PlayerId;
        _wait = Random.Range(_delayMin.Value, Mathf.Max(_delayMin.Value, _delayMax.Value));
        _left = _time.Value;
        _lastTick = Time.time;
        _order = "";
        Plugin.Logger.LogInfo($"Contremaître : {_foreman} vise {target.PlayerId}, tâche dans {_wait:0.0} s");
        return true;
    }

    // Le jeu relance le cooldown d'un pouvoir quand son joueur protège quelqu'un, quel que soit son rôle.
    // Ici, il se protège lui-même, et lui seul reçoit le message.
    private static void RestartCooldown(PlayerControl foreman)
    {
        if (foreman.AmOwner)
        {
            foreman.Data.Role.SetCooldown();
            return;
        }

        var writer = AmongUsClient.Instance.StartRpcImmediately(foreman.NetId, (byte)RpcCalls.ProtectPlayer, SendOption.Reliable, foreman.OwnerId);
        writer.WriteNetObject(foreman);
        writer.Write(0);
        AmongUsClient.Instance.FinishRpcImmediately(writer);
    }

    // L'hôte garde les réglages de la partie pour lui, donc aussi leur cooldown.
    [HarmonyPostfix, HarmonyPatch(typeof(ShapeshifterRole), nameof(ShapeshifterRole.SetCooldown))]
    private static void UseOwnCooldown(ShapeshifterRole __instance)
    {
        if (GameState.AmHost && __instance.Player != null && __instance.Player.AmOwner && CustomRoles.OfLocalPlayer is Foreman role)
            __instance.cooldownSecondsRemaining = role._cooldown.Value;
    }

    // ---------------------------------------------------------------- compte à rebours

    public override void OnUpdate(PlayerControl player)
    {
        Tick();
        StatusLine.Set(player, _victim == null ? "" : $"{VotePower.ColorName(_victim)} : {Mathf.CeilToInt(_left)} s");
    }

    // La victime garde sa tâche même si le Contremaître meurt.
    public override void OnOwnerDied() => Tick();

    public override void BeforeMeeting() => _stayed = 0f;

    private void Tick()
    {
        if (_victim == null) return;
        var elapsed = Time.time - _lastTick;
        _lastTick = Time.time;

        // Rien n'est appelé pendant une réunion : le premier écart est long. La victime garde un minimum de temps,
        // car son écran d'éjection peut finir après celui de l'hôte.
        if (elapsed > 1f)
        {
            _left = Mathf.Max(_pause.Enabled || _order == "" ? _left : _left - elapsed, TimeAfterMeeting);
            elapsed = 0f;
        }

        if (!KillPower.IsAlive(_victim))
        {
            Stop("morte ou partie");
            return;
        }

        if (_order == "")
        {
            _wait -= elapsed;
            if (_wait > 0f) return;
            PickOrder(_victim);
        }
        else _left -= elapsed;

        if (IsDone(_victim, elapsed))
        {
            Stop("sauvée");
            return;
        }

        if (_left <= 0f && !KillPower.IsInTransit(_victim))
        {
            var victim = _victim;
            Stop("temps écoulé");
            KillPower.KillFromAfar(_foreman, victim);
            return;
        }

        StatusLine.SetAlert(_victim, $"{_order} {ArrowTo(_victim)} {Mathf.Max(0, Mathf.CeilToInt(_left))} s");
    }

    private void Stop(string reason)
    {
        Plugin.Logger.LogInfo($"Contremaître : fin pour {_victim?.PlayerId}, {reason}");
        if (_victim != null && _victim.Data != null && !_victim.Data.Disconnected) StatusLine.SetAlert(_victim, "");
        _victim = null;
    }

    private void PickOrder(PlayerControl victim)
    {
        _stayed = 0f;
        _task = null;
        var ship = ShipStatus.Instance;
        if (CustomRoles.TeamOf(victim.Data) == Team.Crewmate && victim.Data.Tasks != null)
        {
            var left = new System.Collections.Generic.List<(NetworkedPlayerInfo.TaskInfo Info, NormalPlayerTask Task)>();
            foreach (var info in victim.Data.Tasks)
                if (!info.Complete && ship.GetTaskById(info.TypeId) is { } task) left.Add((info, task));

            // Une tâche longue peut demander plus que le temps donné : on ne la prend que s'il ne reste rien d'autre.
            var fair = left.Where(t => t.Task.Length == NormalPlayerTask.TaskLength.Short).ToList();
            var choices = fair.Count > 0 ? fair : left;
            if (choices.Count > 0)
            {
                var (info, task) = choices[Random.Range(0, choices.Count)];
                _task = info;
                _room = task.StartAt;
                _order = $"{TranslationController.Instance.GetString(task.TaskType)} à {TranslationController.Instance.GetString(_room)}";
                return;
            }
        }

        var position = victim.GetTruePosition();
        var rooms = ship.AllRooms.Where(room => room != null && room.roomArea != null && room.RoomId is not (SystemTypes.Hallway or SystemTypes.Outside)
            && !room.roomArea.OverlapPoint(position)).ToList();
        _room = rooms[Random.Range(0, rooms.Count)].RoomId;
        _order = $"Reste {StayTime:0} s à {TranslationController.Instance.GetString(_room)}";
    }

    private bool IsDone(PlayerControl victim, float elapsed)
    {
        if (_task != null) return _task.Complete;
        var position = victim.GetTruePosition();
        var isInside = ShipStatus.Instance.AllRooms.Any(room => room != null && room.RoomId == _room && room.roomArea != null && room.roomArea.OverlapPoint(position));
        _stayed = isInside ? _stayed + elapsed : 0f;
        return _stayed >= StayTime;
    }

    private string ArrowTo(PlayerControl victim)
    {
        var room = ShipStatus.Instance.AllRooms.FirstOrDefault(room => room != null && room.RoomId == _room && room.roomArea != null);
        if (room == null || room.roomArea.OverlapPoint(victim.GetTruePosition())) return "•";
        Vector2 way = (Vector2)room.roomArea.bounds.center - victim.GetTruePosition();
        var eighth = Mathf.RoundToInt(Mathf.Atan2(way.y, way.x) / (Mathf.PI / 4f));
        return Arrows[(eighth + 8) % 8];
    }

    // ---------------------------------------------------------------- avec le mod

    [HarmonyPostfix, HarmonyPatch(typeof(HudManager), nameof(HudManager.Update))]
    private static void DrawLabel(HudManager __instance)
    {
        if (!GameState.InGame || CustomRoles.OfLocalPlayer is not Foreman || GameState.LocalPlayerIsDead) return;
        var button = __instance.AbilityButton;
        if (button != null && button.isActiveAndEnabled && button.buttonLabelText.text != "Désigner") button.OverrideText("Désigner");
    }
}
