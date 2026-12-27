using System.Collections.Generic;
using HarmonyLib;
using Il2CppInterop.Runtime.InteropTypes.Arrays;

namespace EvenMoreRoles.Roles;

/// <summary>
/// Votes qui comptent plusieurs fois : l'hôte refait le compte juste avant d'annoncer le résultat.
/// Chaque voix en plus est aussi montrée à la table, sinon le résultat ne correspondrait pas aux votes affichés.
/// </summary>
[HarmonyPatch]
internal static class VoteWeight
{
    private static bool _sending;

    [HarmonyPrefix, HarmonyPatch(typeof(MeetingHud), nameof(MeetingHud.RpcVotingComplete))]
    private static bool OnResult(MeetingHud __instance, Il2CppStructArray<MeetingHud.VoterState> states, NetworkedPlayerInfo exiled, bool tie, bool wasOverruled, ushort overruleNonce)
    {
        if (_sending || !GameState.AmHost || wasOverruled) return true;

        var all = new List<MeetingHud.VoterState>();
        foreach (var vote in states)
        {
            all.Add(vote);
            if (!IsVote(vote.VotedForId)) continue;
            var voter = VotePower.FindAlive(vote.VoterId);
            var role = voter == null ? null : CustomRoles.Of(vote.VoterId);
            for (var extra = role?.VoteWeight(voter!) ?? 1; extra > 1; extra--) all.Add(vote);
        }

        if (all.Count == states.Length) return true;

        var (winner, isTie) = Count(all);
        Plugin.Logger.LogInfo($"Votes : {all.Count - states.Length} voix en plus, résultat {(isTie ? "égalité" : $"{winner}")}");
        _sending = true;
        try { __instance.RpcVotingComplete(new Il2CppStructArray<MeetingHud.VoterState>(all.ToArray()), isTie ? null : GameData.Instance.GetPlayerById(winner), isTie, false, overruleNonce); }
        finally { _sending = false; }
        return false;
    }

    // « Passer » compte comme une cible. Il ne correspond à aucun joueur, donc personne n'est éjecté.
    private static (byte Winner, bool Tie) Count(List<MeetingHud.VoterState> votes)
    {
        var counts = new Dictionary<byte, int>();
        foreach (var vote in votes)
            if (IsVote(vote.VotedForId)) counts[vote.VotedForId] = counts.GetValueOrDefault(vote.VotedForId) + 1;

        byte winner = PlayerVoteArea.SkippedVote;
        var best = 0;
        var tie = false;
        foreach (var (target, count) in counts)
        {
            if (count < best) continue;
            tie = count == best;
            best = count;
            winner = target;
        }

        return (winner, tie);
    }

    private static bool IsVote(byte target) =>
        target != PlayerVoteArea.HasNotVoted && target != PlayerVoteArea.MissedVote && target != PlayerVoteArea.DeadVote;
}
