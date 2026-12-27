using System.Collections.Generic;
using System.Linq;
using EvenMoreRoles.Settings;
using HarmonyLib;
using InnerNet;
using UnityEngine;

namespace EvenMoreRoles.Features;

/// <summary>
/// En réunion, les morts qui ont le mod voient chaque vote dès qu'il est posé, avec la couleur du votant.
/// Seul l'hôte connaît les votes : il les envoie uniquement aux joueurs morts.
/// </summary>
[HarmonyPatch]
internal static class LiveVotes
{
    private sealed class Vote
    {
        public byte Voter;
        public byte Target;
        public SpriteRenderer? Icon;
    }

    private static readonly List<Vote> Votes = new();

    [HarmonyPostfix, HarmonyPatch(typeof(MeetingHud), nameof(MeetingHud.Start))]
    private static void Clear() => Votes.Clear();

    [HarmonyPostfix, HarmonyPatch(typeof(MeetingHud), nameof(MeetingHud.CastVote), typeof(PlayerId), typeof(PlayerId))]
    private static void OnVote(PlayerId srcPlayerId, PlayerId suspectPlayerId, bool __runOriginal)
    {
        // Un vote annulé par un pouvoir n'a pas lieu : même les morts ne le voient pas.
        if (!__runOriginal || !GameState.AmHost || !GameSettings.LiveVotes.Enabled) return;
        var voter = srcPlayerId.Value;
        var target = suspectPlayerId.Value;
        Add(voter, target);

        foreach (var player in PlayerControl.AllPlayerControls)
        {
            if (player == null || player.AmOwner || player.Data == null || !player.Data.IsDead || player.Data.Disconnected) continue;
            ModRpc.SendFromHost(ModRpc.Kind.Vote, writer =>
            {
                writer.Write(voter);
                writer.Write(target);
            }, player.OwnerId);
        }
    }

    public static void Add(byte voter, byte target)
    {
        // Un joueur revote si sa cible est morte pendant la réunion.
        if (Votes.Find(vote => vote.Voter == voter) is { } old)
        {
            if (old.Target == target) return;
            Remove(old);
            Votes.Remove(old);
        }

        Votes.Add(new Vote { Voter = voter, Target = target });
    }

    [HarmonyPostfix, HarmonyPatch(typeof(MeetingHud), nameof(MeetingHud.Update))]
    private static void Draw(MeetingHud __instance)
    {
        if (Votes.Count == 0) return;

        // Le jeu affiche lui-même les votes à la fin : on retire les nôtres pour ne pas les voir en double.
        if (__instance.CurrentState is MeetingHud.MeetingStates.Results or MeetingHud.MeetingStates.Proceeding)
        {
            foreach (var vote in Votes) Remove(vote);
            Votes.Clear();
            return;
        }

        if (!GameSettings.LiveVotes.Enabled || !GameState.LocalPlayerIsDead) return;
        if (__instance.SkippedVoting != null) __instance.SkippedVoting.SetActive(true);
        foreach (var vote in Votes)
            if (vote.Icon == null) vote.Icon = CreateIcon(__instance, vote);
    }

    private static SpriteRenderer? CreateIcon(MeetingHud meeting, Vote vote)
    {
        var voter = GameData.Instance.GetPlayerById(vote.Voter);
        if (voter == null) return null;

        // Un vote qui ne vise personne est un « passer ».
        PlayerVoteArea? area = null;
        foreach (var candidate in meeting.playerStates)
            if (candidate != null && candidate.PlayerId.Value == vote.Target) area = candidate;

        var parent = area != null ? area.transform : meeting.SkippedVoting.transform;
        var spreader = parent.GetComponent<VoteSpreader>();
        if (spreader == null) return null;

        var icon = Object.Instantiate(meeting.PlayerVotePrefab, parent);
        PlayerMaterial.SetColors(voter.DefaultOutfit.ColorId, icon);
        icon.transform.localPosition = Vector3.zero;
        if (area != null) icon.material.SetInt(PlayerMaterial.MaskLayer, area.MaskLayer);
        spreader.AddVote(icon);
        return icon;
    }

    private static void Remove(Vote vote)
    {
        if (vote.Icon == null) return;
        vote.Icon.transform.parent.GetComponent<VoteSpreader>()?.Votes.Remove(vote.Icon);
        Object.Destroy(vote.Icon.gameObject);
        vote.Icon = null;
    }
}
