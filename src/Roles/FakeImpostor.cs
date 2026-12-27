using System.Collections.Generic;
using AmongUs.GameOptions;
using HarmonyLib;
using Hazel;
using UnityEngine;

namespace EvenMoreRoles.Roles;

/// <summary>
/// Rôle qui utilise le Kill Button sans être Imposteur. Pour lui donner ce bouton, son propre jeu le croit Imposteur tant qu'il peut s'en servir,
/// et voit les vrais Imposteurs en Coéquipiers. Tous les autres le voient Coéquipier.
/// L'hôte garde les vrais rôles : si c'est lui, le mod dessine le bouton lui-même.
/// </summary>
[HarmonyPatch]
internal abstract class FakeImpostor : CustomRole
{
    // Le jeu ne montre le Kill Button qu'à la fin de l'éjection, selon le rôle qu'il connaît à ce moment : il doit le recevoir avant,
    // mais une fois le texte de l'éjection calculé chez les joueurs les plus lents.
    private const float ExileMargin = 2f;

    // Au premier round, il n'y a pas d'éjection : les joueurs les plus lents doivent avoir fini l'écran de début.
    private const float FirstRoundMargin = 6f;

    private bool _roundStarted;
    private bool _armed;     // Son jeu le croit Imposteur.
    private bool _disguised; // Son jeu voit les Imposteurs en Coéquipiers.
    private bool _dark;
    private readonly HashSet<byte> _hiddenGhosts = new();

    private static bool _exileSeen;

    /// <summary>Numéro du round, 1 pour le premier. Vaut 0 avant.</summary>
    protected int Round { get; private set; }

    /// <summary>Vrai tant qu'il peut utiliser son bouton.</summary>
    protected abstract bool CanUseButton { get; }

    /// <summary>Appelé au début d'un round, juste avant de lui donner son bouton s'il peut l'utiliser.</summary>
    protected virtual void OnNewRound() { }

    public override bool SendsOptionsAtStart => false; // Seulement avec son bouton.
    public override bool ReplacesKill => true;
    public override bool CanVent => false;
    public override bool HasTasks => false;

    // Son jeu lui donnerait sinon la vision d'un Imposteur, lumières coupées comprises.
    public override float? ImpostorVision =>
        GameManager.Instance.LogicOptions.currentGameOptions.GetFloat(FloatOptionNames.CrewLightMod) * (_dark ? 0.2f : 1f);

    public override void OnGameStart()
    {
        Round = 0;
        _roundStarted = _dark = false;
        Forget();
    }

    public override void OnMeetingStart(PlayerControl player) => _roundStarted = false;

    public override void OnUpdate(PlayerControl player)
    {
        if (!_roundStarted) StartRound(player);
        if (_disguised) HideDeadImpostors(player);
        if (_armed) UpdateVision(player);
    }

    private void StartRound(PlayerControl player)
    {
        _roundStarted = true;
        var round = ++Round;
        OnNewRound();
        if (!CanUseButton) return; // Il reste Coéquipier pour son jeu : rien à lui cacher.
        var margin = round == 1 ? FirstRoundMargin : ExileMargin;
        Later.Run(margin, () => { if (IsStillIn(round, player)) Arm(player); });
        // Après son propre rôle : un jeu qui ne voit aucun Imposteur en vie à la fin d'une éjection attend l'écran de fin et reste noir.
        Later.Run(margin + 0.4f, () => { if (IsStillIn(round, player) && _armed) Disguise(player); });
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

        if (exile == null) return;
        var exiled = exile.initData?.networkedPlayer;
        foreach (var role in CustomRoles.InGame<FakeImpostor>())
            if (!role._roundStarted && CustomRoles.OwnerOf(role) is { } owner && KillPower.IsAlive(owner) && (exiled == null || exiled.PlayerId != owner.PlayerId))
                role.StartRound(owner);
    }

    // Une réunion a pu commencer pendant l'attente : la manche suivante s'en chargera.
    private bool IsStillIn(int round, PlayerControl player) =>
        Round == round && CustomRoles.Of(player.PlayerId) == this && KillPower.IsAlive(player) && MeetingHud.Instance == null;

    private void Arm(PlayerControl player)
    {
        if (player.AmOwner)
        {
            player.killTimer = 0f;
            player.SetKillTimer(KillCooldown ?? GameManager.Instance.LogicOptions.GetKillCooldown());
        }

        if (_armed) return;
        _armed = true;
        KillPower.SendOptions(player); // La fin de l'éjection lance le cooldown avec ces réglages.
        SendRole(player, player, RoleTypes.Impostor);
    }

    private void Disarm(PlayerControl player)
    {
        if (!_armed) return;
        _armed = false;
        SendRole(player, player, RoleTypes.Crewmate);
    }

    // ---------------------------------------------------------------- ce que son jeu croit

    private void Disguise(PlayerControl owner)
    {
        if (_disguised) return;
        _disguised = true;
        foreach (var other in PlayerControl.AllPlayerControls)
            if (IsRealImpostor(other) && !other.Data.IsDead) SendRole(owner, other, RoleTypes.Crewmate);
    }

