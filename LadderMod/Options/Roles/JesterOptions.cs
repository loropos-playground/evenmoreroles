using LadderMod.Roles;
using MiraAPI.GameOptions;
using MiraAPI.GameOptions.Attributes;

namespace LadderMod.Options.Roles;

public class JesterOptions : AbstractOptionGroup<JesterRole>
{
    public override string GroupName => "LadderMod.Role.Neutral.Jester";

    [ModdedToggleOption("LadderMod.Options.Jester.CanCallMeeting")]
    public bool CanCallMeeting { get; set; } = true;
}
