using System.Collections.Generic;
using System.Linq;
using EvenMoreRoles.Chat;
using EvenMoreRoles.Settings;

namespace EvenMoreRoles.Roles;

/// <summary>Les deux Devins : en réunion, ils tentent de deviner le rôle d'un joueur. Celui qui se trompe meurt à sa place.</summary>
internal abstract class Guesser : MeetingCommandRole
{
    private readonly Setting _perMeeting;
    private readonly Setting _perGame;

    private int _used;
    private int _usedThisMeeting;

    protected Guesser()
    {
        _perMeeting = Setting.OrInfinite($"{Id}.tentatives-reunion", "Tentatives par réunion", 1f, 15f, 1f, "");
        _perGame = Setting.OrInfinite($"{Id}.tentatives-partie", "Tentatives par partie", 3f, 15f, 1f, "");
        Options.Add(_perMeeting);
        Options.Add(_perGame);
    }

    public override string Description => $"Pendant une réunion, il peut tenter de deviner {Guessed}. " +
        "S'il a raison, ce joueur meurt aussitôt. S'il se trompe, c'est lui qui meurt et il ne peut plus participer à la réunion.";

    /// <summary>Les rôles qu'il peut deviner, pour sa fiche.</summary>
    protected abstract string Guessed { get; }

    public override string Blurb => "Devine un rôle en réunion : une erreur te tue";
    public override string Command => "guess";
    public override string ButtonImage => Team == Team.Impostor ? "evil-guess" : "guess";
    public override IEnumerable<(string Name, Team Team)> Choices() => Guessable();
    protected override bool CanUseNow => HasUsesLeft && (!_perMeeting.Enabled || _usedThisMeeting < (int)_perMeeting.Value);
    protected override bool HasUsesLeft => !_perGame.Enabled || _used < (int)_perGame.Value;
    protected override string Example => $"Exemple : {Highlight.Bold("/cmd guess 4 " + (Team == Team.Impostor ? "voyante" : "vampire"))}.";

    /// <summary>Précision ajoutée sous la liste des rôles possibles.</summary>
    protected virtual string Note => "";

    /// <summary>Les rôles qu'il peut deviner. Un autre rôle est refusé, sans perdre de tentative.</summary>
    protected abstract IEnumerable<(string Name, Team Team)> Guessable();

    /// <summary>Coéquipiers activés, Juge compris.</summary>
    protected static IEnumerable<(string Name, Team Team)> ActiveCrewmates()
    {
        var roles = CustomRoles.All.Where(role => role.Team == Team.Crewmate && role.IsActive).Select(role => (role.Name, role.Team));
        return VanillaRoles.KeptRoles().Any(role => VanillaRoles.CountOf(role) > 0) ? roles.Append((JudgePower.Name, Team.Crewmate)) : roles;
    }

    protected static IEnumerable<(string Name, Team Team)> ActiveNeutrals() =>
        CustomRoles.All.Where(role => role.Team == Team.Neutral && role.IsActive).Select(role => (role.Name, role.Team));

    public override void OnGameStart()
    {
        base.OnGameStart();
        _used = _usedThisMeeting = 0;
    }

    public override void OnMeetingStart(PlayerControl player)
    {
        _usedThisMeeting = 0;
        base.OnMeetingStart(player);
        if (!HasUsesLeft) return;
        var left = _perGame.Enabled ? $" Tentatives restantes : {Highlight.Bold($"{(int)_perGame.Value - _used}")}." : "";
        Later.Run(RoleBriefing.Duration, () =>
        {
            if (!KillPower.IsAlive(player)) return;
            ModMessage.SendPrivate(player, Highlight.Paint(Name, Team), $"Écris /cmd guess, le numéro du joueur, puis son rôle. {Example}{left}\n" +
                $"Rôles possibles : {string.Join(", ", Guessable().Select(role => Highlight.Paint(role.Name, role.Team)))}.{Note}");
        });
    }

