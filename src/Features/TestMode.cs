using EvenMoreRoles.Settings;
using HarmonyLib;
using UnityEngine;

namespace EvenMoreRoles.Features;

/// <summary>
/// Pour essayer le mod seul ou à deux ou trois : la partie démarre avec un joueur et ne se termine que si un Neutre gagne.
/// À partir de quatre joueurs, la partie se termine normalement. Sous 10 joueurs, il permet aussi un essai Ranked (RankedMode.IsGameTest).
/// /test suivi d'un rôle : le choisir (TestRole). F8 : finir la partie, par une victoire des Imposteurs. F9 : se tuer. F10 : lancer le sabotage des réacteurs sur Polus.
/// </summary>
[HarmonyPatch]
internal static class TestMode
{
    private static int? _normalMinPlayers;
    private static bool _endLogged;

    // Le nombre de joueurs qu'il faut au jeu normal pour démarrer.
    private const int NormalGamePlayers = 4;

    /// <summary>Vrai si la partie en cours est un test. Fixé au lancement : des joueurs qui partent n'y changent rien.</summary>
    public static bool IsRunning { get; private set; }

    /// <summary>Vrai si une partie lancée avec les joueurs présents serait un test.</summary>
    public static bool WillRun => Chosen && Roles.CustomRoles.CountPlayers() < NormalGamePlayers;

    private static bool Chosen => GameState.AmHost && GameSettings.TestMode.Enabled;

    [HarmonyPostfix, HarmonyPatch(typeof(ShipStatus), nameof(ShipStatus.Start))]
    private static void OnGameStart()
    {
        var players = Roles.CustomRoles.CountPlayers();
        IsRunning = WillRun;
        _endLogged = false;
        if (GameState.AmHost) Plugin.Logger.LogInfo($"Partie lancée à {players} joueur(s), mode test : {(IsRunning ? "oui" : "non")}");
    }

    [HarmonyPrefix, HarmonyPatch(typeof(GameManager), nameof(GameManager.RpcEndGame))]
    private static void OnGameEnd(GameOverReason endReason)
    {
        if (_endLogged) return; // Le jeu redemande la fin à chaque image.
        _endLogged = true;
        Plugin.Logger.LogInfo($"Fin de partie : {endReason}");
    }

    [HarmonyPrefix, HarmonyPatch(typeof(GameStartManager), nameof(GameStartManager.Update))]
    private static void AllowStartAlone(GameStartManager __instance)
    {
        if (Chosen) _normalMinPlayers ??= __instance.MinPlayers;
        else if (_normalMinPlayers == null) return;

        var minimum = Chosen ? 1 : _normalMinPlayers!.Value;
        if (__instance.MinPlayers == minimum) return;
        __instance.MinPlayers = minimum;
        __instance.LastPlayerCount = -1; // Force le jeu à recalculer l'état du bouton « Démarrer ».
    }

    [HarmonyPrefix, HarmonyPatch(typeof(LogicGameFlowNormal), nameof(LogicGameFlowNormal.CheckEndCriteria))]
    private static bool KeepPlaying() => !IsRunning;

    // Après une éjection, le jeu garde l'écran noir s'il croit la partie finie : il attend un écran de fin qui ne viendrait pas.
    [HarmonyPostfix, HarmonyPatch(typeof(LogicGameFlowNormal), nameof(LogicGameFlowNormal.IsGameOverDueToDeath))]
    private static void NoBlackScreen(ref bool __result)
    {
        if (IsRunning) __result = false;
    }

    [HarmonyPrefix, HarmonyPatch(typeof(GameManager), nameof(GameManager.CheckEndGameViaTasks))]
    private static bool KeepPlayingAfterTasks(ref bool __result)
    {
        if (!IsRunning) return true;
        __result = false;
        return false;
    }

    [HarmonyPostfix, HarmonyPatch(typeof(HudManager), nameof(HudManager.Update))]
    private static void Shortcuts()
    {
        var isRankedTest = GameState.AmHost && RankedMode.IsGameTest; // À 6 joueurs par exemple : la partie se termine normalement, ou avec F8.
        if (!IsRunning && !isRankedTest || !GameState.InGame || MeetingHud.Instance != null || ExileController.Instance != null) return;
        var player = PlayerControl.LocalPlayer;
        if (player == null || player.Data == null) return;

        if (Input.GetKeyDown(KeyCode.F8))
        {
            GameManager.Instance.RpcEndGame(GameOverReason.ImpostorsByKill, false);
            return;
        }

        if (!IsRunning) return;
        if (Input.GetKeyDown(KeyCode.F9) && !player.Data.IsDead)
            player.RpcMurderPlayer(player, !FirstDeathShield.IsProtected(player));

        if (Input.GetKeyDown(KeyCode.F10) && ShipStatus.Instance.Type == ShipStatus.MapType.Pb)
            ShipStatus.Instance.RpcUpdateSystem(SystemTypes.Laboratory, ReactorSystemType.StartCountdown);
    }
}
