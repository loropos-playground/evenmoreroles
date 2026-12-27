using System.Collections.Generic;
using AmongUs.GameOptions;
using HarmonyLib;

namespace EvenMoreRoles.Roles;

/// <summary>
/// Rôles du jeu d'origine. Seuls ceux de <see cref="Kept"/> restent jouables : les autres sont masqués dans les menus
/// et retirés du tirage. Les réglages du jeu de l'hôte ne changent pas, il les retrouve sans le mod.
/// </summary>
[HarmonyPatch]
internal static class VanillaRoles
{
    private static readonly HashSet<RoleTypes> Kept = new() { RoleTypes.Judge };

    private static readonly List<(RoleTypes Role, int Count, int Chance)> Hidden = new();

    public static bool IsKept(RoleTypes role) => Kept.Contains(role);

    /// <summary>Les rôles gardés, tels que le jeu les connaît.</summary>
    public static List<RoleBehaviour> KeptRoles()
    {
        var kept = new List<RoleBehaviour>();
        foreach (var role in RoleManager.Instance.AllRoles)
            if (role != null && IsKept(role.Role)) kept.Add(role);
        return kept;
    }

    /// <summary>Met à zéro les rôles masqués, le temps du tirage.</summary>
    public static void HideFromDraw()
    {
        RestoreAfterDraw();
        var options = GameOptionsManager.Instance.CurrentGameOptions.RoleOptions;
        foreach (var role in RoleManager.Instance.AllRoles)
        {
            if (role == null || IsKept(role.Role)) continue;
            var count = options.GetNumPerGame(role.Role);
            var chance = options.GetChancePerGame(role.Role);
            if (count == 0 || chance == 0) continue;
            Hidden.Add((role.Role, count, chance));
            options.SetRoleRate(role.Role, 0, 0);
        }
    }

    public static void RestoreAfterDraw()
    {
        var options = GameOptionsManager.Instance.CurrentGameOptions.RoleOptions;
        foreach (var (role, count, chance) in Hidden) options.SetRoleRate(role, count, chance);
        Hidden.Clear();
    }

    // Les rôles de fantôme, comme l'Ange gardien, sont tirés à la mort du joueur.
    [HarmonyPrefix, HarmonyPatch(typeof(RoleManager), nameof(RoleManager.AssignRoleOnDeath))]
    private static void NoSpecialGhost(ref bool specialRolesAllowed)
    {
        if (GameState.AmHost && GameManager.Instance != null && GameManager.Instance.IsNormal()) specialRolesAllowed = false;
    }
}
