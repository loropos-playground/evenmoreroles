using System;
using System.Collections.Generic;
using System.Linq;
using EvenMoreRoles.Chat;
using HarmonyLib;
using Hazel;
using TMPro;
using UnityEngine;
using Object = UnityEngine.Object;

namespace EvenMoreRoles.Roles;

/// <summary>
/// En réunion, bouton d'un pouvoir sur chaque joueur, pour ceux qui ont le mod. Un clic envoie la même commande que sans le mod :
/// l'hôte ne connaît qu'une façon de jouer ces rôles. Les Devins choisissent d'abord un rôle dans une liste.
/// </summary>
[HarmonyPatch]
internal static class MeetingButtons
{
    private const byte Nobody = byte.MaxValue;
    private const float TimeBetweenClicks = 3f; // Le même délai que le chat du jeu, par lequel part la commande.
    private const int Columns = 4;

    private sealed record Power(string Command, string Image, byte Chosen, List<(string Name, Team Team)> Choices);

    // Chez le joueur qui a le pouvoir. Vide quand il ne peut pas l'utiliser.
    private static Power? _power;
    private static readonly Dictionary<byte, SpriteRenderer> Buttons = new();
    private static GameObject? _list;
    private static float _nextClick;
    private static Sprite? _square;

    // ---------------------------------------------------------------- envoi par l'hôte

    /// <param name="role">Null pour retirer les boutons.</param>
    public static void Send(PlayerControl player, MeetingCommandRole? role)
    {
        var power = role == null ? null : new Power(role.Command, role.ButtonImage, role.Chosen ?? Nobody, role.Choices().ToList());
        if (player.AmOwner)
        {
            Show(power);
            return;
        }

        ModRpc.SendFromHost(ModRpc.Kind.MeetingPower, writer =>
        {
            writer.Write(power?.Command ?? "");
            if (power == null) return;
            writer.Write(power.Image);
            writer.Write(power.Chosen);
            writer.Write((byte)power.Choices.Count);
            foreach (var (name, team) in power.Choices)
            {
                writer.Write(name);
                writer.Write((byte)team);
            }
        }, player.OwnerId);
    }

    public static void Read(MessageReader reader)
    {
        var command = reader.ReadString();
        if (command == "")
        {
            Show(null);
            return;
        }

        var image = reader.ReadString();
        var chosen = reader.ReadByte();
        var choices = new List<(string, Team)>();
        for (var left = reader.ReadByte(); left > 0; left--) choices.Add((reader.ReadString(), (Team)reader.ReadByte()));
        Show(new Power(command, image, chosen, choices));
    }

    private static void Show(Power? power)
    {
        _power = power;
        CloseList();
    }

    [HarmonyPostfix, HarmonyPatch(typeof(ShipStatus), nameof(ShipStatus.Start))]
    private static void OnGameStart() => Show(null);

    // ---------------------------------------------------------------- boutons

    [HarmonyPostfix, HarmonyPatch(typeof(MeetingHud), nameof(MeetingHud.Update))]
    private static void Draw(MeetingHud __instance)
    {
        var power = GameState.InGame && !GameState.LocalPlayerIsDead && __instance.CurrentState is MeetingHud.MeetingStates.Discussion
            or MeetingHud.MeetingStates.NotVoted or MeetingHud.MeetingStates.Voted ? _power : null;
        if (power == null)
        {
            if (Buttons.Count == 0 && _list == null) return;
            foreach (var button in Buttons.Values)
                if (button != null) Object.Destroy(button.gameObject);
            Buttons.Clear();
            CloseList();
            return;
        }

        foreach (var area in __instance.playerStates)
        {
            if (area == null) continue;
            var id = area.PlayerId.Value;
            Buttons.TryGetValue(id, out var button);
            var isShown = !area.AmDead && CanTarget(id, power);
            if (button == null)
            {
                if (!isShown) continue;
                Buttons[id] = button = CreateButton(area, id, power);
            }

            if (button.gameObject.activeSelf != isShown) button.gameObject.SetActive(isShown);
            button.color = power.Chosen == Nobody || power.Chosen == id ? Color.white : new Color(1f, 1f, 1f, 0.45f);
        }
    }

