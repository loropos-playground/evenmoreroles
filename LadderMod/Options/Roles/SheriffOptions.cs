using LadderMod.Roles;
using MiraAPI.GameOptions;
using MiraAPI.GameOptions.Attributes;
using MiraAPI.Utilities;

namespace LadderMod.Options.Roles;

public class SheriffOptions : AbstractOptionGroup<SheriffRole>
{
    public override string GroupName => "LadderMod.Role.Crewmate.Sheriff";

    [ModdedNumberOption("LadderMod.Options.Sheriff.Cooldown", 10, 60, 2.5f, MiraNumberSuffixes.Seconds)]
    public float ShootCooldown { get; set; } = 25f;

    [ModdedNumberOption("LadderMod.Options.Sheriff.MaxShots", 1, 5)]
    public float MaxShots { get; set; } = 2;

    [ModdedToggleOption("LadderMod.Options.Sheriff.CanShootFirstRound")]
    public bool CanShootFirstRound { get; set; } = false;

    [ModdedToggleOption("LadderMod.Options.Sheriff.CanShootNeutrals")]
    public bool CanShootNeutrals { get; set; } = true;
}
