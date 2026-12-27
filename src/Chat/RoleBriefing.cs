using System.Collections.Generic;
using EvenMoreRoles.Roles;
using HarmonyLib;

namespace EvenMoreRoles.Chat;

/// <summary>
/// À la première réunion, chaque joueur reçoit en privé la fiche de son rôle, rôles de base compris.
/// Pas avant : le jeu ferme le chat aux vivants hors réunion.
/// </summary>
[HarmonyPatch]
internal static class RoleBriefing
{
    /// <summary>Dans une partie pleine, toutes les fiches sont parties après ce délai.</summary>
    public const float Duration = 5f;

    private const float FirstDelay = 1.5f;
    private const float TimeBetweenPlayers = 0.2f;

    private static readonly Dictionary<byte, (string Title, string Text)> Waiting = new();

    // Préparées à la fin de l'écran des rôles : le jeu remplace ensuite le rôle d'un joueur qui meurt.
    [HarmonyPostfix, HarmonyPatch(typeof(HudManager), nameof(HudManager.OnGameStart))]
    private static void OnIntroEnded()
    {
        Waiting.Clear();
        if (!GameState.AmHost || !GameState.InGame) return;
        foreach (var data in GameData.Instance.AllPlayers)
            if (data != null && !data.Disconnected && data.Role != null) Waiting[data.PlayerId] = RoleGuide.Describe(NameOf(data));
    }

    [HarmonyPostfix, HarmonyPatch(typeof(MeetingHud), nameof(MeetingHud.Start))]
    private static void OnMeetingStart()
    {
        if (!GameState.AmHost || Waiting.Count == 0) return;
        var delay = FirstDelay;
        foreach (var player in PlayerControl.AllPlayerControls)
        {
            if (player == null || !Waiting.TryGetValue(player.PlayerId, out var sheet)) continue;
            Later.Run(delay, () =>
            {
                if (player != null && player.Data != null && !player.Data.Disconnected)
                    ModMessage.SendPrivate(player, $"Ton rôle : {sheet.Title}", sheet.Text);
            });
            delay += TimeBetweenPlayers;
        }

        Waiting.Clear();
    }

    // Le nom du Juge vient du jeu, dans la langue de l'hôte : sa fiche utilise le nôtre.
    private static string NameOf(NetworkedPlayerInfo data) =>
        VanillaRoles.IsKept(data.Role.Role) ? PlannedRole.Judge.Name : CustomRoles.RoleName(data);
}
