using EvenMoreRoles.Settings;
using HarmonyLib;
using Hazel;
using UserList = Il2CppSystem.Collections.Generic.List<byte>;

namespace EvenMoreRoles.Features;

/// <summary>
/// Plusieurs joueurs passent au scanner en même temps. Le jeu laisse passer le premier de la file d'attente :
/// l'hôte envoie donc à chaque joueur de la file une version où il est premier. Cela marche aussi sans le mod.
/// </summary>
[HarmonyPatch(typeof(MedScanSystem))]
internal static class SharedScan
{
    private const byte SendToOneClient = 6;
    private const byte ObjectData = 1;

    [HarmonyPostfix, HarmonyPatch(nameof(MedScanSystem.UpdateSystem))]
    private static void OnRequest(MedScanSystem __instance) => Share(__instance);

    [HarmonyPostfix, HarmonyPatch(nameof(MedScanSystem.Deteriorate))]
    private static void OnTick(MedScanSystem __instance) => Share(__instance);

    private static void Share(MedScanSystem system)
    {
        if (!system.IsDirty || !GameState.AmHost || !GameSettings.SharedScan.Enabled) return;

        // Sans cela, le jeu enverrait ensuite la même file à tout le monde.
        system.MarkClean();

        var users = system.UsersList;
        foreach (var player in PlayerControl.AllPlayerControls)
        {
            if (player == null || player.AmOwner || !PutFirst(users, player.PlayerId)) continue;
            Send(system, player.OwnerId);
        }

        PutFirst(users, PlayerControl.LocalPlayer.PlayerId);
    }

    /// <returns>Faux si le joueur n'est pas dans la file.</returns>
    private static bool PutFirst(UserList users, byte playerId)
    {
        if (!users.Remove(playerId)) return false;
        users.Insert(0, playerId);
        return true;
    }

    private static void Send(MedScanSystem system, int clientId)
    {
        var client = AmongUsClient.Instance;
        var writer = MessageWriter.Get(SendOption.Reliable);
        writer.StartMessage(SendToOneClient);
        writer.Write(client.GameId);
        writer.WritePacked(clientId);
        writer.StartMessage(ObjectData);
        writer.WritePacked(ShipStatus.Instance.NetId);
        writer.StartMessage((byte)SystemTypes.MedBay);
        system.Serialize(writer, false);
        writer.EndMessage();
        writer.EndMessage();
        writer.EndMessage();
        client.SendOrDisconnect(writer);
        writer.Recycle();
    }
}
