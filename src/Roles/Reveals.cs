using System.Collections.Generic;
using HarmonyLib;

namespace EvenMoreRoles.Roles;

/// <summary>
/// Ce que les pouvoirs ont appris au joueur local. Avec le mod, cela s'affiche à côté des pseudos en réunion :
/// le rôle révélé d'un joueur pour toute la partie, ou une note, jusqu'à la réunion suivante.
/// </summary>
[HarmonyPatch]
internal static class Reveals
{
    private static readonly HashSet<byte> Known = new();
    private static readonly Dictionary<byte, string> Notes = new();

    [HarmonyPostfix, HarmonyPatch(typeof(ShipStatus), nameof(ShipStatus.Start))]
    private static void Clear()
    {
        Known.Clear();
        Notes.Clear();
    }

    [HarmonyPostfix, HarmonyPatch(typeof(MeetingHud), nameof(MeetingHud.Start))]
    private static void ClearNotes() => Notes.Clear();

    public static void Add(byte playerId) => Known.Add(playerId);

    public static bool Contains(byte playerId) => Known.Contains(playerId);

    public static void Send(PlayerControl receiver, byte playerId)
    {
        if (receiver.AmOwner) Add(playerId);
        else ModRpc.SendFromHost(ModRpc.Kind.Reveal, writer => writer.Write(playerId), receiver.OwnerId);
    }

    public static void AddNote(byte playerId, string text) => Notes[playerId] = text;

    public static string? NoteOn(byte playerId) => Notes.TryGetValue(playerId, out var text) ? text : null;

    public static void SendNote(PlayerControl receiver, byte playerId, string text)
    {
        if (receiver.AmOwner) AddNote(playerId, text);
        else ModRpc.SendFromHost(ModRpc.Kind.Note, writer =>
        {
            writer.Write(playerId);
            writer.Write(text);
        }, receiver.OwnerId);
    }
}
