using System.Collections.Generic;

namespace EHR.Modules.EvenMoreRoles;

/// <summary>
/// Rôles disponibles dans Even More Roles (le doc des rôles de Robin).
/// Tous les autres rôles d'EHR restent dans le code mais sont masqués des réglages
/// et ne peuvent jamais être tirés, même si un ancien preset les avait activés.
/// </summary>
public static class RoleWhitelist
{
    private static readonly HashSet<CustomRoles> Allowed =
    [
        // Impostors
        CustomRoles.ImpostorEHR,
        CustomRoles.Consigliere,
        CustomRoles.Gambler,
        CustomRoles.Generator,
        CustomRoles.Loner,
        CustomRoles.BountyHunter,
        CustomRoles.EvilGuesser,
        CustomRoles.Inhibitor,
        CustomRoles.Mafioso,
        CustomRoles.Mercenary,
        CustomRoles.Witch,
        CustomRoles.Camouflager,
        CustomRoles.Cleaner,
        CustomRoles.Freezer,
        CustomRoles.Penguin,
        CustomRoles.Vampire,
        // DeathTask et Doller : à créer, ils n'existent pas dans EHR.

        // Crewmates
        CustomRoles.CrewmateEHR,
        CustomRoles.TrackerEHR,
        CustomRoles.JudgeEHR,
        CustomRoles.Journalist,
        CustomRoles.Doctor,
        CustomRoles.Hacker,
        CustomRoles.Snitch,
        CustomRoles.DoubleAgent,
        CustomRoles.Altruist,
        CustomRoles.Deputy,
        CustomRoles.NiceGuesser,
        CustomRoles.Sheriff,
        CustomRoles.Guardian,
        CustomRoles.Mayor,

        // Neutrals
        CustomRoles.Postman,
        CustomRoles.Thief,
        CustomRoles.Jester,
        CustomRoles.Arsonist,

        // Add-ons
        CustomRoles.Tiebreaker,
        CustomRoles.Bait
    ];

    public static bool IsAllowed(CustomRoles role) => Allowed.Contains(role);
}
