using MiraAPI.Events;
using MiraAPI.Events.Vanilla.Gameplay;
using MiraAPI.Events.Vanilla.Meeting;

namespace LadderMod;

/// <summary>
/// Compte les meetings de la partie en cours (utile pour les rôles "après le premier round").
/// </summary>
[RegisterEventContainer]
public static class RoundTracker
{
    public static int MeetingsHeld { get; private set; }

    [RegisterEvent]
    public static void OnIntroEnd(IntroEndEvent _)
    {
        MeetingsHeld = 0;
    }

    [RegisterEvent]
    public static void OnMeetingEnd(EndMeetingEvent _)
    {
        MeetingsHeld++;
    }
}