    // Le Solitaire n'a pas de bouton sur un allié. L'Agent double en a l'air d'un : un bouton sur lui le trahirait.
    // Le Méchant Devin en a partout, car il peut deviner l'Agent double.
    private static bool CanTarget(byte id, Power power)
    {
        var me = PlayerControl.LocalPlayer.Data;
        var data = GameData.Instance.GetPlayerById(id);
        if (data == null || data.Disconnected || id == me.PlayerId) return false;
        return power.Choices.Count > 0 || CustomRoles.TeamOf(data) != Team.Impostor && !DoubleAgent.Fools(data, me);
    }

    private static SpriteRenderer CreateButton(PlayerVoteArea area, byte id, Power power)
    {
        // À gauche de la case, sur le portrait : la droite sert au vote.
        var bounds = area.Background.bounds;
        var min = area.transform.InverseTransformPoint(bounds.min);
        var max = area.transform.InverseTransformPoint(bounds.max);
        var height = max.y - min.y;

        var button = CreateSprite("EMR_MeetingButton", area.transform, EmbeddedImages.LoadUnit($"buttons/{power.Image}.png"), area.Background);
        button.transform.localPosition = new Vector3(min.x + height * 0.3f, (min.y + max.y) / 2f, -2f);
        button.transform.localScale = Vector3.one * (height * 0.5f);
        MakeClickable(button, Vector2.one, () => OnClick(id));
        return button;
    }

    private static void OnClick(byte id)
    {
        if (_power == null || _list != null || Time.time < _nextClick) return;
        if (_power.Choices.Count > 0) OpenList(id, _power);
        else Run(_power, id, "");
    }

    private static void Run(Power power, byte id, string choice)
    {
        CloseList();
        _nextClick = Time.time + TimeBetweenClicks;
        var arguments = $"{MeetingCommandRole.NumberOf(id)} {choice}".TrimEnd();
        if (GameState.AmHost) MeetingCommandRole.Run(PlayerControl.LocalPlayer, power.Command, arguments);
        else PlayerControl.LocalPlayer.RpcSendChat($"/cmd {power.Command} {arguments}"); // Avec « /cmd », seul l'hôte le reçoit.
    }

    // ---------------------------------------------------------------- liste des rôles

    private static void CloseList()
    {
        if (_list != null) Object.Destroy(_list);
        _list = null;
    }

