using System.Collections.Generic;
using EvenMoreRoles.Chat;
using EvenMoreRoles.Roles;
using HarmonyLib;
using UnityEngine;

namespace EvenMoreRoles.Features;

/// <summary>
/// Chez l'hôte : envoie à chaque mort les tâches et le rôle de tous les joueurs, à côté de leur pseudo. Lui seul les reçoit.
/// Avec le mod, DeadRoleInfo les remplace par son propre affichage. Pendant une réunion, les pseudos ne changent plus :
/// RoleDisplay les envoie juste avant.
/// </summary>
[HarmonyPatch]
internal static class DeadNames
{
    // Un seul mort par passage : on n'envoie jamais tout d'un coup.
    private const float TimeBetweenSends = 0.25f;

    private static readonly Dictionary<(byte Viewer, byte Player), string> Sent = new();
    private static float _nextSend;

    [HarmonyPostfix, HarmonyPatch(typeof(ShipStatus), nameof(ShipStatus.Start))]
    private static void OnGameStart() => Sent.Clear();

    [HarmonyPostfix, HarmonyPatch(typeof(HudManager), nameof(HudManager.Update))]
    private static void Update()
    {
        if (Time.time < _nextSend && _nextSend - Time.time < 1f) return;
        _nextSend = Time.time + TimeBetweenSends;
        if (!GameState.AmHost || !GameState.InGame || MeetingHud.Instance != null || StatusLine.IsPaused) return;

        foreach (var viewer in PlayerControl.AllPlayerControls)
        {
            if (viewer == null || viewer.AmOwner || viewer.Data == null || viewer.Data.Disconnected || !viewer.Data.IsDead) continue;
            var names = new List<(PlayerControl, string)>();
            foreach (var player in PlayerControl.AllPlayerControls)
            {
                if (player == null || player.Data == null || player.Data.Disconnected || DeadRoleInfo.ForDead(player.Data) is not { } info) continue;
                var key = (viewer.PlayerId, player.PlayerId);
                if (Sent.TryGetValue(key, out var before) && before == info) continue;
                Sent[key] = info;
                names.Add((player, RoleDisplay.NameSeenBy(player, viewer)));
            }

            if (names.Count == 0) continue;
            ModMessage.SendNames(viewer, names);
            return;
        }
    }
}
