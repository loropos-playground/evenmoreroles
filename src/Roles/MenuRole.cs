using AmongUs.GameOptions;
using HarmonyLib;
using Hazel;
using InnerNet;

namespace EvenMoreRoles.Roles;

/// <summary>
/// Imposteur dont le pouvoir se lance avec le menu du Métamorphe, sans jamais se transformer. Cela marche aussi sans le mod.
/// </summary>
[HarmonyPatch]
internal abstract class MenuRole : CustomRole
{
    private const float ScreenMargin = 2f; // Les joueurs les plus lents finissent l'éjection après l'hôte.

    private bool _isNewRound; // Le cooldown doit repartir en entier après une réunion.

    public override Team Team => Team.Impostor;
    public override RoleTypes BaseType => RoleTypes.Shapeshifter;

    /// <summary>Texte du bouton avec le mod.</summary>
    protected abstract string ButtonLabel { get; }

    /// <summary>Appelé chez l'hôte quand il choisit un joueur. Renvoie vrai si le pouvoir est lancé.</summary>
    protected abstract bool Choose(PlayerControl player, PlayerControl target);

    public override void OnGameStart() => _isNewRound = false;

    public override void BeforeMeeting() => _isNewRound = true;

    public override void OnUpdate(PlayerControl player)
    {
        if (!_isNewRound) return;
        _isNewRound = false;
        RestartCooldown(player);
        if (!player.AmOwner) Later.Run(ScreenMargin, () => { if (KillPower.IsAlive(player) && MeetingHud.Instance == null) RestartCooldown(player); });
    }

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

    // Le jeu relance le cooldown d'un pouvoir quand son joueur protège quelqu'un, quel que soit son rôle.
    // Ici, il se protège lui-même, et lui seul reçoit le message.
    private static void RestartCooldown(PlayerControl player)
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
    private static void UseOwnCooldown(ShapeshifterRole __instance)
    {
        if (GameState.AmHost && __instance.Player != null && __instance.Player.AmOwner && CustomRoles.OfLocalPlayer is MenuRole { ShapeshiftCooldown: { } cooldown })
            __instance.cooldownSecondsRemaining = cooldown;
    }

    [HarmonyPostfix, HarmonyPatch(typeof(HudManager), nameof(HudManager.Update))]
    private static void DrawLabel(HudManager __instance)
    {
        if (!GameState.InGame || CustomRoles.OfLocalPlayer is not MenuRole role || GameState.LocalPlayerIsDead) return;
        var button = __instance.AbilityButton;
        if (button != null && button.isActiveAndEnabled && button.buttonLabelText.text != role.ButtonLabel) button.OverrideText(role.ButtonLabel);
    }
}