    private static void OpenList(byte id, Power power)
    {
        var meeting = MeetingHud.Instance;
        var target = VotePower.FindAlive(id);
        if (meeting == null || target == null) return;

        _list = new GameObject("EMR_RoleList") { layer = meeting.gameObject.layer };
        var root = _list.transform;
        root.SetParent(meeting.transform, false);
        root.localPosition = new Vector3(0f, 0f, -5f);

        // Couvre tout l'écran : un clic à côté de la liste la ferme, sans toucher la réunion.
        var model = meeting.playerStates.First(area => area != null).Background;
        var shade = CreateSprite("Shade", root, Square(), model);
        shade.color = new Color(0f, 0f, 0f, 0.6f);
        shade.transform.localScale = new Vector3(30f, 20f, 1f);
        MakeClickable(shade, Vector2.one, CloseList);

        var rows = (power.Choices.Count + Columns - 1) / Columns;
        var rowHeight = Mathf.Min(0.5f, 3.6f / rows);
        var height = rows * rowHeight + 1f;
        var panel = CreateSprite("Panel", root, Square(), model);
        panel.color = new Color32(28, 34, 40, 255);
        panel.transform.localScale = new Vector3(7.8f, height, 1f);
        panel.transform.localPosition = new Vector3(0f, 0f, -0.5f);
        MakeClickable(panel, Vector2.one, () => { }); // Un clic entre deux rôles ne ferme pas la liste.

        var top = height / 2f;
        CreateText(meeting, model, root, $"Quel est le rôle de {ModMessage.PlainName(target)} ?", new Vector3(0f, top - 0.4f, -1.5f), new Vector2(7f, 0.45f), 2.4f);
        for (var i = 0; i < power.Choices.Count; i++)
        {
            var (name, team) = power.Choices[i];
            var place = new Vector3((i % Columns - (Columns - 1) / 2f) * 1.85f, top - 0.8f - rowHeight * (i / Columns + 0.5f), -1f);
            var row = CreateSprite(name, root, Square(), model);
            row.transform.localPosition = place;
            row.transform.localScale = new Vector3(1.75f, rowHeight * 0.86f, 1f);
            var normal = row.color = new Color32(58, 68, 78, 255);
            MakeClickable(row, Vector2.one, () => Run(power, id, name), isOver => row.color = isOver ? new Color32(92, 106, 120, 255) : normal);
            CreateText(meeting, model, root, Highlight.Paint(name, team), place + new Vector3(0f, 0f, -0.5f), new Vector2(1.65f, rowHeight * 0.8f), 1.8f);
        }
    }

    // ---------------------------------------------------------------- construction

    private static SpriteRenderer CreateSprite(string name, Transform parent, Sprite sprite, SpriteRenderer model)
    {
        var item = new GameObject(name) { layer = parent.gameObject.layer };
        item.transform.SetParent(parent, false);
        var renderer = item.AddComponent<SpriteRenderer>();
        renderer.sprite = sprite;
        renderer.sortingLayerID = model.sortingLayerID;
        renderer.sortingOrder = model.sortingOrder;
        return renderer;
    }

    private static void CreateText(MeetingHud meeting, SpriteRenderer model, Transform parent, string text, Vector3 position, Vector2 size, float fontSize)
    {
        var item = new GameObject("Text") { layer = parent.gameObject.layer };
        item.transform.SetParent(parent, false);
        item.transform.localPosition = position;
        var label = item.AddComponent<TextMeshPro>();
        label.font = meeting.TitleText.font;
        label.fontSharedMaterial = meeting.TitleText.fontSharedMaterial;
        label.enableWordWrapping = false;
        label.alignment = TextAlignmentOptions.Center;
        label.rectTransform.sizeDelta = size;
        label.fontSizeMin = 0.8f;
        label.fontSizeMax = fontSize;
        label.enableAutoSizing = true;
        label.SetText(text);
        label.sortingLayerID = model.sortingLayerID;
        label.sortingOrder = model.sortingOrder;
    }

    private static void MakeClickable(SpriteRenderer renderer, Vector2 size, Action onClick, Action<bool>? onHover = null)
    {
        renderer.gameObject.AddComponent<BoxCollider2D>().size = size;
        var button = renderer.gameObject.AddComponent<PassiveButton>();
        button.OnClick = new UnityEngine.UI.Button.ButtonClickedEvent();
        button.OnClick.AddListener(onClick);
        button.OnMouseOver = new UnityEngine.Events.UnityEvent();
        button.OnMouseOut = new UnityEngine.Events.UnityEvent();
        if (onHover == null) return;
        button.OnMouseOver.AddListener((Action)(() => onHover(true)));
        button.OnMouseOut.AddListener((Action)(() => onHover(false)));
    }

    private static Sprite Square()
    {
        if (_square != null) return _square;
        var white = Texture2D.whiteTexture;
        _square = Sprite.Create(white, new Rect(0f, 0f, white.width, white.height), new Vector2(0.5f, 0.5f), white.width);
        _square.hideFlags |= HideFlags.HideAndDontSave;
        return _square;
    }
}
