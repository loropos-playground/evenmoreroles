using System;
using System.Linq;
using EvenMoreRoles.Settings;

namespace EvenMoreRoles.Roles;

/// <summary>Un rôle sans pouvoir, donné à tous les joueurs du camp qui n'ont pas de rôle spécial.</summary>
internal sealed record BaseRole(string Id, string Name, Team Team, string Description)
{
    public static readonly BaseRole Crewmate = new("crewmate", "Coéquipier", Team.Crewmate,
        "Il n'a pas de pouvoir. Il termine ses tâches, observe les autres et cherche les Imposteurs avec son équipe.");

    public static readonly BaseRole Impostor = new("impostor", "Imposteur", Team.Impostor,
        "Il n'a pas de pouvoir en plus. Il tue, sabote et utilise les vents, sans se faire éjecter.");

    public static readonly BaseRole[] All = { Crewmate, Impostor };

    /// <summary>Nombre d'Imposteurs avec les joueurs présents.</summary>
    public static int ExpectedImpostors()
    {
        var players = CustomRoles.CountPlayers();
        // En mode test, le mod choisit un Imposteur.
        return Features.TestMode.WillRun && players > 1 ? 1 : GameOptionsManager.Instance.CurrentGameOptions.GetAdjustedNumImpostors(players);
    }

    /// <summary>Nombre de joueurs qui auront ce rôle avec les joueurs présents et les rôles choisis.</summary>
    public int ExpectedCount()
    {
        var players = CustomRoles.CountPlayers();
        var impostors = ExpectedImpostors();
        var isImpostor = Team == Team.Impostor;

        // Les Neutres prennent la place de Coéquipiers.
        var special = CustomRoles.All.Count(role => role.Team == Team && role.IsActive && !DoubleAgent.IsUseless(role, impostors))
            + (isImpostor ? 0 : Math.Min(RankedMode.NeutralCount, CustomRoles.All.Count(role => role.Team == Team.Neutral && role.IsActive)))
            + VanillaRoles.KeptRoles().Where(role => role.TeamType == RoleTeamTypes.Impostor == isImpostor).Sum(VanillaRoles.CountOf);
        return Math.Max(0, (isImpostor ? impostors : players - impostors) - special);
    }
}
