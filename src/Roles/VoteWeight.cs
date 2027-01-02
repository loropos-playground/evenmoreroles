using System.Collections.Generic;
using System.Linq;
using EvenMoreRoles.Chat;
using HarmonyLib;
using Il2CppInterop.Runtime.InteropTypes.Arrays;

namespace EvenMoreRoles.Roles;

/// <summary>
/// Votes qui comptent plusieurs fois, et égalités tranchées par l'Arbitre : l'hôte refait le compte juste avant d'annoncer le résultat.
/// Chaque voix en plus est aussi montrée à la table, sinon le résultat ne correspondrait pas aux votes affichés.
/// </summary>
[HarmonyPatch]
internal static class VoteWeight
{
    // À la place du compte du jeu, dès que tout le monde a voté. Sans voix en plus, sans vote ignoré, ou si le Juge est intervenu, le jeu compte lui-même.
    [HarmonyPrefix, HarmonyPatch(typeof(MeetingHud), nameof(MeetingHud.CheckForEndVoting))]
    private static bool OnCheck(MeetingHud __instance)
    {
        if (!GameState.AmHost || __instance.judgeOverrulesQueue is { Count: > 0 }) return true;
        if (__instance.state is MeetingHud.MeetingStates.Results or MeetingHud.MeetingStates.Proceeding) return true;

        var all = new List<MeetingHud.VoterState>();
        var ignored = new List<byte>(); // Leur vote s'affiche, mais ne compte pas.
        var extra = 0;
        foreach (var area in __instance.playerStates)
        {
            if (!area.AmDead && !area.DidVote) return true;
            var vote = new MeetingHud.VoterState { VoterId = area.PlayerId.Value, VotedForId = area.VotedForId.Value };
            all.Add(vote);
            if (VotePower.IsDead(vote.VotedForId))
            {
                ignored.Add(vote.VoterId); // Un mort ne doit jamais être éjecté.
                continue;
            }

            var voter = IsVote(vote.VotedForId) ? VotePower.FindAlive(vote.VoterId) : null;
            if (voter == null || CustomRoles.Of(vote.VoterId) is not { } role) continue;
            var weight = role.VoteWeight(voter, vote.VotedForId);
            if (weight == 0) ignored.Add(vote.VoterId);
            for (; weight > 1; weight--, extra++) all.Add(vote);
        }

        var (winner, tied) = Count(all.Where(vote => !ignored.Contains(vote.VoterId)));
        var isTie = tied.Count > 1;
        // Il choisit entre des joueurs : à égalité avec « passer », personne n'est éjecté.
        var decider = isTie && !tied.Contains(PlayerVoteArea.SkippedVote) ? AddOns.FindAlive<Tiebreaker>() : null;
        if (decider is { } found)
        {
            var choice = all.First(vote => vote.VoterId == found.Player.PlayerId).VotedForId;
            if (VotePower.FindAlive(choice) != null && (!found.AddOn.MustBeTied || tied.Contains(choice))) (winner, isTie) = (choice, false);
            else decider = null;
        }

        if (extra == 0 && ignored.Count == 0 && decider == null) return true;

        Plugin.Logger.LogInfo($"Votes : {extra} voix en plus, résultat {(isTie ? "égalité" : $"{winner}")}{(decider == null ? "" : ", tranché par l'Arbitre")}");
        __instance.RpcVotingComplete(new Il2CppStructArray<MeetingHud.VoterState>(all.ToArray()), isTie ? null : GameData.Instance.GetPlayerById(winner), isTie, false, 0);
        if (decider is { AddOn.IsAnnounced: true }) Later.Run(0.5f, () => ModMessage.SendPublic("Vote", $"{Highlight.Bold("Égalité tranchée")}."));
        return false;
    }

    // « Passer » compte comme une cible. Il ne correspond à aucun joueur, donc personne n'est éjecté.
    private static (byte Winner, List<byte> Tied) Count(IEnumerable<MeetingHud.VoterState> votes)
    {
        var counts = new Dictionary<byte, int>();
        foreach (var vote in votes)
            if (IsVote(vote.VotedForId)) counts[vote.VotedForId] = counts.GetValueOrDefault(vote.VotedForId) + 1;

        byte winner = PlayerVoteArea.SkippedVote;
        var best = 0;
        var tied = new List<byte>();
        foreach (var (target, count) in counts)
        {
            if (count < best) continue;
            if (count > best) tied.Clear();
            tied.Add(target);
            best = count;
            winner = target;
        }

        return (winner, tied);
    }

    private static bool IsVote(byte target) =>
        target != PlayerVoteArea.HasNotVoted && target != PlayerVoteArea.MissedVote && target != PlayerVoteArea.DeadVote;
}
