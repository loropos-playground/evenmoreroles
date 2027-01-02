using System.Collections.Generic;
using AmongUs.GameOptions;
using HarmonyLib;
using Hazel;
using InnerNet;
using UnityEngine;

namespace EvenMoreRoles.Roles;

/// <summary>
/// Imposteur dont le pouvoir se lance avec le bouton d'un rôle du jeu, sans l'effet de ce rôle. Cela marche aussi sans le mod.
/// </summary>
[HarmonyPatch]
internal abstract class AbilityRole : CustomRole
{
    private const float ScreenMargin = 2f; // Les joueurs les plus lents finissent l'éjection après l'hôte.

    private bool _isNewRound; // Le cooldown doit repartir en entier après une réunion.

    public override Team Team => Team.Impostor;

    /// <summary>Texte du bouton avec le mod.</summary>
    protected abstract string ButtonLabel { get; }

    public override void OnGameStart() => _isNewRound = false;

    public override void BeforeMeeting() => _isNewRound = true;

    public override void OnUpdate(PlayerControl player)
    {
        if (!_isNewRound) return;
        _isNewRound = false;
        RestartCooldown(player);
        if (!player.AmOwner) Later.Run(ScreenMargin, () => { if (KillPower.IsAlive(player) && MeetingHud.Instance == null) RestartCooldown(player); });
    }

    // Le jeu relance le cooldown d'un pouvoir quand son joueur protège quelqu'un, quel que soit son rôle.
    // Ici, il se protège lui-même, et lui seul reçoit le message.
    protected static void RestartCooldown(PlayerControl player)
    {
        if (player.AmOwner)
        {
            player.Data.Role.SetCooldown();
            return;
        }

        var writer = AmongUsClient.Instance.StartRpcImmediately(player.NetId, (byte)RpcCalls.ProtectPlayer, SendOption.Reliable, player.OwnerId);
        writer.WriteNetObject(player);
        writer.Write(0);
        AmongUsClient.Instance.FinishRpcImmediately(writer);
    }

    // L'hôte garde les réglages de la partie pour lui, donc aussi leur cooldown.
    [HarmonyPostfix, HarmonyPatch(typeof(ShapeshifterRole), nameof(ShapeshifterRole.SetCooldown))]
    private static void UseOwnMenuCooldown(ShapeshifterRole __instance)
    {
        if (HostCooldown(__instance) is { } cooldown) __instance.cooldownSecondsRemaining = cooldown;
    }

    private static float? HostCooldown(RoleBehaviour role) =>
        GameState.AmHost && role.Player != null && role.Player.AmOwner ? (CustomRoles.OfLocalPlayer as AbilityRole)?.AbilityCooldown : null;

    [HarmonyPostfix, HarmonyPatch(typeof(HudManager), nameof(HudManager.Update))]
    private static void DrawLabel(HudManager __instance)
    {
        var button = __instance.AbilityButton;
        if (!GameState.InGame || button == null || !button.isActiveAndEnabled) return;
        var role = GameState.LocalPlayerIsDead ? null : CustomRoles.OfLocalPlayer as AbilityRole;
        ButtonArt.Draw(button, role?.Id ?? "");
        if (role != null && button.buttonLabelText.text != role.ButtonLabel) button.OverrideText(role.ButtonLabel);
    }
}

/// <summary>Pouvoir qui vise un joueur choisi dans le menu du Métamorphe. Il ne se transforme jamais.</summary>
[HarmonyPatch]
internal abstract class MenuRole : AbilityRole
{
    public override RoleTypes BaseType => RoleTypes.Shapeshifter;

    /// <summary>Appelé chez l'hôte quand il choisit un joueur. Renvoie vrai si le pouvoir est lancé.</summary>
    protected abstract bool Choose(PlayerControl player, PlayerControl target);

    /// <summary>Faux si le joueur visé ne change rien. Avec le mod, le bouton lance alors le pouvoir sans ouvrir le menu.</summary>
    protected virtual bool NeedsTarget => true;

