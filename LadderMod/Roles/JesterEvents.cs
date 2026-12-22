using LadderMod.GameOver;
using LadderMod.Options.Roles;
using MiraAPI.Events;
using MiraAPI.Events.Vanilla.Gameplay;
using MiraAPI.Events.Vanilla.Meeting;
using MiraAPI.GameEnd;
using MiraAPI.GameOptions;

namespace LadderMod.Roles;

[RegisterEventContainer]
public static class JesterEvents
{
    [RegisterEvent]
    public static void OnEjection(EjectionEvent @event)
    {
        if (!AmongUsClient.Instance.AmHost)
        {
            return;
        }

        var exiled = @event.ExileController?.initData?.networkedPlayer;
        if (exiled?.Role is JesterRole)
        {
            CustomGameOver.Trigger<JesterGameOver>([exiled]);
        }
    }

    [RegisterEvent]
    public static void OnIntroEnd(IntroEndEvent _)
    {
        var player = PlayerControl.LocalPlayer;
        if (player.Data.Role is JesterRole && !OptionGroupSingleton<JesterOptions>.Instance.CanCallMeeting)
        {
            player.RemainingEmergencies = 0;
        }
    }
}
