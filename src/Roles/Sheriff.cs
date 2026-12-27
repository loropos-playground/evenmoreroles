using System.Collections.Generic;
using AmongUs.GameOptions;
using EvenMoreRoles.Chat;
using EvenMoreRoles.Settings;
using HarmonyLib;
using Hazel;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using UnityEngine;

namespace EvenMoreRoles.Roles;

/// <summary>
/// Shérif : un Coéquipier qui peut tuer. Se tromper de cible le tue.
/// Pour lui donner un Kill Button, son propre jeu le croit Imposteur tant qu'il a une balle, et voit les vrais Imposteurs en Coéquipiers.
/// Tous les autres le voient Coéquipier. L'hôte garde les vrais rôles : s'il est Shérif, le mod dessine le bouton lui-même.
/// </summary>
[HarmonyPatch]
internal sealed class Sheriff : CustomRole
{
    // Le jeu ne montre le Kill Button qu'à la fin de l'éjection, selon le rôle qu'il connaît à ce moment : il doit le recevoir avant,
    // mais une fois le texte de l'éjection calculé chez les joueurs les plus lents.
    private const float ExileMargin = 2f;
    private const float EndGameDelay = 0.5f;

    private readonly Setting _shots = Setting.Count("sheriff.kills-partie", "Kills par partie", 2f, 1f, 5f);
    private readonly Setting _cooldown = Setting.Seconds("sheriff.kill-cooldown", "Kill cooldown", 22.5f, 0f, 60f, 0.5f);
    private readonly Setting _firstRound = Setting.Count("sheriff.first-round", "Premier round où il peut tuer", 2f, 2f, 5f);
    private readonly Setting _neutrals = Setting.Toggle("sheriff.peut-tuer-neutres-sans-mourir", "Peut tuer les Neutres sans mourir", true);
    private readonly Setting _targetDies = Setting.Toggle("sheriff.cible-meurt-aussi-se-trompe", "La cible meurt aussi s'il se trompe", true);

    private int _round;
    private int _given;
    private int _bullets;
    private bool _roundStarted;
    private bool _armed;    // Son jeu le croit Imposteur.
    private bool _disguised; // Son jeu voit les Imposteurs en Coéquipiers.
    private bool _dark;
    private readonly HashSet<byte> _hiddenGhosts = new();

    private static bool _ending;
    private static bool _exileSeen;

    public Sheriff()
    {
        Options.Add(_shots);
        Options.Add(_cooldown);
        Options.Add(_firstRound);
        Options.Add(_neutrals);
        Options.Add(_targetDies);
    }

    public override string Id => "sheriff";
    public override string Name => "Shérif";
    public override string Blurb => "Abats les Imposteurs, mais ne te trompe pas";

    public override string Description => "Son travail est d'abattre les coupables. Il gagne une balle par round. " +
        "Si sa cible est un Coéquipier, il meurt. Il ne peut utiliser ni les vents, ni les sabotages. Sa seule tâche ne compte pas.";

    public override Team Team => Team.Crewmate;
    public override bool SendsOptionsAtStart => false; // Seulement avec sa première balle.
    public override float? KillCooldown => _cooldown.Value;
    public override bool ReplacesKill => true;
    public override bool CanVent => false;
    public override bool HasTasks => false;

    // Son jeu lui donnerait sinon la vision d'un Imposteur, lumières coupées comprises.
    public override float? ImpostorVision =>
        GameManager.Instance.LogicOptions.currentGameOptions.GetFloat(FloatOptionNames.CrewLightMod) * (_dark ? 0.2f : 1f);

    public override void OnGameStart()
    {
        _round = _given = _bullets = 0;
        _roundStarted = _armed = _disguised = _dark = false;
        _hiddenGhosts.Clear();
        _ending = false;
    }

    // ---------------------------------------------------------------- balles

    public override void OnMeetingStart(PlayerControl player)
    {
        _roundStarted = false;
        var next = _bullets + (NextRoundGivesBullet ? 1 : 0);
        var text = next == 0
            ? _given >= (int)_shots.Value ? "Tu n'as plus de balle." : "Tu n'auras pas encore de balle à la prochaine manche."
            : $"Tu auras {Highlight.Bold(next > 1 ? $"{next} balles" : "1 balle")} à la prochaine manche. Si ta cible est un Coéquipier, tu meurs.";
        Later.Run(RoleBriefing.Duration, () =>
        {
            if (KillPower.IsAlive(player)) ModMessage.SendPrivate(player, Highlight.Paint(Name, Team), text);
        });
    }

