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

    [HarmonyPostfix, HarmonyPatch(typeof(PhantomRole), nameof(PhantomRole.SetCooldown))]
    private static void UseOwnVanishCooldown(PhantomRole __instance)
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

    /// <summary>Faux si ce joueur est trop loin. Avec le mod, le menu ne le montre pas.</summary>
    protected virtual bool IsInReach(PlayerControl player, PlayerControl target) => true;

    // ---------------------------------------------------------------- menu, chez le joueur qui a le mod

    private static readonly List<(ShapeshifterPanel Panel, byte Player)> Panels = new();
    private static bool _justOpened;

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

/// <summary>Pouvoir lancé avec le bouton « Disparaître » du Fantôme. L'hôte refuse chaque disparition : il reste visible pour les autres.</summary>
[HarmonyPatch]
internal abstract class VanishRole : AbilityRole
{
    private const float FirstKillCooldown = 10f; // Le jeu raccourcit celui du début de partie.
    private const float VanishTime = 1.5f; // La fin de son animation peut le rendre de nouveau invisible, pour lui seul.

    private float _killReadyAt;
    private float _readyAt;
    private int _request;
    private bool _isFirstRound;

    public override RoleTypes BaseType => RoleTypes.Phantom;

    /// <summary>Appelé chez l'hôte quand il utilise son bouton. Renvoie vrai si le pouvoir est lancé.</summary>
    protected abstract bool Press(PlayerControl player);

    public override void OnGameStart()
    {
        base.OnGameStart();
        _killReadyAt = _readyAt = 0f;
        _request++;
        _isFirstRound = true;
    }

    public override void BeforeMeeting()
    {
        base.BeforeMeeting();
        _killReadyAt = 0f;
        _request++;
        _isFirstRound = false;
    }

    public override void OnUpdate(PlayerControl player)
    {
        // Avant le cooldown du nouveau round, au cas où son bouton serait resté sur « Apparaître ».
        if (_killReadyAt == 0f && !_isFirstRound && !player.AmOwner) Send(player, writer => WriteAppear(writer, player));
        base.OnUpdate(player);
        if (_killReadyAt != 0f) return;
        var cooldown = GameManager.Instance.LogicOptions.GetKillCooldown();
        if (!_isFirstRound) _readyAt = Time.time + (AbilityCooldown ?? 0f);
        _killReadyAt = Time.time + (_isFirstRound ? Mathf.Min(cooldown, FirstKillCooldown) : cooldown);
    }

    [HarmonyPostfix, HarmonyPatch(typeof(PlayerControl), nameof(PlayerControl.MurderPlayer))]
    private static void OnMurder(PlayerControl __instance, MurderResultFlags resultFlags)
    {
        if (GameState.AmHost && GameState.InGame && (resultFlags & MurderResultFlags.Succeeded) != 0 && CustomRoles.Of(__instance.PlayerId) is VanishRole role)
            role._killReadyAt = Time.time + GameManager.Instance.LogicOptions.GetKillCooldown();
    }

    // Les demandes d'un autre joueur : disparaître, ou apparaître si son bouton est resté bloqué. Le jeu ne passe pas toujours par CheckVanish pour la traiter : il faut la lire à l'arrivée.
    [HarmonyPrefix, HarmonyPatch(typeof(PlayerControl), nameof(PlayerControl.HandleRpc))]
    private static bool OnRequest(PlayerControl __instance, byte callId)
    {
        if (callId is not ((byte)RpcCalls.CheckVanish or (byte)RpcCalls.CheckAppear) || !GameState.AmHost || !GameState.InGame || CustomRoles.Of(__instance.PlayerId) is not VanishRole role) return true;
        var isUsed = callId == (byte)RpcCalls.CheckVanish && role.CanPress(__instance) && role.Press(__instance);
        if (isUsed) role._readyAt = Time.time + (role.AbilityCooldown ?? 0f);
        Plugin.Logger.LogInfo($"Pouvoir : {role.Id} {__instance.PlayerId} demande à {(callId == (byte)RpcCalls.CheckVanish ? "disparaître" : "apparaître")}, pouvoir {(isUsed ? "lancé" : "non lancé")}");
        role.Refuse(__instance);
        return false;
    }

