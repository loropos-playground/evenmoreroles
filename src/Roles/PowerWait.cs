using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using UnityEngine;

namespace EvenMoreRoles.Roles;

/// <summary>
/// Attente d'un pouvoir qui s'active quelques secondes après le début de la partie ou d'une manche. Le joueur, et lui seul, lit alors
/// son rôle en rouge, puis à la couleur de son camp dès que son pouvoir est actif. Aucun Imposteur n'est concerné : son bouton montre déjà son cooldown.
/// </summary>
[HarmonyPatch]
internal static class PowerWait
{
    // Chez l'hôte, la fin de l'attente de chaque joueur. Chez un autre joueur qui a le mod, seulement la sienne, et l'hôte lui dit quand elle finit.
    private static readonly Dictionary<byte, float> EndsAt = new();

    public static bool IsWaiting(byte playerId) => EndsAt.ContainsKey(playerId);

    /// <summary>La couleur de son rôle, pour lui seul.</summary>
    public static Team ColorFor(byte playerId, Team team) => IsWaiting(playerId) && CustomRoles.Of(playerId) != null ? Team.Impostor : team;

    /// <summary>Appelé chez l'hôte quand l'attente commence.</summary>
    public static void Start(PlayerControl player, float seconds)
    {
        if (seconds <= 0f) return;
        EndsAt[player.PlayerId] = Time.time + seconds;
        Plugin.Logger.LogInfo($"{Time.time:0.0} s : pouvoir de {player.PlayerId} inactif pendant {seconds:0.#} s");
        Tell(player);
    }

    private static void End(byte playerId)
    {
        if (!EndsAt.Remove(playerId)) return;
        foreach (var player in PlayerControl.AllPlayerControls)
            if (player != null && player.PlayerId == playerId && player.Data != null && !player.Data.Disconnected) Tell(player);
    }

    private static void Tell(PlayerControl player)
    {
        if (player.AmOwner) return; // DeadRoleInfo le relit à chaque image.
        ModRpc.SendFromHost(ModRpc.Kind.PowerWait, writer => writer.Write(IsWaiting(player.PlayerId)), player.OwnerId);
        Chat.ModMessage.SendName(player, player, RoleDisplay.NameSeenBy(player, player));
    }

    /// <summary>Après un camouflage, l'hôte redit à chaque joueur qui a le mod si son pouvoir attend encore. Il ne relance aucune attente.</summary>
    public static void Confirm()
    {
        if (!GameState.AmHost || !GameState.InGame || MeetingHud.Instance != null) return;
        Plugin.Logger.LogInfo($"{Time.time:0.0} s : après un changement d'apparence, pouvoirs inactifs : {(EndsAt.Count == 0 ? "aucun" : string.Join(", ", EndsAt.Select(wait => $"{wait.Key} encore {wait.Value - Time.time:0.0} s")))}");
        foreach (var player in PlayerControl.AllPlayerControls)
            if (KillPower.IsAlive(player) && !player.AmOwner && CustomRoles.Of(player.PlayerId) is { } role && role.Team != Team.Impostor)
                ModRpc.SendFromHost(ModRpc.Kind.PowerWait, writer => writer.Write(IsWaiting(player.PlayerId)), player.OwnerId);
    }

    /// <summary>Chez un joueur qui a le mod : l'hôte lui dit si son pouvoir attend encore.</summary>
    public static void Show(bool isWaiting)
    {
        EndsAt.Clear();
        if (isWaiting && PlayerControl.LocalPlayer != null) EndsAt[PlayerControl.LocalPlayer.PlayerId] = float.MaxValue;
    }

    [HarmonyPostfix, HarmonyPatch(typeof(ShipStatus), nameof(ShipStatus.Start))]
    private static void OnGameStart() => EndsAt.Clear();

    [HarmonyPostfix, HarmonyPatch(typeof(HudManager), nameof(HudManager.Update))]
    private static void Update()
    {
        if (EndsAt.Count == 0 || !GameState.AmHost || !GameState.InGame) return;
        foreach (var id in EndsAt.Where(wait => Time.time >= wait.Value).Select(wait => wait.Key).ToList()) End(id);
    }

    // Une réunion garde les pseudos envoyés juste avant elle : le rouge y resterait jusqu'à la fin. RoleDisplay les renvoie ensuite.
    [HarmonyPrefix, HarmonyPatch(typeof(PlayerControl), nameof(PlayerControl.StartMeeting))]
    private static void BeforeMeeting()
    {
        if (!GameState.AmHost) return;
        foreach (var id in EndsAt.Keys.ToList()) End(id);
    }
}
