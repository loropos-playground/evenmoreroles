using AmongUs.GameOptions;
using Hazel;

namespace EvenMoreRoles.Roles;

/// <summary>
/// Change le rôle du jeu d'un joueur en cours de partie, pour tout le monde. <c>RpcSetRole</c> ne suffit pas :
/// chez l'hôte, il ne change pas toujours le rôle d'un joueur vivant.
/// </summary>
internal static class RoleChange
{
    public static void Apply(PlayerControl player, RoleTypes role)
    {
        var writer = AmongUsClient.Instance.StartRpcImmediately(player.NetId, (byte)RpcCalls.SetRole, SendOption.Reliable);
        writer.Write((ushort)role);
        writer.Write(true); // Remplace le rôle déjà reçu.
        AmongUsClient.Instance.FinishRpcImmediately(writer);
        ApplyHere(player, role);
        player.Data.MarkDirty(); // Les autres joueurs doivent aussi le savoir vivant ou mort.
    }

    public static void ApplyHere(PlayerControl player, RoleTypes role)
    {
        var wasAlive = !player.Data.IsDead;
        RoleManager.Instance.SetRole(player, role);
        // Un rôle de fantôme ne doit pas faire passer un vivant pour mort sur l'écran de fin.
        if (wasAlive && player.Data.IsDead) player.Data.IsDead = false;
        Plugin.Logger.LogInfo($"Rôle du jeu de {player.PlayerId} : {player.Data.Role?.Role}, {(player.Data.IsDead ? "mort" : "vivant")}");
    }
}
