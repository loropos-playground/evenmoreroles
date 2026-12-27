using System.Collections.Generic;
using System.Linq;
using EvenMoreRoles.Roles;
using UnityEngine;

namespace EvenMoreRoles.Settings;

/// <summary>Une catégorie du menu des rôles, dans l'ordre des onglets.</summary>
internal sealed record RoleCategory(string Title, Team? Team, Color Color)
{
    public static readonly RoleCategory[] All =
    {
        new("Coéquipiers", EvenMoreRoles.Roles.Team.Crewmate, new Color32(20, 137, 181, 255)),
        new("Imposteurs", EvenMoreRoles.Roles.Team.Impostor, new Color32(178, 38, 38, 255)),
        new("Neutres", EvenMoreRoles.Roles.Team.Neutral, new Color32(122, 98, 190, 255)),
        new("Add-ons", null, new Color32(176, 128, 32, 255)) // Les add-ons n'ont pas de camp.
    };

    /// <summary>Rôles du mod.</summary>
    public IEnumerable<CustomRole> Roles => CustomRoles.All.Where(role => role.Team == Team);

    /// <summary>Rôle sans pouvoir du camp, donné aux joueurs restants. Les Neutres et les Add-ons n'en ont pas.</summary>
    public BaseRole? Base => BaseRole.All.FirstOrDefault(role => role.Team == Team);

    /// <summary>Rôles pas encore codés, sauf le Juge, déjà présent grâce au jeu.</summary>
    public IEnumerable<PlannedRole> Planned => PlannedRole.All.Where(role => role.Team == Team && role != PlannedRole.Judge);

    /// <summary>Rôles du jeu gardés par le mod.</summary>
    public IEnumerable<RoleBehaviour> Kept => VanillaRoles.KeptRoles().Where(role =>
        Team == (role.TeamType == RoleTeamTypes.Impostor ? EvenMoreRoles.Roles.Team.Impostor : EvenMoreRoles.Roles.Team.Crewmate));
}
