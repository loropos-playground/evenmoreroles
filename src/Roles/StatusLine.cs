using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using TMPro;
using UnityEngine;

namespace EvenMoreRoles.Roles;

/// <summary>
/// Information d'un pouvoir qui change pendant la partie, pour un seul joueur, par exemple la salle d'un joueur suivi.
/// Sans le mod, elle est écrite au-dessus de son pseudo. Avec le mod, en haut de son écran. Elle disparaît pendant les réunions.
/// </summary>
[HarmonyPatch]
internal static class StatusLine
{
    private const float NoticeTime = 5f;
    private const float ExileWait = 5f; // Au cas où l'écran d'éjection ne serait jamais vu.
    private const float FromTop = 0.57f; // Juste sous la barre des tâches. L'écran fait 6 de haut.

    private sealed record Line(string Text, bool OnScreen, bool AboveName);

    // Chez l'hôte : ce que lit chaque joueur. L'alerte vient du pouvoir d'un autre, et passe avant la ligne de son propre rôle.
    private static readonly Dictionary<(byte Player, string Source), Line> Alerts = new();
    private static readonly Dictionary<byte, Line> Lines = new();
    private static bool _paused;
    private static bool _meetingSeen;
    private static bool _exileSeen;
    private static float? _closedAt;

    // Chez chaque joueur qui a le mod : ce qu'il lit lui-même.
    private static string _mine = "";
    private static string _drawn = "";
    private static TextMeshPro? _label;

    /// <summary>Le texte à écrire au-dessus de son pseudo.</summary>
    public static string? Of(byte playerId) => Join(playerId, line => line.AboveName) is { Length: > 0 } text ? InlineIcons.Remove(text) : null;

    private static string Join(byte playerId, System.Func<Line, bool> isShown) => string.Join("\n",
        Alerts.Where(alert => alert.Key.Player == playerId).OrderBy(alert => alert.Key.Source, System.StringComparer.Ordinal).Select(alert => alert.Value)
            .Append(Lines.GetValueOrDefault(playerId)).Where(line => line != null && isShown(line)).Select(line => line!.Text));

