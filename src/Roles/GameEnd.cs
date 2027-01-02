using System.Collections.Generic;
using System.Linq;
using AmongUs.GameOptions;
using HarmonyLib;
using UnityEngine;

namespace EvenMoreRoles.Roles;

/// <summary>
/// Fin de partie. L'écran de fin de chaque joueur dépend des rôles que son jeu connaît : l'hôte les corrige juste avant.
/// Un Neutre qui gagne seul devient le seul « Imposteur » d'une victoire des Imposteurs : tous les autres lisent « Défaite », même sans le mod.
/// Un couple gagne de la même façon, avec Cupidon.
/// </summary>
[HarmonyPatch]
internal static class GameEnd
{
    private const float Delay = 0.8f; // Le temps que les rôles arrivent chez tout le monde.
    private const float EjectionMargin = 3f; // Après une éjection, les autres jeux peuvent encore remplacer le rôle du mort par le leur.

    private static readonly List<RoleBehaviour> Counted = new();
    private static List<byte>? _winners; // Un Neutre seul, ou un couple et Cupidon.
    private static bool _waiting;
    private static bool _ready;
    private static float _freeAt;
    private static float _heldUntil;

    /// <summary>Vrai quand un Neutre ou un couple a gagné mais que la partie n'est pas encore finie.</summary>
    public static bool IsSoloDecided => _winners != null;

    [HarmonyPostfix, HarmonyPatch(typeof(ShipStatus), nameof(ShipStatus.Start))]
    private static void OnGameStart()
    {
        _winners = null;
        _waiting = _ready = false;
        _heldUntil = _freeAt = 0f;
    }

    /// <summary>Le jeu ne cherche plus de gagnant pendant ce temps : un pouvoir est en train de changer les camps.</summary>
    public static void Hold(float seconds) => _heldUntil = Time.time + seconds;

    private static bool IsHeld => Time.time < _heldUntil || _winners != null || _waiting || Couple.IsTorn;

    /// <summary>La partie finit dès que possible : après l'éjection s'il y en a une.</summary>
    public static void WinAlone(CustomRole role)
    {
        if (CustomRoles.OwnerOf(role) is { } owner) Win(role.Id, Couple.WinnersWith(owner.PlayerId));
    }

    /// <summary>Même chose pour plusieurs joueurs, morts ou vifs.</summary>
    public static void Win(string reason, List<byte> winners)
    {
        if (!GameState.AmHost || _winners != null || _waiting || _ready) return;
        Plugin.Logger.LogInfo($"Victoire en solo : {reason}, {string.Join(", ", winners)}");
        _winners = winners;
    }

    /// <summary>Vrai si ce joueur gagne quand la partie finit par la victoire d'un camp.</summary>
    public static bool WinsWithTeam(NetworkedPlayerInfo data, GameOverReason reason)
    {
        var impostorsWin = GameManager.Instance.DidImpostorsWin(reason);
        if (CustomRoles.Of(data.PlayerId) is Cupid) return impostorsWin && Couple.WinsWithImpostors;
        if (CustomRoles.IsNeutral(data.PlayerId) || Couple.HasLeftCamp(data.PlayerId)) return false;
        return CustomRoles.IsConverted(data.PlayerId) ? impostorsWin : data.Role.DidWin(reason);
    }

    [HarmonyPostfix, HarmonyPatch(typeof(HudManager), nameof(HudManager.Update))]
    private static void Update()
    {
        if (_waiting || _ready || !GameState.AmHost || !GameState.InGame) return;
        // Noté même sans gagnant : un couple gagne souvent juste après une éjection.
        if (MeetingHud.Instance != null || ExileController.Instance != null) _freeAt = Time.time + EjectionMargin;
        if (_winners == null || Time.time < _freeAt) return;
        var winners = _winners.Where(id => GameData.Instance.GetPlayerById(id) is { Disconnected: false }).ToList();
        if (winners.Count == 0)
        {
            _winners = null; // Parti juste avant.
            return;
        }

        Stats.GameTracker.FinishSolo(winners);
        CustomRoles.Get<Camouflager>()?.Stop(atOnce: true);
        // Les Coéquipiers perdent déjà avec cette fin : seuls les gagnants et les Imposteurs changent de rôle.
        foreach (var player in PlayersWithRole())
            if (winners.Contains(player.PlayerId)) SetFinalRole(player, true);
            else if (player.Data.Role.IsImpostor || CustomRoles.IsConverted(player.PlayerId)) SetFinalRole(player, false);
        EndLater(GameOverReason.ImpostorsByKill, false);
    }

    // Une copie : changer un rôle pendant le parcours peut toucher la liste du jeu.
    private static List<PlayerControl> PlayersWithRole()
    {
        var players = new List<PlayerControl>();
        foreach (var player in PlayerControl.AllPlayerControls)
            if (player != null && player.Data != null && player.Data.Role != null) players.Add(player);
        return players;
    }

    [HarmonyPrefix, HarmonyPriority(Priority.First), HarmonyPatch(typeof(GameManager), nameof(GameManager.RpcEndGame))]
    private static bool BeforeEnd(GameOverReason endReason, bool showAd)
    {
        if (!GameState.AmHost || _ready) return true;
        if (_waiting || _winners != null) return false; // Le jeu redemande la fin à chaque image.

        CustomRoles.Get<Camouflager>()?.Stop(atOnce: true);
        // Pour le jeu, un Neutre est un Coéquipier : il gagnerait avec eux. Un converti l'est peut-être aussi, il gagnerait avec le mauvais camp.
        // Cupidon et les amoureux, eux, ne gagnent pas toujours avec le camp que leur jeu leur connaît.
        var impostorsWin = GameManager.Instance.DidImpostorsWin(endReason);
        var fixedPlayers = new List<(PlayerControl Player, bool AsImpostor)>();
        foreach (var player in PlayersWithRole())
        {
            var wins = WinsWithTeam(player.Data, endReason);
            if (wins != player.Data.Role.DidWin(endReason) || CustomRoles.IsConverted(player.PlayerId)) fixedPlayers.Add((player, wins == impostorsWin));
        }

        if (fixedPlayers.Count == 0) return true;
        Stats.GameTracker.FinishTeam(endReason); // Avant : un rôle de fantôme tue un vivant pour le jeu.
        foreach (var (player, asImpostor) in fixedPlayers) SetFinalRole(player, asImpostor);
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
        Couple.NoticeDeparture();
        if (IsHeld || Couple.IsWinning()) return false;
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
        if (!GameState.AmHost || !IsHeld && !Couple.IsWinning()) return true;
        __result = false;
        return false;
    }
}
