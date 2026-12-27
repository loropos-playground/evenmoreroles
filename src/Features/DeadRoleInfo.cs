using System.Collections.Generic;
using EvenMoreRoles.Roles;
using HarmonyLib;
using TMPro;
using UnityEngine;

namespace EvenMoreRoles.Features;

/// <summary>
/// Une fois mort, affiche le rôle de chaque joueur (et ses tâches s'il est crewmate),
/// au-dessus des têtes, et à côté du pseudo en réunion. Visible seulement par les joueurs qui ont le mod.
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

    [HarmonyPostfix, HarmonyPatch(typeof(ShipStatus), nameof(ShipStatus.Start))]
    private static void OnGameStart()
    {
        RolesWhenAlive.Clear();
        PlayerLabels.Clear();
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

            // L'hôte envoie à chaque joueur son rôle à côté de son pseudo. Avec le mod, notre étiquette le remplace.
            if (IsOwnRole(player.PlayerId)) SetText(name, RoleDisplay.WithoutRole(name.text));
            UpdateLabel(player, name, inGame && (dead || IsOwnRole(player.PlayerId)), dead);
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
            if (data == null) continue;

            var name = RoleDisplay.WithoutRole(area.NameText.text);
            var visible = dead || Reveals.Contains(id) || IsOwnRole(id);
            if (visible && RolesWhenAlive.TryGetValue(id, out var role))
            {
                name = RoleDisplay.WithRole(name, Describe(role, data, dead), role.Team);
                FitOnOneLine(area.NameText);
            }

            SetText(area.NameText, name);
        }
    }

    private static bool IsOwnRole(byte id) =>
        PlayerControl.LocalPlayer != null && PlayerControl.LocalPlayer.PlayerId == id && CustomRoles.Of(id) != null;

    private static void RememberRole(NetworkedPlayerInfo data)
    {
        if (data.IsDead || data.Role == null) return;
        RolesWhenAlive[data.PlayerId] = new KnownRole(CustomRoles.RoleName(data),
            CustomRoles.Of(data.PlayerId)?.Team ?? (data.Role.IsImpostor ? Team.Impostor : Team.Crewmate));
    }

    private static void UpdateLabel(PlayerControl player, TextMeshPro name, bool visible, bool showTasks)
    {
        var id = player.PlayerId;
        PlayerLabels.TryGetValue(id, out var label);
        if (!visible || !RolesWhenAlive.TryGetValue(id, out var role))
        {
            if (label != null && label.gameObject.activeSelf) label.gameObject.SetActive(false);
            return;
        }

        if (label == null) PlayerLabels[id] = label = CreateLabel(name);
        if (!label.gameObject.activeSelf) label.gameObject.SetActive(true);
        SetText(label, Describe(role, player.Data, showTasks));
        label.color = CustomRole.ColorOf(role.Team);
    }

    private static string Describe(KnownRole role, NetworkedPlayerInfo data, bool showTasks)
    {
        if (!showTasks || role.Team != Team.Crewmate) return role.Name;
        var (done, total) = CountTasks(data);
        return $"{role.Name} {done}/{total}";
    }

    private static void SetText(TextMeshPro text, string value)
    {
        if (text.text != value) text.SetText(value);
    }

    // Un long pseudo suivi d'un long rôle rétrécit au lieu de dépasser de la case.
    private static void FitOnOneLine(TextMeshPro text)
    {
        if (text.enableAutoSizing && !text.enableWordWrapping) return;
        if (!text.enableAutoSizing)
        {
            text.fontSizeMax = text.fontSize;
            text.fontSizeMin = text.fontSize * 0.5f;
            text.enableAutoSizing = true;
        }

        text.enableWordWrapping = false;
    }

    private static TextMeshPro CreateLabel(TextMeshPro name)
    {
        var label = Object.Instantiate(name, name.transform);
        label.gameObject.name = LabelName;
        label.transform.localPosition = new Vector3(0f, 0.2f, 0f);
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
