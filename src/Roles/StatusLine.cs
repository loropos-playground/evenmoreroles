using System.Collections.Generic;
using HarmonyLib;

namespace EvenMoreRoles.Roles;

/// <summary>
/// Information d'un pouvoir qui change pendant la partie, pour un seul joueur, par exemple la salle d'un joueur suivi.
/// Elle est écrite au-dessus de son pseudo, pour ceux qui n'ont pas le mod, et disparaît pendant les réunions.
/// Avec le mod, DeadRoleInfo la retire et le pouvoir a son propre affichage.
/// </summary>
[HarmonyPatch]
internal static class StatusLine
{
    // Chez l'hôte : ce que lit chaque joueur.
    private static readonly Dictionary<byte, string> Lines = new();
    private static bool _paused;
    private static bool _meetingSeen;

    public static string? Of(byte playerId) => Lines.TryGetValue(playerId, out var text) ? text : null;

    /// <summary>Vrai du début d'une réunion à la fin de l'éjection.</summary>
    public static bool IsPaused
    {
        get
        {
            if (!_paused) return false;
            if (MeetingHud.Instance != null) _meetingSeen = true;
            else if (_meetingSeen && ExileController.Instance == null) _paused = false;
            return _paused;
        }
    }

    /// <param name="text">Une ligne par information. Vide pour ne plus rien afficher.</param>
    public static void Set(PlayerControl player, string text)
    {
        if (!GameState.AmHost || player.AmOwner || (Of(player.PlayerId) ?? "") == text) return;
        if (text == "") Lines.Remove(player.PlayerId);
        else Lines[player.PlayerId] = text;

        Chat.ModMessage.SendName(player, player, RoleDisplay.NameSeenBy(player, player));
    }

    [HarmonyPostfix, HarmonyPatch(typeof(ShipStatus), nameof(ShipStatus.Start))]
    private static void OnGameStart()
    {
        Lines.Clear();
        _paused = _meetingSeen = false;
    }

    // Avant l'annonce de la réunion : sinon, elle garderait la ligne dans les pseudos des joueurs sans le mod.
    [HarmonyPrefix, HarmonyPatch(typeof(PlayerControl), nameof(PlayerControl.RpcStartMeeting))]
    private static void BeforeMeeting()
    {
        if (!GameState.AmHost) return;
        _paused = true;
        _meetingSeen = false;
        foreach (var player in PlayerControl.AllPlayerControls)
            if (player != null && player.Data != null && !player.Data.Disconnected) Set(player, "");
    }

    // Au cas où une réunion commencerait sans passer par l'annonce ci-dessus.
    [HarmonyPostfix, HarmonyPatch(typeof(MeetingHud), nameof(MeetingHud.Start))]
    private static void OnMeetingStart()
    {
        if (_paused || !GameState.AmHost) return;
        Plugin.Logger.LogWarning("Réunion sans annonce : lignes des pouvoirs retirées en retard");
        BeforeMeeting();
    }
}
