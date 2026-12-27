using System.Collections.Generic;
using HarmonyLib;

namespace EvenMoreRoles.Roles;

/// <summary>
/// Notes d'un pouvoir à côté des pseudos en réunion, pour un joueur qui a le mod, jusqu'à la réunion suivante.
/// Jamais un rôle : un rôle révélé par un pouvoir ne s'écrit que dans le chat.
/// </summary>
[HarmonyPatch]
internal static class MeetingNotes
{
    private static readonly Dictionary<byte, string> Notes = new();

    [HarmonyPostfix, HarmonyPatch(typeof(MeetingHud), nameof(MeetingHud.Start))]
    private static void Clear() => Notes.Clear();

    public static void Add(byte playerId, string text) => Notes[playerId] = text;

    public static string? On(byte playerId) => Notes.TryGetValue(playerId, out var text) ? text : null;

    public static void Send(PlayerControl receiver, byte playerId, string text)
    {
        if (receiver.AmOwner) Add(playerId, text);
        else ModRpc.SendFromHost(ModRpc.Kind.Note, writer =>
        {
            writer.Write(playerId);
            writer.Write(text);
        }, receiver.OwnerId);
    }
}
