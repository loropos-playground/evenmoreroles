using System.Collections.Generic;
using System.Linq;
using EvenMoreRoles.Roles;
using HarmonyLib;
using TMPro;
using UnityEngine;

namespace EvenMoreRoles.Features;

/// <summary>
/// Une fois mort, affiche les tâches de chaque joueur, si elles comptent, puis son rôle : « Nova 3/10 Voyante »,
/// au-dessus des têtes, et à côté du pseudo en réunion. Pour les joueurs sans le mod, l'hôte écrit la même chose dans les pseudos (DeadNames).
/// De son vivant, un joueur ne voit que son propre rôle du mod et celui de ses alliés Imposteurs, sauf le Méchant Devin.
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

            // L'hôte envoie des rôles à côté des pseudos (RoleDisplay). Avec le mod, notre étiquette les remplace.
            if (!dead && !player.AmOwner && (Camouflager.HidesNames || Camouflager.StillGrayInMeeting)) SetText(name, Camouflager.HiddenName);
            else
            {
                // Après un camouflage, l'hôte ne reçoit pas son propre message pour retrouver les pseudos.
                if (GameState.AmHost && name.text == Camouflager.HiddenName) name.SetText(player.Data.PlayerName);
                var plainName = PaintTarget(RoleDisplay.WithoutRole(name.text), player.PlayerId);
                SetText(name, NameMarks.Keep(IsRedAlly(player.Data) ? DoubleAgent.PaintRed(plainName) : plainName, player.PlayerId, name.text));
            }

            UpdateLabel(player, name, inGame ? RoleToShow(player.Data, dead) : null, dead);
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

            var name = PaintTarget(RoleDisplay.WithoutRole(area.NameText.text), id);
            if (IsRedAlly(data)) name = DoubleAgent.PaintRed(name);
            if (RoleToShow(data, dead) is { } role)
            {
                name = RoleDisplay.WithNote(name, Describe(role, data, dead));
                FitOnOneLine(area.NameText);
            }
            else if (MeetingNotes.On(id) is { } note)
            {
                name = RoleDisplay.WithNote(name, note);
                FitOnOneLine(area.NameText);
            }

            if (!dead && !data.IsDead && CustomRoles.OfLocalPlayer is MeetingCommandRole && id != PlayerControl.LocalPlayer.PlayerId) name = RoleDisplay.WithNumber(name, id);
            SetText(area.NameText, NameMarks.Keep(name, id, area.NameText.text));
        }
    }

    // Le menu Hanter écrit seulement « Coéquipier » ou « Imposteur » : on y met le vrai rôle, dans la couleur de son camp.
    [HarmonyPostfix, HarmonyPatch(typeof(HauntMenuMinigame), nameof(HauntMenuMinigame.FixedUpdate))]
    private static void UpdateHaunt(HauntMenuMinigame __instance)
    {
        var target = __instance.HauntTarget;
        if (__instance.FilterText == null || target == null || target.Data == null || !GameState.LocalPlayerIsDead) return;
        if (RoleToShow(target.Data, true) is { } role) SetText(__instance.FilterText, Chat.Highlight.Paint(role.Name, role.Team));
    }

    /// <summary>Mort, tous les rôles. Vivant, son propre rôle du mod et celui des autres Imposteurs si on en est un.</summary>
    private static KnownRole? RoleToShow(NetworkedPlayerInfo data, bool dead)
    {
        var me = PlayerControl.LocalPlayer;
        if (me == null || me.Data == null) return null;
        if (!dead && me.PlayerId != data.PlayerId && !RoleDisplay.KnowsAllyRoles(me.PlayerId)) return null;
        if (!dead && IsFooledBy(data)) return new KnownRole(DoubleAgent.FakeRole(data.PlayerId, me.PlayerId), Team.Impostor);

        var known = dead || (me.PlayerId == data.PlayerId ? CustomRoles.Of(data.PlayerId) != null || RoleDisplay.ShowsOwnBaseRole(data) : RoleDisplay.AreAllies(data, me.Data));
        return known && RolesWhenAlive.TryGetValue(data.PlayerId, out var role) ? role : null;
    }

    // Chez les autres joueurs, l'hôte a déjà mis la couleur dans le texte.
    private static string PaintTarget(string name, byte id) =>
        GameState.AmHost && PlayerControl.LocalPlayer != null ? NameMarks.Paint(NameMarks.Unpaint(name), id, PlayerControl.LocalPlayer.PlayerId) : name;

    private static bool IsRedAlly(NetworkedPlayerInfo data) => IsFooledBy(data)
        || PlayerControl.LocalPlayer != null && PlayerControl.LocalPlayer.Data != null && RoleDisplay.AreAllies(data, PlayerControl.LocalPlayer.Data);

    private static bool IsFooledBy(NetworkedPlayerInfo data)
    {
        var me = PlayerControl.LocalPlayer;
        return me != null && me.Data != null && DoubleAgent.Fools(data, me.Data);
    }

    /// <summary>Rôles de tous les Imposteurs de la partie, morts compris, sauf celui d'un joueur.</summary>
    public static List<string> ImpostorRoles(byte except) => RolesWhenAlive.Where(known => known.Key != except && known.Value.Team == Team.Impostor)
        .OrderBy(known => known.Key).Select(known => known.Value.Name).ToList();

    /// <summary>Le dernier rôle connu d'un joueur de son vivant, rôles du jeu compris.</summary>
    public static string? KnownName(byte id) => RolesWhenAlive.TryGetValue(id, out var role) ? role.Name : null;

    /// <summary>Tous les rôles présents dans la partie, sauf celui d'un joueur. L'hôte les connaît tous.</summary>
    public static List<(string Name, Team Team)> RolesInGame(byte except) => RolesWhenAlive.Where(known => known.Key != except)
        .Select(known => (known.Value.Name, known.Value.Team)).Distinct().ToList();

    private static void RememberRole(NetworkedPlayerInfo data)
    {
        if (data.IsDead || data.Role == null) return;
        RolesWhenAlive[data.PlayerId] = new KnownRole(CustomRoles.RoleName(data), CustomRoles.TeamOf(data));
    }

    private static void UpdateLabel(PlayerControl player, TextMeshPro name, KnownRole? shown, bool showTasks)
    {
        var id = player.PlayerId;
        PlayerLabels.TryGetValue(id, out var label);
        if (shown is not { } role)
        {
            if (label != null && label.gameObject.activeSelf) label.gameObject.SetActive(false);
            return;
        }

        if (label == null) PlayerLabels[id] = label = CreateLabel(name);
        if (!label.gameObject.activeSelf) label.gameObject.SetActive(true);
        SetText(label, Describe(role, player.Data, showTasks));
        label.color = Color.white; // Le texte donne la couleur du rôle, les tâches restent blanches.
    }

    /// <summary>Chez l'hôte : les tâches et le rôle d'un joueur, comme un mort doit les lire.</summary>
    public static string? ForDead(NetworkedPlayerInfo data) => RolesWhenAlive.TryGetValue(data.PlayerId, out var role) ? Describe(role, data, true) : null;

    private static string Describe(KnownRole role, NetworkedPlayerInfo data, bool showTasks)
    {
        if (!showTasks)
            return RoleDisplay.PaintRole(role.Name, PlayerControl.LocalPlayer != null && PlayerControl.LocalPlayer.PlayerId == data.PlayerId ? PowerWait.ColorFor(data.PlayerId, role.Team) : role.Team);
        var name = RoleDisplay.PaintRole(role.Name + AddOns.Suffix(data.PlayerId), role.Team) + Couple.Suffix(data.PlayerId);
        // Celles du Taskito ne comptent pas pour les Coéquipiers, mais elles le font gagner.
        var (done, total) = role.Team == Team.Crewmate ? TaskCount.Of(data) : CustomRoles.Of(data.PlayerId) is Taskito ? TaskCount.All(data) : (0, 0);
        return total > 0 ? $"{done}/{total} {name}" : name;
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
}
