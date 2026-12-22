using LadderMod.GameOver;
using MiraAPI.GameEnd;
using MiraAPI.Roles;
using MiraAPI.Utilities.Assets;
using UnityEngine;

namespace LadderMod.Roles;

/// <summary>
/// Neutral : gagne seul s'il est éjecté à la suite d'un vote.
/// </summary>
public class JesterRole : CrewmateRole, ICustomRole
{
    public string IdPart => "Jester";
    public string IdPrefix => "LadderMod.Role.Neutral";
    public Color RoleColor => new Color32(236, 98, 165, 255);
    public ModdedRoleTeams Team => ModdedRoleTeams.Custom;

    public CustomRoleConfiguration Configuration => new(this)
    {
        Icon = MiraAssets.CrewmateFile,
        MaxRoleCount = 1,
        TasksCountForProgress = false,
        CanUseVent = false,
        CanGetKilled = true,
    };

    public override void SpawnTaskHeader(PlayerControl playerControl)
    {
        // Pas d'en-tête de tâches : le Jester n'a pas d'objectif de tâches.
    }

    public override bool DidWin(GameOverReason gameOverReason)
    {
        return gameOverReason == CustomGameOver.GameOverReason<JesterGameOver>();
    }
}