    // L'hôte n'a rien à demander : son bouton lance le pouvoir directement.
    [HarmonyPrefix, HarmonyPatch(typeof(PhantomRole), nameof(PhantomRole.UseAbility))]
    private static bool OnHostClick(PhantomRole __instance)
    {
        var player = __instance.Player;
        if (!GameState.AmHost || !GameState.InGame || player == null || !player.AmOwner || CustomRoles.Of(player.PlayerId) is not VanishRole role) return true;
        if (!__instance.IsCoolingDown && player.CanMove && role.CanPress(player) && role.Press(player)) RestartCooldown(player);
        return false;
    }

    private bool CanPress(PlayerControl player) => KillPower.IsAlive(player) && !StatusLine.IsPaused && MeetingHud.Instance == null;

    // Son jeu l'a déjà rendu invisible, pour lui seul. Recevoir de nouveau son rôle remet tout à zéro : le cooldown doit suivre dans le même envoi.
    // La fin de son animation peut pourtant arriver après et bloquer son bouton sur « Apparaître » : on lui redit d'apparaître un peu plus tard.
    private void Refuse(PlayerControl player)
    {
        var request = ++_request;
        Send(player, writer =>
        {
            WriteAppear(writer, player);
            WriteRole(writer, player);
            if (Time.time < _readyAt) WriteCooldown(writer, player);
        });
        GiveBackKillCooldown(player);

        Later.Run(VanishTime, () =>
        {
            if (request != _request || !KillPower.IsAlive(player) || StatusLine.IsPaused || MeetingHud.Instance != null) return;
            var isUsed = Time.time < _readyAt;
            Send(player, writer =>
            {
                WriteAppear(writer, player);
                // Apparaître peut lancer le cooldown : sans pouvoir lancé, son rôle le remet à zéro.
                if (isUsed) WriteCooldown(writer, player);
                else WriteRole(writer, player);
            });
            if (!isUsed) GiveBackKillCooldown(player);
        });
    }

    // Son Kill cooldown peut repartir de zéro avec son rôle : on lui rend ce qu'il en restait.
    private void GiveBackKillCooldown(PlayerControl player) => Later.Run(0.2f, () =>
    {
        if (!KillPower.IsAlive(player) || StatusLine.IsPaused || MeetingHud.Instance != null) return;
        KillPower.RestartCooldown(player, player, Mathf.Max(_killReadyAt - Time.time, 1f)); // Le temps que ses vrais réglages lui reviennent.
    });

    private static void Send(PlayerControl player, System.Action<MessageWriter> write)
    {
        var writer = MessageWriter.Get(SendOption.Reliable);
        writer.StartMessage(6); // Données de jeu pour un seul joueur.
        writer.Write(AmongUsClient.Instance.GameId);
        writer.WritePacked(player.OwnerId);
        write(writer);
        writer.EndMessage();
        AmongUsClient.Instance.SendOrDisconnect(writer);
        writer.Recycle();
    }

    private static void WriteAppear(MessageWriter writer, PlayerControl player)
    {
        StartRpc(writer, player, RpcCalls.StartAppear);
        writer.Write(false); // Sans animation.
        writer.EndMessage();
    }

    private void WriteRole(MessageWriter writer, PlayerControl player)
    {
        StartRpc(writer, player, RpcCalls.SetRole);
        writer.Write((ushort)(player.Data.IsDead ? player.Data.Role.Role : BaseType));
        writer.Write(true); // Remplace le rôle déjà reçu.
        writer.EndMessage();
    }

    private static void WriteCooldown(MessageWriter writer, PlayerControl player)
    {
        StartRpc(writer, player, RpcCalls.ProtectPlayer);
        writer.WriteNetObject(player);
        writer.Write(0);
        writer.EndMessage();
    }

    private static void StartRpc(MessageWriter writer, PlayerControl player, RpcCalls call)
    {
        writer.StartMessage(2);
        writer.WritePacked(player.NetId);
        writer.Write((byte)call);
    }
}