    private bool NextRoundGivesBullet => _round + 1 >= (int)_firstRound.Value && _given < (int)_shots.Value;

    public override void OnUpdate(PlayerControl player)
    {
        if (!_roundStarted) StartRound(player);
        if (_disguised) HideDeadImpostors(player);
        if (_armed) UpdateVision(player);
        if (_bullets > 0) KillPower.SetLabel(player, $"Tirer ({_bullets})");
    }

    private void StartRound(PlayerControl player)
    {
        _roundStarted = true;
        if (NextRoundGivesBullet)
        {
            _given++;
            _bullets++;
        }

        var round = ++_round;
        if (_bullets == 0) return; // Sans balle, il reste Coéquipier pour son jeu : rien à lui cacher.
        Later.Run(ExileMargin, () => { if (IsStillIn(round, player)) Arm(player); });
        // Après son propre rôle : un jeu qui ne voit aucun Imposteur en vie à la fin d'une éjection attend l'écran de fin et reste noir.
        Later.Run(ExileMargin + 0.4f, () => { if (IsStillIn(round, player) && _armed) Disguise(player); });
    }

    [HarmonyPostfix, HarmonyPatch(typeof(HudManager), nameof(HudManager.Update))]
    private static void DuringEjection()
    {
        if (!GameState.AmHost || !GameState.InGame || MeetingHud.Instance != null) return;
        var exile = ExileController.Instance;
        if (exile != null != _exileSeen)
        {
            _exileSeen = !_exileSeen;
            Plugin.Logger.LogInfo($"{Time.time:0.0} s : {(_exileSeen ? "début" : "fin")} de l'éjection chez l'hôte");
        }

        if (exile == null || Find() is not { } sheriff || CustomRoles.Of(sheriff.PlayerId) is not Sheriff { _roundStarted: false } role) return;
        var isExiled = exile.initData?.networkedPlayer != null && exile.initData.networkedPlayer.PlayerId == sheriff.PlayerId;
        if (!isExiled && KillPower.IsAlive(sheriff)) role.StartRound(sheriff);
    }

    // Une réunion a pu commencer pendant l'attente : la manche suivante s'en chargera.
    private bool IsStillIn(int round, PlayerControl player) =>
        _round == round && CustomRoles.Of(player.PlayerId) == this && KillPower.IsAlive(player) && MeetingHud.Instance == null;

    private void Arm(PlayerControl player)
    {
        if (player.AmOwner) RestartOwnTimer(player);
        if (_armed) return;
        _armed = true;
        KillPower.SendOptions(player); // La fin de l'éjection lance le cooldown avec ces réglages.
        SendRole(player, player, RoleTypes.Impostor);
    }

    private void RestartOwnTimer(PlayerControl player)
    {
        player.killTimer = 0f;
        player.SetKillTimer(_cooldown.Value);
    }

    public override void OnKillClick(PlayerControl killer, PlayerControl target)
    {
        if (_bullets == 0 || killer.PlayerId == target.PlayerId)
        {
            KillPower.ReleaseButton(killer, target);
            return;
        }

        _bullets--;
        var team = CustomRoles.TeamOf(target.Data);
        var isGood = team == Team.Impostor || team == Team.Neutral && _neutrals.Enabled;
        Plugin.Logger.LogInfo($"Shérif : {killer.PlayerId} tire sur {target.PlayerId}, {(isGood ? "bonne" : "mauvaise")} cible, reste {_bullets}");

        if (isGood || _targetDies.Enabled) killer.RpcMurderPlayer(target, true);
        else KillPower.ReleaseButton(killer, target);

        // Après l'animation du premier kill, qui déplace le tueur.
        if (!isGood) Later.Run(0.5f, () => { if (KillPower.IsAlive(killer)) KillPower.KillFromAfar(killer.PlayerId, killer); });
        else if (_bullets == 0) Later.Run(1f, () => { if (KillPower.IsAlive(killer) && _bullets == 0) TellTruth(killer); });
    }

    private void Disarm(PlayerControl player)
    {
        if (!_armed) return;
        _armed = false;
        SendRole(player, player, RoleTypes.Crewmate);
    }

    // ---------------------------------------------------------------- ce que son jeu croit

    private void Disguise(PlayerControl sheriff)
    {
        if (_disguised) return;
        _disguised = true;
        foreach (var other in PlayerControl.AllPlayerControls)
            if (IsRealImpostor(other) && !other.Data.IsDead) SendRole(sheriff, other, RoleTypes.Crewmate);
    }

