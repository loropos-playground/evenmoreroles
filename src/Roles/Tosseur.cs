using System;
using EvenMoreRoles.Chat;
using EvenMoreRoles.Settings;

namespace EvenMoreRoles.Roles;

/// <summary>
/// Tosseur : en réunion, ses deux premiers votes sont annulés et comparent les camps de deux joueurs, dont lui-même s'il veut.
/// Il revote ensuite. Voter deux fois de suite pour le même joueur compte comme un vrai vote, sans utiliser de comparaison.
/// Ses comparaisons se débloquent avec ses tâches.
/// </summary>
internal sealed class Tosseur : CustomRole
{
    private readonly Setting _perGame = Setting.OrInfinite("tosseur.comparisons", "Comparaisons par partie (∞ = une par réunion)", 2f, 10f, 1f, "");
    private readonly Setting _tasks = Setting.Count("tosseur.tasks", "Tâches par comparaison (0 = tout de suite)", 4f, 0f, 10f);

    private int _used;
    private bool _usedThisMeeting;
    private byte? _first;

    public Tosseur()
    {
        Options.Add(_perGame);
        Options.Add(_tasks);
    }

    public override string Id => "tosseur";
    public override string Name => "Tosseur";
    public override string Blurb => "Vote en réunion pour comparer les camps de deux joueurs";

    public override string Description => "Pendant une réunion, il vote pour deux joueurs l'un après l'autre et apprend en privé s'ils sont du même camp. " +
        "Ces deux votes sont annulés, puis il revote. Il peut voter pour lui-même pour comparer son propre camp avec celui d'un autre joueur. Ses comparaisons se débloquent avec ses tâches.";

    public override Team Team => Team.Crewmate;

    public override void OnGameStart()
    {
        _used = 0;
        ForgetMeeting();
    }

    // Une comparaison n'est pas toujours prête : sans ce message, il ne saurait pas si son premier vote compte.
    public override void OnMeetingStart(PlayerControl player)
    {
        ForgetMeeting();
        if (!HasSomeLeft) return;
        var missing = MissingTasks(player);
        Later.Run(RoleBriefing.Duration, () => ModMessage.SendPrivate(player, Highlight.Paint(Name, Team), missing == 0
            ? $"{Highlight.Bold("Comparaison prête")} : vote pour deux joueurs l'un après l'autre pour l'utiliser, puis revote."
            : $"Tâches à finir avant ta prochaine comparaison : {Highlight.Bold($"{missing}")}. {Highlight.Bold("Ton vote compte tout de suite")}."));
    }

    private bool HasSomeLeft => !_perGame.Enabled || _used < (int)_perGame.Value;

    // Une partie avec moins de tâches que demandé ne doit pas lui retirer son pouvoir : il suffit alors de les finir toutes.
    private int MissingTasks(PlayerControl player)
    {
        var (done, total) = TaskCount.All(player.Data);
        return Math.Max(0, Math.Min((_used + 1) * (int)_tasks.Value, total) - done);
    }

    public override bool UsesVote(PlayerControl voter, PlayerControl target)
    {
        if (_usedThisMeeting || !HasSomeLeft || MissingTasks(voter) > 0) return false;

        var title = Highlight.Paint(Name, Team);
        var name = Highlight.Bold(ModMessage.PlainName(target));
        var first = _first is { } id ? VotePower.FindAlive(id) : null;
        if (first == null)
        {
            _first = target.PlayerId;
            MeetingNotes.Send(voter, target.PlayerId, Highlight.Bold("à comparer"));
            ModMessage.SendPrivate(voter, title, $"Tu compares {name}. {Highlight.Bold("Vote pour un deuxième joueur")}. " +
                $"Si tu revotes pour {name}, ce sera un vrai vote.");
            return true;
        }

        if (first.PlayerId == target.PlayerId) return false;
        _used++;
        _usedThisMeeting = true;

        var result = Highlight.Bold(AreSameCamp(first, target) ? "même camp" : "camps différents");
        MeetingNotes.Send(voter, first.PlayerId, result);
        MeetingNotes.Send(voter, target.PlayerId, result);
        var left = _perGame.Enabled ? $" Comparaisons restantes : {Highlight.Bold($"{(int)_perGame.Value - _used}")}." : "";
        ModMessage.SendPrivate(voter, title, $"{Highlight.Bold(ModMessage.PlainName(first))} et {name} : {result}. " +
            $"{Highlight.Bold("Tes votes sont annulés : revote")} pour voter vraiment.{left}");
        return true;
    }

    // Chaque Neutre joue pour lui : deux Neutres ne sont pas du même camp.
    private static bool AreSameCamp(PlayerControl a, PlayerControl b)
    {
        var team = CustomRoles.TeamOf(a.Data);
        return team != Team.Neutral && team == CustomRoles.TeamOf(b.Data);
    }

    private void ForgetMeeting()
    {
        _usedThisMeeting = false;
        _first = null;
    }
}
