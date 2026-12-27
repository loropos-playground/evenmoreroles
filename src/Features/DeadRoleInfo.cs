using System.Collections.Generic;
using EvenMoreRoles.Roles;
using HarmonyLib;
using TMPro;
using UnityEngine;

namespace EvenMoreRoles.Features;

/// <summary>
/// Une fois mort, affiche le rôle de chaque joueur (et ses tâches s'il est crewmate),
/// au-dessus des têtes et en réunion. Visible seulement par les joueurs qui ont le mod.
/// De son vivant, un joueur ne voit que les rôles qui lui ont été révélés, et son propre rôle du mod.
/// </summary>
[HarmonyPatch]
internal static class DeadRoleInfo
{
    private const string LabelName = "EMR_RoleInfo";

    private readonly record struct KnownRole(string Name, Team Team);

    // Le jeu remplace le rôle d'un mort par « fantôme » : on garde le dernier rôle connu de son vivant.
    private static readonly Dictionary<byte, KnownRole> RolesWhenAlive = new();
    private static readonly Dictionary<byte, TextMeshPro> PlayerLabels = new();
    private static readonly Dictionary<byte, TextMeshPro> MeetingLabels = new();

    [HarmonyPostfix, HarmonyPatch(typeof(ShipStatus), nameof(ShipStatus.Start))]
    private static void OnGameStart()
    {
        RolesWhenAlive.Clear();
        PlayerLabels.Clear();
        MeetingLabels.Clear();
    }

    [HarmonyPostfix, HarmonyPatch(typeof(HudManager), nameof(HudManager.Update))]
    private static void UpdatePlayers()
    {
        var inGame = GameState.InGame;
        var dead = GameState.LocalPlayerIsDead;

        foreach (var player in PlayerControl.AllPlayerControls)
        {
            if (player == null || player.Data == null) continue;
            if (inGame) RememberRole(player.Data);
            var name = player.cosmetics?.nameText;
            if (name == null) continue;
            RemoveRoleLine(name, player.PlayerId);
            UpdateLabel(PlayerLabels, player.PlayerId, name, new Vector3(0f, 0.2f, 0f), player.Data, inGame && (dead || IsOwnRole(player.PlayerId)), dead);
        }
    }

    [HarmonyPostfix, HarmonyPatch(typeof(MeetingHud), nameof(MeetingHud.Update))]
    private static void UpdateMeeting(MeetingHud __instance)
    {
        var dead = GameState.LocalPlayerIsDead;
        foreach (var area in __instance.playerStates)
        {
            if (area == null || area.NameText == null) continue;
            var id = area.PlayerId.Value;
            var data = GameData.Instance.GetPlayerById(id);
            RemoveRoleLine(area.NameText, id);
            if (data != null) UpdateLabel(MeetingLabels, id, area.NameText, new Vector3(0f, -0.18f, 0f), data, dead || Reveals.Contains(id) || IsOwnRole(id), dead);
        }
    }

    // L'hôte envoie à chaque joueur son rôle sous son pseudo (RoleDisplay). Avec le mod, notre étiquette le remplace.
    private static void RemoveRoleLine(TextMeshPro name, byte id)
    {
        if (!IsOwnRole(id)) return;
        var text = name.text;
        var end = text.IndexOf('\n');
        if (end >= 0) name.SetText(text[..end]);
    }

    private static bool IsOwnRole(byte id) =>
        PlayerControl.LocalPlayer != null && PlayerControl.LocalPlayer.PlayerId == id && CustomRoles.Of(id) != null;

    private static void RememberRole(NetworkedPlayerInfo data)
    {
        if (data.IsDead || data.Role == null) return;
        RolesWhenAlive[data.PlayerId] = new KnownRole(CustomRoles.RoleName(data),
            CustomRoles.Of(data.PlayerId)?.Team ?? (data.Role.IsImpostor ? Team.Impostor : Team.Crewmate));
    }

    private static void UpdateLabel(Dictionary<byte, TextMeshPro> labels, byte id, TextMeshPro name, Vector3 offset,
        NetworkedPlayerInfo data, bool visible, bool showTasks)
    {
        labels.TryGetValue(id, out var label);
        if (!visible || !RolesWhenAlive.TryGetValue(id, out var role))
        {
            if (label != null && label.gameObject.activeSelf) label.gameObject.SetActive(false);
            return;
        }

        if (label == null) labels[id] = label = CreateLabel(name, offset);
        if (!label.gameObject.activeSelf) label.gameObject.SetActive(true);

        var text = role.Name;
        if (showTasks && role.Team == Team.Crewmate)
        {
            var (done, total) = CountTasks(data);
            text += $" {done}/{total}";
        }

        if (label.text != text) label.SetText(text);
        label.color = CustomRole.ColorOf(role.Team);
    }

    private static TextMeshPro CreateLabel(TextMeshPro name, Vector3 offset)
    {
        var label = Object.Instantiate(name, name.transform);
        label.gameObject.name = LabelName;
        label.transform.localPosition = offset;
        label.transform.localScale = Vector3.one;
        label.fontSize = name.fontSize * 0.65f;
        label.enableWordWrapping = false;
        return label;
    }

    private static (int Done, int Total) CountTasks(NetworkedPlayerInfo data)
    {
        var done = 0;
        var total = 0;
        if (data.Tasks == null) return (done, total);
        foreach (var task in data.Tasks)
        {
            total++;
            if (task.Complete) done++;
        }

        return (done, total);
    }
}
