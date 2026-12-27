using System.Collections.Generic;
using System.Linq;
using EvenMoreRoles.Chat;
using EvenMoreRoles.Features;
using EvenMoreRoles.Settings;
using UnityEngine;

namespace EvenMoreRoles.Roles;

/// <summary>
/// Voyante : en réunion, son vote est annulé et lui montre deux rôles, le vrai et un autre. Elle revote ensuite.
/// Ses visions se débloquent avec ses tâches. Bavarde, elle n'apprend que le camp, et toute la table reçoit trois rôles.
/// </summary>
internal sealed class Voyante : CustomRole
{
    private readonly Setting _perGame = Setting.Count("voyante.visions-partie-reunion", "Visions par partie (une par réunion)", 2f, 1f, 5f);
    private readonly Setting _tasks = Setting.Count("voyante.tasks", "Tâches par vision (0 = tout de suite)", 4f, 0f, 10f);
    private readonly Setting _talkative = Setting.Number("voyante.chance-etre-bavarde-tiree-chaque", "Chance d'être bavarde (tirée à chaque partie)", 0f, 0f, 100f, 5f, " %");

    private int _used;
    private bool _usedThisMeeting;
    private bool _isTalkative;

    public Voyante()
    {
        Options.Add(_perGame);
        Options.Add(_tasks);
        Options.Add(_talkative);
    }

    public override string Id => "voyante";
    public override string Name => "Voyante";
    public override string Blurb => "Vote en réunion pour voir deux rôles, dont le vrai";

    public override string Description => "En réunion, elle vote pour un joueur et reçoit en privé deux rôles : le vrai, et un autre au hasard. " +
        "Son vote est annulé, puis elle revote. Ses visions se débloquent avec ses tâches.";

    public override Team Team => Team.Crewmate;

    public override void OnGameStart()
    {
        _used = 0;
        _usedThisMeeting = false;
        _isTalkative = Random.value * 100f < _talkative.Value;
    }

    // Une vision n'est pas toujours prête : sans ce message, elle ne saurait pas si son premier vote compte.
    public override void OnMeetingStart(PlayerControl player)
    {
        _usedThisMeeting = false;
        if (_used >= (int)_perGame.Value) return;
        var problem = WhyNoVision(player);
        Later.Run(RoleBriefing.Duration, () => ModMessage.SendPrivate(player, Highlight.Paint(Name, Team), problem == null
            ? $"{Highlight.Bold("Vision prête")} : vote pour un joueur pour l'utiliser, puis revote."
            : $"{problem} {Highlight.Bold("Ton vote compte tout de suite")}."));
    }

    public override bool UsesVote(PlayerControl voter, PlayerControl target)
    {
        if (target.PlayerId == voter.PlayerId || _usedThisMeeting || _used >= (int)_perGame.Value || WhyNoVision(voter) != null) return false;
        _usedThisMeeting = true;
        _used++;

        var name = Highlight.Bold(ModMessage.PlainName(target));
        var after = $"{Highlight.Bold("Ton vote est annulé : revote")} pour qu'il compte. Visions restantes : {Highlight.Bold($"{(int)_perGame.Value - _used}")}.";
        var title = Highlight.Paint(Name, Team);
        if (_isTalkative)
        {
            var camp = Highlight.CampOf(target.Data);
            Reveals.SendNote(voter, target.PlayerId, camp);
            ModMessage.SendPrivate(voter, title, $"{name} est du camp {camp}. {after}");
            ModMessage.SendPublic(title, $"{name} a l'un de ces rôles : {string.Join(", ", PossibleRoles(voter, target, 3))}.");
            return true;
        }

        var roles = string.Join(" ou ", PossibleRoles(voter, target, 2));
        Reveals.SendNote(voter, target.PlayerId, roles);
        ModMessage.SendPrivate(voter, title, $"{name} est {roles}. {after}");
        return true;
    }

    private string? WhyNoVision(PlayerControl player)
    {
        if (AreCommsSabotaged()) return "Pas de vision : les Communications sont sabotées.";
        var missing = (_used + 1) * (int)_tasks.Value - TaskCount.Of(player.Data).Done;
        return missing <= 0 ? null : $"Tâches à finir avant ta prochaine vision : {Highlight.Bold($"{missing}")}.";
    }

    /// <summary>Le vrai rôle et d'autres rôles de la partie, dans le désordre. La Voyante connaît le sien : il n'y est jamais.</summary>
    private static List<string> PossibleRoles(PlayerControl voter, PlayerControl target, int count)
    {
        var real = (Name: CustomRoles.RoleName(target.Data), Team: CustomRoles.TeamOf(target.Data));
        var others = DeadRoleInfo.RolesInGame(voter.PlayerId).Where(role => role != real).OrderBy(_ => Random.value).ToList();
        var chosen = new List<(string Name, Team Team)> { real };

        // Un Imposteur ou un Neutre est toujours accompagné d'un rôle Coéquipier, sinon il serait démasqué à coup sûr.
        if (real.Team != Team.Crewmate)
            chosen.Add(others.Any(role => role.Team == Team.Crewmate)
                ? others.First(role => role.Team == Team.Crewmate)
                : (BaseRole.Crewmate.Name, Team.Crewmate));
        chosen.AddRange(others.Where(role => !chosen.Contains(role)).Take(count - chosen.Count));
        return chosen.OrderBy(_ => Random.value).Select(role => Highlight.Paint(role.Name, role.Team)).ToList();
    }

    private static bool AreCommsSabotaged()
    {
        var ship = ShipStatus.Instance;
        if (ship == null || !ship.Systems.TryGetValue(SystemTypes.Comms, out var comms) || comms == null) return false;
        var usual = comms.TryCast<HudOverrideSystemType>();
        if (usual != null) return usual.IsActive;
        var twoPanels = comms.TryCast<HqHudSystemType>(); // Mira HQ et The Fungle.
        return twoPanels != null && twoPanels.IsActive;
    }
}
