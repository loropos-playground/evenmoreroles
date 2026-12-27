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

    private static CustomRole? _solo;
    private static bool _waiting;
    private static bool _ready;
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
        _heldUntil = 0f;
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
        if (_solo == null || _waiting || _ready || !GameState.AmHost || !GameState.InGame || MeetingHud.Instance != null || ExileController.Instance != null) return;
        if (CustomRoles.OwnerOf(_solo) is not { } winner)
        {
            _solo = null; // Parti juste avant.
            return;
        }

        SoloResult = $"{Highlight.Bold(ModMessage.PlainName(winner))} a gagné seul. Son rôle : {Highlight.Paint(_solo.Name, _solo.Team)}.";
        Stats.GameTracker.FinishSolo(winner.PlayerId);
        CustomRoles.Get<Camouflager>()?.Stop(atOnce: true);
        foreach (var role in CustomRoles.InGame<FakeImpostor>()) role.Forget();
        foreach (var player in PlayerControl.AllPlayerControls) SetFinalRole(player, player != null && player.PlayerId == winner.PlayerId);
        EndLater(GameOverReason.ImpostorsByKill, false);
    }

    [HarmonyPrefix, HarmonyPriority(Priority.First), HarmonyPatch(typeof(GameManager), nameof(GameManager.RpcEndGame))]
    private static bool BeforeEnd(GameOverReason endReason, bool showAd)
    {
        if (!GameState.AmHost || _ready) return true;
        if (_waiting || _solo != null) return false; // Le jeu redemande la fin à chaque image.

        CustomRoles.Get<Camouflager>()?.Stop(atOnce: true);
        var mustWait = false;
        foreach (var role in CustomRoles.InGame<FakeImpostor>()) mustWait |= role.TellTruthBeforeEnd();

        // Pour le jeu, un Neutre est un Coéquipier : il gagnerait avec eux.
        if (GameManager.Instance.DidHumansWin(endReason))
        {
            var losers = CustomRoles.Neutrals();
            mustWait |= losers.Count > 0;
            Later.Run(0.3f, () =>
            {
                foreach (var loser in losers) SetFinalRole(loser, true);
            });
        }

        if (!mustWait) return true;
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

    private static void SetFinalRole(PlayerControl? player, bool asImpostor)
    {
        if (player == null || player.Data == null || player.Data.Disconnected) return;
        player.RpcSetRole(player.Data.IsDead
            ? asImpostor ? RoleTypes.ImpostorGhost : RoleTypes.CrewmateGhost
            : asImpostor ? RoleTypes.Impostor : RoleTypes.Crewmate, true);
    }

    // Les rôles changent juste avant la fin : le jeu en déduirait une autre victoire.
    [HarmonyPrefix, HarmonyPatch(typeof(LogicGameFlowNormal), nameof(LogicGameFlowNormal.CheckEndCriteria))]
    private static bool KeepWaiting() => !GameState.AmHost || !IsHeld;

    [HarmonyPrefix, HarmonyPatch(typeof(GameManager), nameof(GameManager.CheckEndGameViaTasks))]
    private static bool KeepWaitingAfterTasks(ref bool __result)
    {
        if (!GameState.AmHost || !IsHeld) return true;
        __result = false;
        return false;
    }
}