    // Le jeu annonce le fantôme d'un Imposteur à tout le monde : son pseudo deviendrait rouge chez lui.
    private void HideDeadImpostors(PlayerControl sheriff)
    {
        foreach (var other in PlayerControl.AllPlayerControls)
        {
            if (!IsRealImpostor(other) || !other.Data.IsDead || !_hiddenGhosts.Add(other.PlayerId)) continue;
            var ghost = other;
            Later.Run(0.5f, () => { if (_disguised && KillPower.IsAlive(sheriff) && ghost != null) SendRole(sheriff, ghost, RoleTypes.CrewmateGhost); });
        }
    }

    // L'écran d'éjection et l'écran de fin de son jeu utilisent les rôles qu'il connaît : ils mentiraient avec les faux.
    private void TellTruth(PlayerControl sheriff)
    {
        if (sheriff.Data.IsDead)
        {
            _armed = false;
            SendRole(sheriff, sheriff, RoleTypes.CrewmateGhost);
        }
        else Disarm(sheriff);
        if (!_disguised) return;
        _disguised = false;
        _hiddenGhosts.Clear();
        // Après son propre rôle : tant qu'il se croit Imposteur, il verrait les autres en rouge.
        Later.Run(0.2f, () =>
        {
            if (_disguised || sheriff == null || sheriff.Data == null || sheriff.Data.Disconnected) return;
            foreach (var other in PlayerControl.AllPlayerControls)
                if (IsRealImpostor(other)) SendRole(sheriff, other, other.Data.IsDead ? RoleTypes.ImpostorGhost : RoleTypes.Impostor);
        });
    }

    public override void OnOwnerDied()
    {
        if (_disguised && Find() is { } sheriff) TellTruth(sheriff);
    }

    private static bool IsRealImpostor(PlayerControl? player) => player != null && player.Data != null && !player.Data.Disconnected
        && player.Data.Role != null && CustomRoles.TeamOf(player.Data) == Team.Impostor;

    private static void SendRole(PlayerControl viewer, PlayerControl player, RoleTypes role)
    {
        if (viewer.AmOwner) return; // L'hôte garde les vrais rôles.
        Plugin.Logger.LogInfo($"{Time.time:0.0} s : le jeu de {viewer.PlayerId} voit {player.PlayerId} en {role}");
        var writer = AmongUsClient.Instance.StartRpcImmediately(player.NetId, (byte)RpcCalls.SetRole, SendOption.Reliable, viewer.OwnerId);
        writer.Write((ushort)role);
        writer.Write(true); // Remplace le rôle déjà reçu.
        AmongUsClient.Instance.FinishRpcImmediately(writer);
    }

    private static PlayerControl? Find()
    {
        foreach (var player in PlayerControl.AllPlayerControls)
            if (player != null && player.Data != null && !player.Data.Disconnected && CustomRoles.Of(player.PlayerId) is Sheriff) return player;
        return null;
    }

    // Dès que le résultat du vote s'affiche. Le déguisement revient pendant l'éjection.
    [HarmonyPostfix, HarmonyPatch(typeof(MeetingHud), nameof(MeetingHud.Update))]
    private static void BeforeEjection(MeetingHud __instance)
    {
        if (!GameState.AmHost || __instance.state is not (MeetingHud.MeetingStates.Results or MeetingHud.MeetingStates.Proceeding)) return;
        if (Find() is { AmOwner: false } sheriff && CustomRoles.Of(sheriff.PlayerId) is Sheriff { _disguised: true } role) role.TellTruth(sheriff);
    }

    [HarmonyPrefix, HarmonyPatch(typeof(GameManager), nameof(GameManager.RpcEndGame))]
    private static bool BeforeEnd(GameManager __instance, GameOverReason endReason, bool showAd)
    {
        if (!GameState.AmHost) return true;
        if (_ending) return false; // Le jeu redemande la fin à chaque image.
        if (Find() is not { AmOwner: false } sheriff || CustomRoles.Of(sheriff.PlayerId) is not Sheriff role || !role._disguised) return true;

        role.TellTruth(sheriff);
        _ending = true;
        Later.Run(EndGameDelay, () =>
        {
            _ending = false;
            __instance.RpcEndGame(endReason, showAd);
        });
        return false;
    }

