using HarmonyLib;
using InnerNet;

namespace EvenMoreRoles.Roles;

/// <summary>
/// Pouvoir utilisé en votant : l'hôte n'enregistre pas le vote et rend la main au joueur, qui revote.
/// Les autres fonctions qui suivent <c>CastVote</c> doivent ignorer ces votes grâce à <c>__runOriginal</c>.
/// </summary>
[HarmonyPatch]
internal static class VotePower
{
    [HarmonyPrefix, HarmonyPatch(typeof(MeetingHud), nameof(MeetingHud.CastVote), typeof(PlayerId), typeof(PlayerId))]
    private static bool OnVote(MeetingHud __instance, PlayerId srcPlayerId, PlayerId suspectPlayerId)
    {
        if (!GameState.AmHost) return true;
        var role = CustomRoles.Of(srcPlayerId.Value);
        if (role == null || !CanVote(__instance, srcPlayerId.Value)) return true;

        // Un vote qui ne vise personne est un « passer » : il compte toujours.
        var voter = FindAlive(srcPlayerId.Value);
        var target = FindAlive(suspectPlayerId.Value);
        var used = voter != null && target != null && role.UsesVote(voter, target);

        // Numéros des joueurs seulement, sans pseudo. 253 et plus : « passer ».
        Plugin.Logger.LogInfo($"Pouvoir : {role.Id} {srcPlayerId.Value} vise {suspectPlayerId.Value}, vote {(used ? "annulé" : "compté")}");
        if (!used) return true;

        // Un peu après : chez l'hôte, le jeu n'a pas fini de fermer ses propres boutons de vote.
        Later.Run(0.1f, () =>
        {
            var meeting = MeetingHud.Instance;
            if (meeting != null && meeting.CurrentState is not (MeetingHud.MeetingStates.Results or MeetingHud.MeetingStates.Proceeding))
                meeting.RpcClearVote(srcPlayerId);
        });
        return false;
    }

    private static bool CanVote(MeetingHud meeting, byte playerId)
    {
        foreach (var area in meeting.playerStates)
            if (area != null && area.PlayerId.Value == playerId) return !area.AmDead && !area.DidVote;
        return false;
    }

    // « ROUGE » ou « rouge » selon la langue du jeu.
    public static string ColorName(PlayerControl player)
    {
        var name = Palette.GetColorName(player.Data.DefaultOutfit.ColorId);
        return name.Length == 0 ? Chat.ModMessage.PlainName(player) : char.ToUpperInvariant(name[0]) + name[1..].ToLowerInvariant();
    }

    public static PlayerControl? FindAlive(byte playerId)
    {
        foreach (var player in PlayerControl.AllPlayerControls)
        {
            if (player == null || player.PlayerId != playerId) continue;
            return player.Data != null && player.Data.Role != null && !player.Data.IsDead && !player.Data.Disconnected ? player : null;
        }

        return null;
    }
}
