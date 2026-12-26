using EvenMoreRoles.Settings;
using HarmonyLib;
using UnityEngine;

namespace EvenMoreRoles.Features;

/// <summary>
/// Pour essayer le mod seul : la partie démarre avec un joueur et ne se termine jamais.
/// F9 : se tuer. F10 : lancer le sabotage des réacteurs sur Polus.
/// </summary>
[HarmonyPatch]
internal static class TestMode
{
    private static int? _normalMinPlayers;

    private static bool Active => GameState.AmHost && GameSettings.TestMode.Enabled;

    [HarmonyPrefix, HarmonyPatch(typeof(GameStartManager), nameof(GameStartManager.Update))]
    private static void AllowStartAlone(GameStartManager __instance)
    {
        if (Active) _normalMinPlayers ??= __instance.MinPlayers;
        else if (_normalMinPlayers == null) return;

        var minimum = Active ? 1 : _normalMinPlayers!.Value;
        if (__instance.MinPlayers == minimum) return;
        __instance.MinPlayers = minimum;
        __instance.LastPlayerCount = -1; // Force le jeu à recalculer l'état du bouton « Démarrer ».
    }

    [HarmonyPrefix, HarmonyPatch(typeof(LogicGameFlowNormal), nameof(LogicGameFlowNormal.CheckEndCriteria))]
    private static bool KeepPlaying() => !Active;

    [HarmonyPrefix, HarmonyPatch(typeof(GameManager), nameof(GameManager.CheckEndGameViaTasks))]
    private static bool KeepPlayingAfterTasks(ref bool __result)
    {
        if (!Active) return true;
        __result = false;
        return false;
    }

    [HarmonyPostfix, HarmonyPatch(typeof(HudManager), nameof(HudManager.Update))]
    private static void Shortcuts()
    {
        if (!Active || !GameState.InGame || MeetingHud.Instance != null) return;
        var player = PlayerControl.LocalPlayer;
        if (player == null || player.Data == null) return;

        if (Input.GetKeyDown(KeyCode.F9) && !player.Data.IsDead)
            player.RpcMurderPlayer(player, !FirstDeathShield.IsProtected(player));

        if (Input.GetKeyDown(KeyCode.F10) && ShipStatus.Instance.Type == ShipStatus.MapType.Pb)
            ShipStatus.Instance.RpcUpdateSystem(SystemTypes.Laboratory, ReactorSystemType.StartCountdown);
    }
}
