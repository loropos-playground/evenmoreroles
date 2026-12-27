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

    private static readonly List<(RoleTypes Role, int Count, int Chance)> Changed = new();

    private static int? _impostors;

    public static bool IsKept(RoleTypes role) => Kept.Contains(role);

    /// <summary>Les rôles gardés, tels que le jeu les connaît.</summary>
    public static List<RoleBehaviour> KeptRoles()
    {
        var kept = new List<RoleBehaviour>();
        foreach (var role in RoleManager.Instance.AllRoles)
            if (role != null && IsKept(role.Role)) kept.Add(role);
        return kept;
    }

    public static int CountOf(RoleBehaviour role) => GameOptionsManager.Instance.CurrentGameOptions.RoleOptions.GetNumPerGame(role.Role);

    /// <summary>Le temps du tirage, retire les rôles masqués et met à 100 % les rôles gardés que l'hôte a choisis.</summary>
    public static void PrepareDraw()
    {
        RestoreAfterDraw();
        var options = GameOptionsManager.Instance.CurrentGameOptions.RoleOptions;
        foreach (var role in RoleManager.Instance.AllRoles)
        {
            if (role == null) continue;
            var count = options.GetNumPerGame(role.Role);
            var chance = options.GetChancePerGame(role.Role);
            if (count == 0) continue;
            Changed.Add((role.Role, count, chance));
            if (IsKept(role.Role)) options.SetRoleRate(role.Role, count, 100);
            else options.SetRoleRate(role.Role, 0, 0);
        }
    }

    /// <summary>Le temps du tirage, un seul Imposteur au lieu du nombre choisi par l'hôte.</summary>
    public static void DrawOneImpostor()
    {
        var options = GameOptionsManager.Instance.CurrentGameOptions;
        _impostors = options.GetInt(Int32OptionNames.NumImpostors);
        options.SetInt(Int32OptionNames.NumImpostors, 1);
    }

    public static void RestoreAfterDraw()
    {
        if (_impostors is { } impostors) GameOptionsManager.Instance.CurrentGameOptions.SetInt(Int32OptionNames.NumImpostors, impostors);
        _impostors = null;
        var options = GameOptionsManager.Instance.CurrentGameOptions.RoleOptions;
        foreach (var (role, count, chance) in Changed) options.SetRoleRate(role, count, chance);
        Changed.Clear();
    }

    // Les rôles de fantôme, comme l'Ange gardien, sont tirés à la mort du joueur.
    [HarmonyPrefix, HarmonyPatch(typeof(RoleManager), nameof(RoleManager.AssignRoleOnDeath))]
    private static void NoSpecialGhost(ref bool specialRolesAllowed)
    {
        if (GameState.AmHost && GameManager.Instance != null && GameManager.Instance.IsNormal()) specialRolesAllowed = false;
    }
}