    protected override string? Use(PlayerControl player, PlayerControl target, string text)
    {
        if (_perMeeting.Enabled && _usedThisMeeting >= (int)_perMeeting.Value) return "Tu n'as plus de tentative pour cette réunion.";
        if (Couple.AreLovers(player.PlayerId, target.PlayerId)) return "Tu ne peux pas deviner le rôle de ton amoureux : tu mourrais avec lui. Ta tentative n'est pas utilisée.";
        if (text == "") return $"Il manque le nom du rôle. {Example}";
        var found = RoleGuide.Find(text, Guessable().Select(role => role.Name));
        if (found.Count == 0) return "Ce rôle n'est pas dans la liste des rôles possibles. Ta tentative n'est pas utilisée.";
        if (found.Count > 1) return $"Précise le nom du rôle : {string.Join(", ", found)}. Ta tentative n'est pas utilisée.";

        _used++;
        _usedThisMeeting++;
        var isRight = RoleGuide.ExactName(target.Data) == found[0];
        Plugin.Logger.LogInfo($"Pouvoir : {Id} {player.PlayerId} devine {target.PlayerId}, {(isRight ? "juste" : "faux")}");
        Stats.GameTracker.OnGuess(player.PlayerId, isRight);

        var victim = isRight ? target : player;
        ModMessage.SendPrivate(player, Highlight.Paint(Name, Team), isRight
            ? $"Bien deviné : {Highlight.Bold(ModMessage.PlainName(target))} était {Highlight.PaintNames(found[0])}."
            : $"Raté : {Highlight.Bold(ModMessage.PlainName(target))} n'est pas {Highlight.PaintNames(found[0])}. Tu meurs.");
        var name = Highlight.Bold(ModMessage.PlainName(victim));
        KillPower.KillInMeeting(player.PlayerId, victim);
        // La table voit un joueur mourir : elle doit savoir que ce n'est pas un bug, sans apprendre qui a deviné quoi.
        Later.Run(0.5f, () => ModMessage.SendPublic("Réunion", $"{name} est mort pendant la réunion."));
        return null;
    }
}

internal sealed class NiceGuesser : Guesser
{
    private readonly Setting _crewmates;

    public NiceGuesser()
    {
        _crewmates = Setting.Toggle($"{Id}.peut-deviner-role-coequipier", "Peut deviner un rôle Coéquipier");
        Options.Add(_crewmates);
    }

    public override string Id => "nice-guesser";
    public override string Name => "Gentil Devin";
    protected override string Guessed => _crewmates.Enabled ? "le rôle d'un joueur" : "le rôle Imposteur ou Neutre d'un joueur";
    public override Team Team => Team.Crewmate;

    // Le Solitaire est toujours possible, présent ou non : le refuser ou l'accepter selon la partie le trahirait.
    protected override string Note => !CustomRoles.All.OfType<Loner>().Any() ? "" : $"\n{Highlight.PaintNames("Solitaire")} est toujours possible, même s'il n'est pas dans la partie.";

    // Les autres rôles Imposteur sont ceux de la composition annoncée, avec les deux qui cachent un Solitaire.
    protected override IEnumerable<(string Name, Team Team)> Guessable() =>
        CustomRoles.All.Where(role => role is Loner || role.Team == Team.Impostor && RoleGuide.IsAnnounced(role)).Select(role => (role.Name, role.Team))
            .Append((BaseRole.Impostor.Name, Team.Impostor))
            .Concat(ActiveNeutrals())
            .Concat(_crewmates.Enabled ? ActiveCrewmates() : Enumerable.Empty<(string, Team)>());
}

internal sealed class EvilGuesser : Guesser
{
    public override string Id => "evil-guesser";
    public override string Name => "Méchant Devin";
    protected override string Guessed => "le rôle d'un joueur Coéquipier ou Neutre";
    public override string Description => base.Description + " Un Coéquipier sans pouvoir ne peut pas être deviné. De plus, il ne voit pas le rôle de ses alliés.";
    public override Team Team => Team.Impostor;

    /// <summary>Vrai s'il y a assez d'Imposteurs pour que tous les rôles Imposteur choisis soient tirés, dont le sien.</summary>
    public static bool IsSureToPlay(int impostors)
    {
        var active = CustomRoles.All.Where(role => role.Team == Team.Impostor && role.IsActive).ToList();
        return active.Count <= impostors && active.Any(role => role is EvilGuesser);
    }

    // L'Agent double n'est jamais dans la même partie que lui.
    protected override IEnumerable<(string Name, Team Team)> Guessable() =>
        ActiveCrewmates().Where(role => CustomRoles.All.OfType<DoubleAgent>().All(agent => agent.Name != role.Name)).Concat(ActiveNeutrals());
}