    private void UpdateVision(PlayerControl player)
    {
        var ship = ShipStatus.Instance;
        var dark = ship.Systems.ContainsKey(SystemTypes.Electrical)
            && ship.Systems[SystemTypes.Electrical].TryCast<SwitchSystem>() is { IsActive: true };
        if (dark == _dark) return;
        _dark = dark;
        KillPower.SendOptions(player);
    }

    // ---------------------------------------------------------------- ce qu'un Imposteur peut faire et pas lui

    [HarmonyPrefix, HarmonyPatch(typeof(SabotageSystemType), nameof(SabotageSystemType.UpdateSystem))]
    private static bool BlockSabotage(PlayerControl player) =>
        !GameState.AmHost || player == null || CustomRoles.Of(player.PlayerId) is not Sheriff;

    // Une liste vide bloque le jeu sans mod sur un écran noir au début : il garde une tâche, courte si possible.
    [HarmonyPrefix, HarmonyPatch(typeof(NetworkedPlayerInfo), nameof(NetworkedPlayerInfo.RpcSetTasks))]
    private static void KeepOneTask(NetworkedPlayerInfo __instance, ref Il2CppStructArray<byte> taskTypeIds)
    {
        if (!GameState.AmHost || taskTypeIds.Length <= 1 || CustomRoles.Of(__instance.PlayerId) is not { HasTasks: false }) return;
        var kept = taskTypeIds[0];
        foreach (var id in taskTypeIds)
        {
            if (ShipStatus.Instance.GetTaskById(id) is not { Length: NormalPlayerTask.TaskLength.Short }) continue;
            kept = id;
            break;
        }

        taskTypeIds = new Il2CppStructArray<byte>(new[] { kept });
    }

    // Cette tâche ne doit pas retarder la victoire des Coéquipiers.
    [HarmonyPostfix, HarmonyPatch(typeof(GameData), nameof(GameData.RecomputeTaskCounts))]
    private static void IgnoreTask(GameData __instance)
    {
        if (Find() is not { } sheriff || sheriff.Data.Tasks == null || sheriff.Data.Role == null || !sheriff.Data.Role.TasksCountTowardProgress) return;
        if (sheriff.Data.IsDead && !GameManager.Instance.LogicOptions.GetGhostsDoTasks()) return;
        foreach (var task in sheriff.Data.Tasks)
        {
            __instance.TotalTasks--;
            if (task.Complete) __instance.CompletedTasks--;
        }
    }

    // ---------------------------------------------------------------- avec le mod

    [HarmonyPostfix, HarmonyPatch(typeof(HudManager), nameof(HudManager.Update))]
    private static void DrawButtons(HudManager __instance)
    {
        var me = PlayerControl.LocalPlayer;
        if (!GameState.InGame || me == null || CustomRoles.OfLocalPlayer is not Sheriff role) return;

        if (!GameState.AmHost)
        {
            if (me.Data == null || me.Data.Role == null || !me.Data.Role.IsImpostor) return;
            if (__instance.SabotageButton.gameObject.activeSelf) __instance.SabotageButton.Hide();
            if (__instance.ImpostorVentButton.gameObject.activeSelf) __instance.ImpostorVentButton.Hide();
            return;
        }

        if (!role._armed) return;
        var button = __instance.KillButton;
        var visible = role._bullets > 0 && KillPower.IsAlive(me) && MeetingHud.Instance == null && __instance.ReportButton.gameObject.activeSelf;
        if (button.gameObject.activeSelf != visible) button.ToggleVisible(visible);
        if (!visible)
        {
            if (role._bullets == 0) role._armed = false;
            return;
        }

        if (me.killTimer > 0f && me.CanMove) me.SetKillTimer(me.killTimer - Time.deltaTime);
        button.SetTarget(me.CanMove ? FindTarget(me) : null);
    }

    private static PlayerControl? FindTarget(PlayerControl me)
    {
        PlayerControl? closest = null;
        var distance = GameManager.Instance.LogicOptions.GetKillDistance();
        var position = me.GetTruePosition();
        foreach (var other in PlayerControl.AllPlayerControls)
        {
            if (!KillPower.IsAlive(other) || other.AmOwner || other.inVent || other.inMovingPlat) continue;
            var otherPosition = other.GetTruePosition();
            var away = Vector2.Distance(position, otherPosition);
            if (away > distance || PhysicsHelpers.AnythingBetween(position, otherPosition, Constants.ShipAndObjectsMask, false)) continue;
            closest = other;
            distance = away;
        }

        return closest;
    }
}
