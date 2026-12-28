using EvenMoreRoles.Chat;
using EvenMoreRoles.Settings;

namespace EvenMoreRoles.Roles;

/// <summary>
/// Tosseur : en réunion, ses deux premiers votes sont annulés et comparent les camps de deux joueurs, dont lui-même s'il veut.
/// Il revote ensuite. Voter deux fois de suite pour le même joueur compte comme un vrai vote, sans utiliser de comparaison.
/// </summary>
internal sealed class Tosseur : CustomRole
{
    private readonly Setting _perGame = Setting.OrInfinite("tosseur.comparisons", "Comparaisons par partie (∞ = une par réunion)", 0f, 10f, 1f, "");

    private int _used;
    private bool _usedThisMeeting;
    private byte? _first;

    public Tosseur() => Options.Add(_perGame);

    public override string Id => "tosseur";
    public override string Name => "Tosseur";
    public override string Blurb => "Vote en réunion pour comparer les camps de deux joueurs";

    public override string Description => "Pendant une réunion, il vote pour deux joueurs l'un après l'autre et apprend en privé s'ils sont du même camp. " +
        "Ces deux votes sont annulés, puis il revote. Il peut voter pour lui-même pour comparer son propre camp avec celui d'un autre joueur.";

    public override Team Team => Team.Crewmate;

    public override void OnGameStart()
    {
        _used = 0;
        ForgetMeeting();
    }

    public override void OnMeetingStart(PlayerControl player) => ForgetMeeting();

    public override bool UsesVote(PlayerControl voter, PlayerControl target)
    {
        if (_usedThisMeeting || (_perGame.Enabled && _used >= (int)_perGame.Value)) return false;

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