    /// <summary>Vrai du début d'une réunion à la fin de l'éjection.</summary>
    public static bool IsPaused
    {
        get
        {
            if (!_paused) return false;
            if (MeetingHud.Instance != null) _meetingSeen = true;
            else if (_meetingSeen && ExileController.Instance != null) _exileSeen = true;
            else if (_meetingSeen)
            {
                // Il peut y avoir un instant vide entre la fin du vote et l'écran d'éjection : la manche ne reprend qu'après cet écran.
                _closedAt ??= Time.time;
                if (!_exileSeen && Time.time < _closedAt + ExileWait) return true;
                _paused = false;
                Plugin.Logger.LogInfo($"{Time.time:0.0} s : reprise de la manche{(_exileSeen ? "" : ", sans écran d'éjection vu")}");
            }

            return _paused;
        }
    }

    /// <param name="text">Une ligne par information, avec ses icônes (InlineIcons). Vide pour ne plus rien afficher.</param>
    /// <param name="aboveName">Faux si elle resterait trop longtemps au-dessus du pseudo : sans le mod, le joueur ne la lit pas.</param>
    /// <param name="onScreen">Faux si le pouvoir a un autre affichage avec le mod.</param>
    public static void Set(PlayerControl player, string text, bool onScreen = true, bool aboveName = true) =>
        Set(Lines, player.PlayerId, player, new Line(text, onScreen, aboveName));

    /// <summary>Affiche une alerte au-dessus de la ligne de son rôle, sans la remplacer.</summary>
    /// <param name="source">Le rôle qui l'envoie : un joueur peut en recevoir plusieurs.</param>
    public static void SetAlert(PlayerControl player, string text, string source) =>
        Set(Alerts, (player.PlayerId, source), player, new Line(text, true, true));

    // Chaque message a son numéro : l'effacement d'un ancien ne doit pas retirer un plus récent.
    private static readonly Dictionary<(byte Player, string Source), int> Notices = new();
    private static int _lastNotice;

    /// <summary>Message vert de quelques secondes, au-dessus du pseudo sans le mod et en haut de l'écran avec le mod.</summary>
    public static void Notify(PlayerControl player, string text, string source, bool onScreen = true, float seconds = NoticeTime)
    {
        var key = (player.PlayerId, source);
        var line = new Line($"<color=#40FF40>{text}</color>", onScreen, true);
        if (Alerts.GetValueOrDefault(key) == line) return; // Déjà affiché : il disparaît à l'heure prévue.
        var number = ++_lastNotice;
        Notices[key] = number;
        Set(Alerts, key, player, line);
        Later.Run(seconds, () => { if (player != null && player.Data != null && Notices.GetValueOrDefault(key) == number) SetAlert(player, "", source); });
    }

    private static void Set<TKey>(Dictionary<TKey, Line> lines, TKey key, PlayerControl player, Line line) where TKey : notnull
    {
        var id = player.PlayerId;
        var old = lines.GetValueOrDefault(key);
        if (!GameState.AmHost || (line.Text == "" ? old == null : old == line)) return;
        var (above, screen) = (Of(id), Join(id, shown => shown.OnScreen));
        if (line.Text == "") lines.Remove(key);
        else lines[key] = line;

        var newScreen = Join(id, shown => shown.OnScreen);
        if (player.AmOwner)
        {
            Show(newScreen);
            return;
        }

        if (Of(id) != above) Chat.ModMessage.SendName(player, player, RoleDisplay.NameSeenBy(player, player));
        if (newScreen != screen) ModRpc.SendFromHost(ModRpc.Kind.Status, writer => writer.Write(newScreen), player.OwnerId);
    }

    public static void Show(string text) => _mine = text;

    [HarmonyPostfix, HarmonyPatch(typeof(ShipStatus), nameof(ShipStatus.Start))]
    private static void OnGameStart()
    {
        Lines.Clear();
        Alerts.Clear();
        _paused = _meetingSeen = _exileSeen = false;
        _closedAt = null;
        _mine = "";
    }

    // Avant l'annonce de la réunion : sinon, elle garderait la ligne dans les pseudos des joueurs sans le mod.
    // RpcStartMeeting ne peut pas être patché : le jeu ne passe pas par lui.
    [HarmonyPrefix, HarmonyPatch(typeof(PlayerControl), nameof(PlayerControl.StartMeeting))]
    private static void BeforeMeeting()
    {
        if (!GameState.AmHost) return;
        _paused = true;
        _meetingSeen = _exileSeen = false;
        _closedAt = null;
        foreach (var player in PlayerControl.AllPlayerControls)
        {
            if (player == null || player.Data == null || player.Data.Disconnected) continue;
            Set(player, "");
            foreach (var source in Alerts.Keys.Where(alert => alert.Player == player.PlayerId).Select(alert => alert.Source).ToList()) SetAlert(player, "", source);
        }
    }

    // Au cas où une réunion commencerait sans passer par l'annonce ci-dessus.
    [HarmonyPostfix, HarmonyPatch(typeof(MeetingHud), nameof(MeetingHud.Start))]
    private static void OnMeetingStart()
    {
        if (_paused || !GameState.AmHost) return;
        Plugin.Logger.LogWarning("Réunion sans annonce : lignes des pouvoirs retirées en retard");
        BeforeMeeting();
    }

    [HarmonyPostfix, HarmonyPatch(typeof(HudManager), nameof(HudManager.Update))]
    private static void Draw(HudManager __instance)
    {
        var visible = _mine != "" && GameState.InGame && MeetingHud.Instance == null;
        if (_label == null)
        {
            if (!visible || __instance.roomTracker == null || __instance.roomTracker.text == null || __instance.UICamera == null) return;
            _label = CreateLabel(__instance);
            _drawn = "";
        }

        if (_label.gameObject.activeSelf != visible) _label.gameObject.SetActive(visible);
        if (!visible || _drawn == _mine) return;
        _drawn = _mine; // Avant d'écrire : une erreur ne doit pas revenir à chaque image.
        InlineIcons.Write(_label, _mine);
    }

    // Au milieu, juste sous la barre des tâches, avec l'écriture du nom de la salle. En bas, le texte passait sur le ping.
    // On ne copie pas l'objet du jeu, qui peut porter le composant qui suit la salle.
    private static TextMeshPro CreateLabel(HudManager hud)
    {
        var model = hud.roomTracker.text;
        var item = new GameObject("EMR_StatusLine") { layer = model.gameObject.layer };
        item.transform.SetParent(model.transform.parent, false);
        item.transform.localScale = model.transform.localScale;
        var center = hud.UICamera.transform.position;
        item.transform.position = new Vector3(center.x, center.y + hud.UICamera.orthographicSize - FromTop, model.transform.position.z);

        var label = item.AddComponent<TextMeshPro>();
        label.font = model.font;
        label.fontSharedMaterial = model.fontSharedMaterial;
        label.fontSize = model.fontSize * 0.8f;
        label.enableWordWrapping = false;
        label.alignment = TextAlignmentOptions.Top;
        label.rectTransform.pivot = new Vector2(0.5f, 1f);
        label.rectTransform.sizeDelta = new Vector2(8f, 1f);
        return label;
    }
}
