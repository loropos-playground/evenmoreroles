using System.Collections.Generic;
using AmongUs.GameOptions;
using EvenMoreRoles.Chat;
using HarmonyLib;
using UnityEngine;

namespace EvenMoreRoles.Roles;

/// <summary>
/// Fin de partie. L'écran de fin de chaque joueur dépend des rôles que son jeu connaît : l'hôte les corrige juste avant.
/// Un Neutre qui gagne seul devient le seul « Imposteur » d'une victoire des Imposteurs : tous les autres lisent « Défaite », même sans le mod.
/// </summary>
[HarmonyPatch]
internal static class GameEnd
{
    private const float Delay = 0.8f; // Le temps que les rôles arrivent chez tout le monde.
    private const float EjectionMargin = 3f; // Après une éjection, les autres jeux peuvent encore remplacer le rôle du mort par le leur.

    private static readonly List<RoleBehaviour> Counted = new();
    private static CustomRole? _solo;
    private static bool _waiting;
    private static bool _ready;
    private static float _freeAt;
    private static float _heldUntil;

    /// <summary>Vrai quand un Neutre a gagné mais que la partie n'est pas encore finie.</summary>
    public static bool IsSoloDecided => _solo != null;

    /// <summary>Qui a gagné seul la dernière partie, pour le dire à tous dans le lobby.</summary>
    public static string? SoloResult { get; private set; }

    [HarmonyPostfix, HarmonyPatch(typeof(ShipStatus), nameof(ShipStatus.Start))]
    private static void OnGameStart()
    {
        _solo = null;
        _waiting = _ready = false;
        SoloResult = null;
        _heldUntil = _freeAt = 0f;
    }

    /// <summary>Le jeu ne cherche plus de gagnant pendant ce temps : un pouvoir est en train de changer les camps.</summary>
    public static void Hold(float seconds) => _heldUntil = Time.time + seconds;

    private static bool IsHeld => Time.time < _heldUntil || _solo != null || _waiting;

    /// <summary>La partie finit dès que possible : après l'éjection s'il y en a une.</summary>
    public static void WinAlone(CustomRole role)
    {
        if (!GameState.AmHost || _solo != null || _waiting || _ready) return;
        Plugin.Logger.LogInfo($"Victoire en solo : {role.Id}");
        _solo = role;
    }

    [HarmonyPostfix, HarmonyPatch(typeof(HudManager), nameof(HudManager.Update))]
    private static void Update()
    {
        if (_solo == null || _waiting || _ready || !GameState.AmHost || !GameState.InGame) return;
        if (MeetingHud.Instance != null || ExileController.Instance != null) _freeAt = Time.time + EjectionMargin;
        if (Time.time < _freeAt) return;
        if (CustomRoles.OwnerOf(_solo) is not { } winner)
        {
            _solo = null; // Parti juste avant.
            return;
        }

        SoloResult = $"{Highlight.Bold(ModMessage.PlainName(winner))} a gagné seul. Son rôle : {Highlight.Paint(_solo.Name, _solo.Team)}.";
        Stats.GameTracker.FinishSolo(winner.PlayerId);
        CustomRoles.Get<Camouflager>()?.Stop(atOnce: true);
        // Les Coéquipiers perdent déjà avec cette fin : seuls le gagnant et les Imposteurs changent de rôle.
        var players = new List<PlayerControl>();
        foreach (var player in PlayerControl.AllPlayerControls)
            if (player != null && player.Data != null && player.Data.Role != null) players.Add(player);
        foreach (var player in players)
            if (player.PlayerId == winner.PlayerId) SetFinalRole(player, true);
            else if (player.Data.Role.IsImpostor || CustomRoles.IsConverted(player.PlayerId)) SetFinalRole(player, false);
        EndLater(GameOverReason.ImpostorsByKill, false);
    }

    [HarmonyPrefix, HarmonyPriority(Priority.First), HarmonyPatch(typeof(GameManager), nameof(GameManager.RpcEndGame))]
    private static bool BeforeEnd(GameOverReason endReason, bool showAd)
    {
        if (!GameState.AmHost || _ready) return true;
        if (_waiting || _solo != null) return false; // Le jeu redemande la fin à chaque image.

        CustomRoles.Get<Camouflager>()?.Stop(atOnce: true);
        // Pour le jeu, un Neutre est un Coéquipier : il gagnerait avec eux. Un converti l'est peut-être aussi, il gagnerait avec le mauvais camp.
        var fixedPlayers = CustomRoles.ConvertedPlayers();
        if (GameManager.Instance.DidHumansWin(endReason)) fixedPlayers.AddRange(CustomRoles.Neutrals());
        if (fixedPlayers.Count == 0) return true;
        Stats.GameTracker.FinishTeam(endReason); // Avant : un rôle de fantôme tue un vivant pour le jeu.
        foreach (var player in fixedPlayers) SetFinalRole(player, true);
        EndLater(endReason, showAd);
        return false;
    }

    private static void EndLater(GameOverReason reason, bool showAd)
    {
        _waiting = true;
        Later.Run(Delay, () =>
        {
            _ready = true;
            GameManager.Instance.RpcEndGame(reason, showAd);
        });
    }

    // Un rôle de fantôme, même pour un vivant : c'est le changement que le jeu accepte à tout moment, et il gagne ou perd avec le même camp.
    private static void SetFinalRole(PlayerControl player, bool asImpostor)
    {
        if (player == null || player.Data == null || player.Data.Disconnected) return;
        RoleChange.Apply(player, asImpostor ? RoleTypes.ImpostorGhost : RoleTypes.CrewmateGhost);
    }

    // Les rôles changent juste avant la fin : le jeu en déduirait une autre victoire.
    [HarmonyPrefix, HarmonyPatch(typeof(LogicGameFlowNormal), nameof(LogicGameFlowNormal.CheckEndCriteria))]
    private static bool KeepWaiting()
    {
        if (!GameState.AmHost) return true;
        if (IsHeld) return false;
        // Un converti que le jeu croit encore Coéquipier compte comme Imposteur, le temps du calcul.
        foreach (var player in CustomRoles.ConvertedPlayers())
        {
            if (player.Data.IsDead || player.Data.Role is not { TeamType: RoleTeamTypes.Crewmate } role) continue;
            role.TeamType = RoleTeamTypes.Impostor;
            Counted.Add(role);
        }

        return true;
    }

    [HarmonyFinalizer, HarmonyPatch(typeof(LogicGameFlowNormal), nameof(LogicGameFlowNormal.CheckEndCriteria))]
    private static void AfterCount()
    {
        foreach (var role in Counted) role.TeamType = RoleTeamTypes.Crewmate;
        Counted.Clear();
    }

    [HarmonyPrefix, HarmonyPatch(typeof(GameManager), nameof(GameManager.CheckEndGameViaTasks))]
    private static bool KeepWaitingAfterTasks(ref bool __result)
    {
        if (!GameState.AmHost || !IsHeld) return true;
        __result = false;
        return false;
    }
}
