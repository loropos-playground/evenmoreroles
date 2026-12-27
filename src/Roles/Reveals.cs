using System.Collections.Generic;
using HarmonyLib;

namespace EvenMoreRoles.Roles;

/// <summary>
/// Joueurs dont le rôle a été révélé au joueur local. Avec le mod, ce rôle s'affiche sous leur pseudo en réunion.
/// </summary>
[HarmonyPatch]
internal static class Reveals
{
    private static readonly HashSet<byte> Known = new();

    [HarmonyPostfix, HarmonyPatch(typeof(ShipStatus), nameof(ShipStatus.Start))]
    private static void Clear() => Known.Clear();

    public static void Add(byte playerId) => Known.Add(playerId);

    public static bool Contains(byte playerId) => Known.Contains(playerId);

    public static void Send(PlayerControl receiver, byte playerId)
    {
        if (receiver.AmOwner) Add(playerId);
        else ModRpc.SendFromHost(ModRpc.Kind.Reveal, writer => writer.Write(playerId), receiver.OwnerId);
    }
}
