using System;
using System.Linq;

namespace EvenMoreRoles.Roles;

/// <summary>Un rôle sans pouvoir, donné à tous les joueurs du camp qui n'ont pas de rôle spécial.</summary>
internal sealed record BaseRole(string Id, string Name, Team Team, string Description)
{
    public static readonly BaseRole Crewmate = new("crewmate", "Coéquipier", Team.Crewmate,
        "Il n'a pas de pouvoir. Il termine ses tâches, observe les autres et cherche les Imposteurs avec son équipe.");

    public static readonly BaseRole Impostor = new("impostor", "Imposteur", Team.Impostor,
        "Il n'a pas de pouvoir en plus. Il tue, sabote et utilise les vents, sans se faire éjecter.");

    public static readonly BaseRole[] All = { Crewmate, Impostor };

    /// <summary>Nombre de joueurs qui auront ce rôle avec les joueurs présents et les rôles choisis.</summary>
    public int ExpectedCount()
    {
        var players = CustomRoles.CountPlayers();
        var impostors = GameOptionsManager.Instance.CurrentGameOptions.GetAdjustedNumImpostors(players);
        if (Features.TestMode.WillRun && players > 1) impostors = 1; // En mode test, le mod choisit un Imposteur.
        var isImpostor = Team == Team.Impostor;

        // Les Neutres prennent la place de Coéquipiers.
        var special = CustomRoles.All.Count(role => role.IsActive && role.Team == Team.Impostor == isImpostor)
            + VanillaRoles.KeptRoles().Where(role => role.TeamType == RoleTeamTypes.Impostor == isImpostor).Sum(VanillaRoles.CountOf);
        return Math.Max(0, (isImpostor ? impostors : players - impostors) - special);
    }
}
