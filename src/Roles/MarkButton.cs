using System.Collections.Generic;
using HarmonyLib;
using Hazel;
using InnerNet;
using UnityEngine;
using Object = UnityEngine.Object;

namespace EvenMoreRoles.Roles;

/// <summary>
/// Avec le mod, la Sorcière a un bouton pour marquer à côté du Kill Button, qui tue alors en un clic.
/// L'hôte ne connaît qu'une façon de jouer ce rôle, celle des joueurs sans le mod : Marquer envoie un clic sur Kill, et Kill en envoie deux.
/// </summary>
[HarmonyPatch]
internal static class MarkButton
{
    // L'hôte attend un second clic avant de marquer : d'ici là, un autre envoi serait pris pour un kill.
    private const float AnswerTime = 1.5f;

    // Chez la Sorcière qui a le mod.
    private static readonly HashSet<byte> Marked = new();
    private static KillButton? _button;
    private static float _readyAt;
    private static float _cooldown = 1f;
    private static float _sentUntil;

    /// <summary>Vrai s'il lui reste une marque à poser : sans cela, le Kill Button suffit.</summary>
    public static bool IsNeeded => CustomRoles.OfLocalPlayer is Witch && !KillPower.IsLabelNormal && !GameState.LocalPlayerIsDead;

    [HarmonyPostfix, HarmonyPatch(typeof(ShipStatus), nameof(ShipStatus.Start))]
    private static void OnGameStart()
    {
        Marked.Clear();
        _readyAt = _sentUntil = 0f;
    }

    // ---------------------------------------------------------------- envoi par l'hôte

    public static void Send(PlayerControl witch, float left, float cooldown, ICollection<byte> marked)
    {
        if (witch.AmOwner)
        {
            Show(left, cooldown, marked);
            return;
        }

        ModRpc.SendFromHost(ModRpc.Kind.MarkButton, writer =>
        {
            writer.Write(left);
            writer.Write(cooldown);
            writer.Write((byte)marked.Count);
            foreach (var id in marked) writer.Write(id);
        }, witch.OwnerId);
    }

    public static void Read(MessageReader reader)
    {
        var left = reader.ReadSingle();
        var cooldown = reader.ReadSingle();
        var marked = new List<byte>();
        for (var count = reader.ReadByte(); count > 0; count--) marked.Add(reader.ReadByte());
        Show(left, cooldown, marked);
    }

    private static void Show(float left, float cooldown, IEnumerable<byte> marked)
    {
        _readyAt = Time.time + left;
        _cooldown = Mathf.Max(0.1f, cooldown);
        Marked.Clear();
        Marked.UnionWith(marked);
    }

    // ---------------------------------------------------------------- bouton

    [HarmonyPostfix, HarmonyPatch(typeof(HudManager), nameof(HudManager.Update))]
    private static void Draw(HudManager __instance)
    {
        var kill = __instance.KillButton;
        var visible = GameState.InGame && kill != null && kill.gameObject.activeSelf && MeetingHud.Instance == null && IsNeeded;
        if (_button == null)
        {
            if (!visible) return;
            _button = Create(kill!);
        }

        if (_button.gameObject.activeSelf != visible) _button.ToggleVisible(visible);
        if (!visible) return;

        ButtonArt.Draw(_button, "witch");
        if (_button.buttonLabelText.text != KillPower.MyLabel) _button.OverrideText(KillPower.MyLabel);

        // Comme sans le mod, il faut aussi que le kill soit prêt : le bouton montre le plus long des deux cooldowns.
        var me = PlayerControl.LocalPlayer;
        var left = Mathf.Max(0f, _readyAt - Time.time);
        if (me.killTimer > left) _button.SetCoolDown(me.killTimer, Mathf.Max(me.killTimer, GameManager.Instance.LogicOptions.GetKillCooldown()));
        else _button.SetCoolDown(left, _cooldown);

        if (Target() != null) _button.SetEnabled();
        else _button.SetDisabled();
        // La touche des pouvoirs du jeu, libre pour ce rôle. Pendant l'écriture d'un message, CanMove est faux.
        if (me.CanMove && Input.GetKeyDown(KeyCode.F)) Mark();
    }

    // Dans la même grille que les autres boutons : le jeu le range à la suite.
    private static KillButton Create(KillButton model)
    {
        var button = Object.Instantiate(model, model.transform.parent);
        button.name = "EMR_MarkButton";
        var click = button.GetComponent<PassiveButton>();
        click.OnClick = new UnityEngine.UI.Button.ButtonClickedEvent();
        click.OnClick.AddListener((System.Action)Mark);
        return button;
    }

    /// <summary>Le joueur que viserait le Kill Button, s'il peut être marqué maintenant.</summary>
    private static PlayerControl? Target()
    {
        var me = PlayerControl.LocalPlayer;
        var target = HudManager.Instance.KillButton.currentTarget;
        if (!me.CanMove || me.killTimer > 0f || Time.time < _readyAt || Time.time < _sentUntil) return null;
        return target == null || Marked.Contains(target.PlayerId) ? null : target;
    }

    private static void Mark()
    {
        if (!IsNeeded || MeetingHud.Instance != null || Target() is not { } target) return;
        _sentUntil = Time.time + AnswerTime;
        PlayerControl.LocalPlayer.CmdCheckMurder(target);
    }

    // ---------------------------------------------------------------- Kill Button

    [HarmonyPrefix, HarmonyPatch(typeof(KillButton), nameof(KillButton.DoClick))]
    private static bool OnKill(KillButton __instance)
    {
        if (!GameState.InGame || !IsNeeded) return true;
        var me = PlayerControl.LocalPlayer;
        var target = __instance.currentTarget;
        if (target == null || !me.CanMove || me.killTimer > 0f || MeetingHud.Instance != null) return false;

        me.CmdCheckMurder(target);
        if (GameState.AmHost) me.CheckMurder(target);
        else
        {
            var writer = AmongUsClient.Instance.StartRpcImmediately(me.NetId, (byte)RpcCalls.CheckMurder, SendOption.Reliable, AmongUsClient.Instance.HostId);
            writer.WriteNetObject(target);
            AmongUsClient.Instance.FinishRpcImmediately(writer);
        }

        __instance.SetTarget(null);
        return false;
    }
}
