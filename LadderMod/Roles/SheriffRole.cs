using LadderMod.Options.Roles;
using MiraAPI.GameOptions;
using MiraAPI.Roles;
using MiraAPI.Utilities.Assets;
using UnityEngine;

namespace LadderMod.Roles;

/// <summary>
/// Crewmate sans tâches qui peut tirer sur un joueur.
/// Si la cible est Crewmate, le Sheriff meurt avec elle.
/// </summary>
public class SheriffRole : CrewmateRole, ICustomRole
{
    public string IdPart => "Sheriff";
    public string IdPrefix => "LadderMod.Role.Crewmate";
    public Color RoleColor => new Color32(248, 205, 70, 255);
    public ModdedRoleTeams Team => ModdedRoleTeams.Crewmate;

    public CustomRoleConfiguration Configuration => new(this)
    {
        Icon = MiraAssets.CrewmateFile,
        MaxRoleCount = 3,
        TasksCountForProgress = false,
    };

    /// <summary>
    /// Vrai si une cible est "innocente" pour le Sheriff : ni Impostor, ni Neutral.
    /// </summary>
    public static bool IsInnocent(PlayerControl target)
    {
        var role = target.Data.Role;
        if (role.IsImpostor)
        {
            return false;
        }

        return role is not ICustomRole { Team: ModdedRoleTeams.Custom };
    }

    public static bool CanShootThisRound()
    {
        return OptionGroupSingleton<SheriffOptions>.Instance.CanShootFirstRound || RoundTracker.MeetingsHeld > 0;
    }
}