    /// <summary>Faux si ce joueur est trop loin. Avec le mod, le menu ne le montre pas.</summary>
    protected virtual bool IsInReach(PlayerControl player, PlayerControl target) => true;

    // ---------------------------------------------------------------- menu, chez le joueur qui a le mod

    private static readonly List<(ShapeshifterPanel Panel, byte Player)> Panels = new();
    private static bool _justOpened;

    [HarmonyPrefix, HarmonyPatch(typeof(ShapeshifterRole), nameof(ShapeshifterRole.UseAbility))]
    private static bool OnButton(ShapeshifterRole __instance)
    {
        var player = __instance.Player;
        if (!GameState.InGame || player == null || !player.AmOwner || CustomRoles.OfLocalPlayer is not MenuRole { NeedsTarget: false }) return true;
        if (!__instance.IsCoolingDown && player.CanMove && KillPower.IsAlive(player)) player.CmdCheckShapeshift(player, false);
        return false;
    }

    [HarmonyPrefix, HarmonyPatch(typeof(ShapeshifterMinigame), nameof(ShapeshifterMinigame.Begin))]
    private static void OnMenuOpening()
    {
        Panels.Clear();
        _justOpened = true;
    }

    [HarmonyPostfix, HarmonyPatch(typeof(ShapeshifterPanel), nameof(ShapeshifterPanel.SetPlayer))]
    private static void OnPanelCreated(ShapeshifterPanel __instance, NetworkedPlayerInfo playerInfo)
    {
        if (GameState.InGame && playerInfo != null) Panels.Add((__instance, playerInfo.PlayerId));
    }

    // Les autres joueurs bougent pendant que le menu est ouvert : il suit.
    [HarmonyPostfix, HarmonyPatch(typeof(HudManager), nameof(HudManager.Update))]
    private static void ShowPlayersInReach()
    {
        if (Panels.Count == 0) return;
        var menu = Minigame.Instance == null ? null : Minigame.Instance.TryCast<ShapeshifterMinigame>();
        if (menu == null || !GameState.InGame || CustomRoles.OfLocalPlayer is not MenuRole role)
        {
            Panels.Clear();
            return;
        }

        var shown = 0;
        foreach (var (panel, id) in Panels)
        {
            if (panel == null) continue;
            var target = VotePower.FindAlive(id);
            var isShown = target != null && role.IsInReach(PlayerControl.LocalPlayer, target);
            if (panel.gameObject.activeSelf != isShown) panel.gameObject.SetActive(isShown);
            if (!isShown) continue;
            // Les cases du jeu : trois par ligne.
            panel.transform.localPosition = new Vector3(menu.XStart + shown % 3 * menu.XOffset, menu.YStart + shown / 3 * menu.YOffset, panel.transform.localPosition.z);
            shown++;
        }

        if (_justOpened && shown == 0)
        {
            Panels.Clear();
            menu.Close();
            HudManager.Instance.Notifier.AddDisconnectMessage("Aucun joueur assez proche.");
        }

        _justOpened = false;
    }

    // ---------------------------------------------------------------- choix, chez l'hôte

    // L'hôte passe par la première méthode, les autres joueurs par la seconde.
    [HarmonyPrefix, HarmonyPatch(typeof(PlayerControl), nameof(PlayerControl.CmdCheckShapeshift))]
    private static bool OnHostChoice(PlayerControl __instance, PlayerControl target) => OnChoice(__instance, target);

    [HarmonyPrefix, HarmonyPatch(typeof(PlayerControl), nameof(PlayerControl.CheckShapeshift))]
    private static bool OnChoice(PlayerControl __instance, PlayerControl target)
    {
        if (!GameState.AmHost || !GameState.InGame || CustomRoles.Of(__instance.PlayerId) is not MenuRole role) return true;
        __instance.RpcRejectShapeshift(); // Il ne prend jamais l'apparence de sa cible.
        if (KillPower.IsAlive(__instance) && target != null && !StatusLine.IsPaused && MeetingHud.Instance == null && role.Choose(__instance, target)) RestartCooldown(__instance);
        return false;
    }
}
