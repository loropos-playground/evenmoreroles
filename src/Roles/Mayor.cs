using System;
using EvenMoreRoles.Chat;
using EvenMoreRoles.Settings;

namespace EvenMoreRoles.Roles;

/// <summary>Maire : dès qu'il a fini assez de tâches, son vote compte plusieurs fois.</summary>
internal sealed class Mayor : CustomRole
{
    private const float UnlockNoticeTime = 10f; // Ensuite, seul le message de chaque réunion le lui rappelle.

    private readonly Setting _tasks = Setting.Count("mayor.taches-finir-debloquer-vote-double", "Tâches à finir pour débloquer le vote double", 4f, 0f, 10f);
    private readonly Setting _votes = Setting.Count("mayor.voix-vote", "Voix par vote", 2f, 2f, 5f);

    private bool _isUnlocked;

    public Mayor()
    {
        Options.Add(_tasks);
        Options.Add(_votes);
    }

    public override string Id => "mayor";
    public override string Name => "Maire";
    public override string Blurb => "Finis tes tâches pour que ton vote compte plus";
    public override string Description => $"Une fois assez de tâches terminées, son vote compte {(int)_votes.Value} voix. S'il passe, son vote compte pour un vote simple.";
    public override Team Team => Team.Crewmate;

    public override int VoteWeight(PlayerControl voter, byte target) => target != PlayerVoteArea.SkippedVote && MissingTasks(voter) == 0 ? (int)_votes.Value : 1;

    public override void OnGameStart() => _isUnlocked = false;

    public override void OnUpdate(PlayerControl player)
    {
        var missing = MissingTasks(player);
        if (missing == 0 && !_isUnlocked) StatusLine.Notify(player, _votes.Value == 2f ? "Vote compte double" : $"Vote compte {(int)_votes.Value} fois", Id, seconds: UnlockNoticeTime);
        _isUnlocked = missing == 0;
        StatusLine.Set(player, missing == 0 ? "" : $"Vote renforcé dans {Tasks(missing)}", aboveName: false);
    }

    public override void OnMeetingStart(PlayerControl player)
    {
        var missing = MissingTasks(player);
        var text = missing == 0
            ? $"{Highlight.Bold($"Ton vote compte {(int)_votes.Value} fois")} pendant cette réunion, sauf si tu passes."
            : $"Ton vote compte une seule fois. Il te reste {Highlight.Bold(Tasks(missing))} à finir pour le renforcer.";
        Later.Run(RoleBriefing.Duration, () =>
        {
            if (player != null && player.Data != null && !player.Data.Disconnected) ModMessage.SendPrivate(player, Highlight.Paint(Name, Team), text);
        });
    }

    // Une partie avec moins de tâches que le réglage ne doit pas lui retirer son pouvoir.
    private int MissingTasks(PlayerControl player)
    {
        var (done, total) = TaskCount.All(player.Data);
        return Math.Max(0, Math.Min((int)_tasks.Value, total) - done);
    }

    private static string Tasks(int count) => count > 1 ? $"{count} tâches" : "1 tâche";
}
