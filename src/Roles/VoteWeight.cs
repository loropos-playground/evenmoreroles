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
    // À la place du compte du jeu, dès que tout le monde a voté. Sans voix en plus, ou si le Juge est intervenu, le jeu compte lui-même.
    [HarmonyPrefix, HarmonyPatch(typeof(MeetingHud), nameof(MeetingHud.CheckForEndVoting))]
    private static bool OnCheck(MeetingHud __instance)
    {
        if (!GameState.AmHost || __instance.judgeOverrulesQueue is { Count: > 0 }) return true;
        if (__instance.state is MeetingHud.MeetingStates.Results or MeetingHud.MeetingStates.Proceeding) return true;

        var all = new List<MeetingHud.VoterState>();
        var extra = 0;
        foreach (var area in __instance.playerStates)
        {
            if (!area.AmDead && !area.DidVote) return true;
            var vote = new MeetingHud.VoterState { VoterId = area.PlayerId.Value, VotedForId = area.VotedForId.Value };
            all.Add(vote);
            var voter = IsVote(vote.VotedForId) ? VotePower.FindAlive(vote.VoterId) : null;
            if (voter == null || CustomRoles.Of(vote.VoterId) is not { } role) continue;
            for (var weight = role.VoteWeight(voter); weight > 1; weight--, extra++) all.Add(vote);
        }

        if (extra == 0) return true;

        var (winner, isTie) = Count(all);
        Plugin.Logger.LogInfo($"Votes : {extra} voix en plus, résultat {(isTie ? "égalité" : $"{winner}")}");
        __instance.RpcVotingComplete(new Il2CppStructArray<MeetingHud.VoterState>(all.ToArray()), isTie ? null : GameData.Instance.GetPlayerById(winner), isTie, false, 0);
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