    /// <summary>Un joueur vient de devenir Imposteur pour tout le monde : les jeux déguisés doivent continuer à l'ignorer.</summary>
    public static void HideNewImpostor(PlayerControl impostor)
    {
        foreach (var role in CustomRoles.InGame<FakeImpostor>())
            if (role._disguised && CustomRoles.OwnerOf(role) is { } owner && KillPower.IsAlive(owner)) SendRole(owner, impostor, RoleTypes.Crewmate);
    }

    // Le jeu annonce le fantôme d'un Imposteur à tout le monde : son pseudo deviendrait rouge chez lui.
    private void HideDeadImpostors(PlayerControl owner)
    {
        foreach (var other in PlayerControl.AllPlayerControls)
        {
            if (!IsRealImpostor(other) || !other.Data.IsDead || !_hiddenGhosts.Add(other.PlayerId)) continue;
            var ghost = other;
            Later.Run(0.5f, () => { if (_disguised && KillPower.IsAlive(owner) && ghost != null) SendRole(owner, ghost, RoleTypes.CrewmateGhost); });
        }
    }

    /// <summary>Son jeu retrouve les vrais rôles : l'écran d'éjection et l'écran de fin mentiraient avec les faux.</summary>
    protected void TellTruth(PlayerControl owner)
    {
        if (owner.Data.IsDead)
        {
            _armed = false;
            SendRole(owner, owner, RoleTypes.CrewmateGhost);
        }
        else Disarm(owner);

        // Après son propre rôle : tant qu'il se croit Imposteur, il verrait les autres en rouge.
        if (_disguised) ShowImpostors(owner, 0.2f);
    }

    /// <summary>Il devient vraiment Imposteur : il garde son bouton et découvre les autres.</summary>
    protected void BecomeRealImpostor(PlayerControl owner, RoleTypes role)
    {
        _armed = false;
        owner.RpcSetRole(role, true);
        if (_disguised) ShowImpostors(owner, 0.3f);
        Later.Run(0.3f, () => { if (KillPower.IsAlive(owner)) HideNewImpostor(owner); });
    }

    private void ShowImpostors(PlayerControl owner, float delay)
    {
        _disguised = false;
        _hiddenGhosts.Clear();
        Later.Run(delay, () =>
        {
            if (_disguised || owner == null || owner.Data == null || owner.Data.Disconnected) return;
            foreach (var other in PlayerControl.AllPlayerControls)
                if (IsRealImpostor(other) && other.PlayerId != owner.PlayerId) SendRole(owner, other, other.Data.IsDead ? RoleTypes.ImpostorGhost : RoleTypes.Impostor);
        });
    }

    public override void OnOwnerDied()
    {
        if (_disguised && CustomRoles.OwnerOf(this) is { } owner) TellTruth(owner);
    }

    /// <summary>Appelé juste avant la fin de la partie. Renvoie vrai s'il faut laisser aux rôles le temps d'arriver.</summary>
    public bool TellTruthBeforeEnd()
    {
        if (!_disguised || CustomRoles.OwnerOf(this) is not { AmOwner: false } owner) return false;
        TellTruth(owner);
        return true;
    }

    /// <summary>Tout le monde va recevoir de nouveaux rôles : rien à corriger de plus.</summary>
    public void Forget()
    {
        _armed = _disguised = false;
        _hiddenGhosts.Clear();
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

    // Dès que le résultat du vote s'affiche. Le déguisement revient pendant l'éjection.
    [HarmonyPostfix, HarmonyPatch(typeof(MeetingHud), nameof(MeetingHud.Update))]
    private static void BeforeEjection(MeetingHud __instance)
    {
        if (!GameState.AmHost || __instance.state is not (MeetingHud.MeetingStates.Results or MeetingHud.MeetingStates.Proceeding)) return;
        foreach (var role in CustomRoles.InGame<FakeImpostor>()) role.TellTruthBeforeEnd();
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

    [HarmonyPrefix, HarmonyPatch(typeof(SabotageSystemType), nameof(SabotageSystemType.UpdateSystem))]
    private static bool BlockSabotage(PlayerControl player) =>
        !GameState.AmHost || player == null || CustomRoles.Of(player.PlayerId) is not FakeImpostor;

    // ---------------------------------------------------------------- avec le mod

    [HarmonyPostfix, HarmonyPatch(typeof(HudManager), nameof(HudManager.Update))]
    private static void DrawButtons(HudManager __instance)
    {
        var me = PlayerControl.LocalPlayer;
        if (!GameState.InGame || me == null || CustomRoles.OfLocalPlayer is not FakeImpostor role) return;

        if (!GameState.AmHost)
        {
            if (me.Data == null || me.Data.Role == null || !me.Data.Role.IsImpostor) return;
            if (__instance.SabotageButton.gameObject.activeSelf) __instance.SabotageButton.Hide();
            if (__instance.ImpostorVentButton.gameObject.activeSelf) __instance.ImpostorVentButton.Hide();
            return;
        }

        if (!role._armed) return;
        var button = __instance.KillButton;
        var visible = role.CanUseButton && KillPower.IsAlive(me) && MeetingHud.Instance == null && __instance.ReportButton.gameObject.activeSelf;
        if (button.gameObject.activeSelf != visible) button.ToggleVisible(visible);
        if (!visible)
        {
            if (!role.CanUseButton) role._armed = false;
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
