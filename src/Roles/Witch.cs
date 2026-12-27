using System.Collections.Generic;
using System.Linq;
using EvenMoreRoles.Chat;
using EvenMoreRoles.Settings;
using UnityEngine;

namespace EvenMoreRoles.Roles;

/// <summary>
/// Sorcière : un clic sur Kill marque un joueur, deux clics rapides le tuent. À la fin de la réunion suivante, les joueurs marqués meurent
/// si elle est encore en vie.
/// </summary>
internal sealed class Witch : CustomRole
{
    // Le second clic d'un joueur sans mod arrive après un aller-retour jusqu'à l'hôte.
    private const float DoubleClickTime = 0.7f;

    // Commence comme le rôle à côté d'un pseudo : RoleDisplay.WithoutRole la retire donc aussi.
    private const string Mark = " <size=70%><color=#B040FF>†</color></size>";

    private readonly Setting _perRound = Setting.OrInfinite("witch.marques-round", "Marques par round", 2f, 5f, 1f, "");
    private readonly Setting _cooldown = Setting.Seconds("witch.cooldown-marque", "Cooldown de la marque", 22.5f, 1f, 120f, 0.5f);
    private readonly Setting _public = Setting.Toggle("witch.joueurs-marques-visibles-tous-reunion", "Joueurs marqués visibles par tous en réunion", true);
    private readonly Setting _cancelled = Setting.Toggle("witch.marques-annulees-si-meurt-sans", "Marques annulées si elle meurt sans être éjectée", true);

    private readonly HashSet<byte> _marked = new();
    private int _markedThisRound;
    private byte? _clicked; // Premier clic, en attente d'un second.
    private int _click;
    private float _nextMark;
    private byte _witch;
    private bool _meetingPassed;
    private bool _diedBefore;

    public Witch()
    {
        Options.Add(_perRound);
        Options.Add(_cooldown);
        Options.Add(_public);
        Options.Add(_cancelled);
    }

    public override string Id => "witch";
    public override string Name => "Sorcière";
    public override string Blurb => "Marque des joueurs : ils mourront si tu survis à la réunion";

    public override string Description => "Un clic sur Kill marque un joueur, deux clics rapides le tuent. Les joueurs marqués l'apprennent à la réunion suivante. " +
        "Si la Sorcière est éjectée, ils sont sauvés. Sinon, ils meurent tous.";

    public override Team Team => Team.Impostor;
    public override bool ReplacesKill => true;

    private bool HasMarksLeft => !_perRound.Enabled || _markedThisRound < (int)_perRound.Value;

    public override void OnGameStart()
    {
        _marked.Clear();
        _clicked = null;
        _markedThisRound = 0;
        _nextMark = 0f;
        _meetingPassed = _diedBefore = false;
    }

    // ---------------------------------------------------------------- marques

    public override void OnKillClick(PlayerControl killer, PlayerControl target)
    {
        _witch = killer.PlayerId;
        // Sans marque restante, il n'y a rien à distinguer : un seul clic tue.
        if (_clicked == target.PlayerId || !HasMarksLeft)
        {
            _clicked = null;
            _click++;
            killer.RpcMurderPlayer(target, true);
            return;
        }

        KillPower.ReleaseButton(killer, target); // Pour permettre le second clic.
        if (Time.time < _nextMark) return;
        _clicked = target.PlayerId;
        var click = ++_click;
        Later.Run(DoubleClickTime, () =>
        {
            if (_click != click || _clicked == null) return;
            _clicked = null;
            if (KillPower.IsAlive(killer) && KillPower.IsAlive(target) && !StatusLine.IsPaused && MeetingHud.Instance == null) AddMark(killer, target);
        });
    }

    private void AddMark(PlayerControl witch, PlayerControl target)
    {
        if (!_marked.Add(target.PlayerId)) return;
        _markedThisRound++;
        _nextMark = Time.time + 1f; // Un clic peut partir avant que le cooldown n'arrive chez elle.
        Plugin.Logger.LogInfo($"Pouvoir : {Id} {witch.PlayerId} marque {target.PlayerId}");
        KillPower.RestartCooldown(witch, target, _cooldown.Value);
        if (!witch.AmOwner) ModMessage.SendName(witch, target, RoleDisplay.NameSeenBy(target, witch));
    }

    /// <summary>Le pseudo avec la croix, si celui qui regarde doit la voir. Seul l'hôte le sait.</summary>
    public static string WithMark(string name, byte playerId, byte viewerId) => IsShown(playerId, viewerId) ? name + Mark : name;

    /// <summary>Même chose sur l'écran du joueur local. Chez les autres joueurs, l'hôte a déjà mis la croix dans le texte.</summary>
    public static string KeepMark(string name, byte playerId, string shownText)
    {
        var isShown = GameState.AmHost
            ? PlayerControl.LocalPlayer != null && IsShown(playerId, PlayerControl.LocalPlayer.PlayerId)
            : shownText.Contains(Mark);
        return isShown ? name + Mark : name;
    }

    private static bool IsShown(byte playerId, byte viewerId) => GameState.InGame && CustomRoles.Get<Witch>() is { } role && role._marked.Contains(playerId)
        && (CustomRoles.Of(viewerId) == role || role._meetingPassed && role._public.Enabled);

    // ---------------------------------------------------------------- réunion

    public override void BeforeMeeting()
    {
        _clicked = null;
        _click++;
        _markedThisRound = 0;
        _diedBefore = !KillPower.IsAlive(CustomRoles.OwnerOf(this));
        if (_diedBefore && _cancelled.Enabled) _marked.Clear();
        _marked.RemoveWhere(id => VotePower.FindAlive(id) == null);
        if (_marked.Count == 0) return;

        _meetingPassed = true;
        var victims = _marked.ToList();
        ShowMarks(victims);
        Later.Run(RoleBriefing.Duration, () =>
        {
            var title = Highlight.Paint(Name, Team);
            var players = victims.Select(VotePower.FindAlive).Where(player => player != null).Select(player => player!).ToList();
            foreach (var player in players)
                ModMessage.SendPrivate(player, title, $"{Highlight.Bold("Tu es marqué")}. Si la Sorcière est encore en vie à la fin de cette réunion, tu meurs.");
            if (_public.Enabled && players.Count > 0)
                Later.Run(1f, () => ModMessage.SendPublic(title, $"Joueurs marqués : {string.Join(", ", players.Select(player => Highlight.Bold(ModMessage.PlainName(player))))}. " +
                    "Ils meurent à la fin de la réunion si la Sorcière est encore en vie."));
        });
    }

    public override void OnUpdate(PlayerControl player)
    {
        if (_meetingPassed) Finish(kill: true);
        KillPower.SetLabel(player, !HasMarksLeft ? "Tuer" : _perRound.Enabled ? $"Marquer ({(int)_perRound.Value - _markedThisRound})" : "Marquer");
    }

    // Éjectée ou tuée pendant la réunion, elle sauve toujours les joueurs marqués.
    public override void OnOwnerDied()
    {
        if (_meetingPassed) Finish(kill: _diedBefore && !_cancelled.Enabled);
        else if (_cancelled.Enabled) _marked.Clear();
    }

    private void Finish(bool kill)
    {
        _meetingPassed = false;
        var victims = _marked.ToList();
        _marked.Clear();
        ShowMarks(victims);
        Plugin.Logger.LogInfo($"Pouvoir : {Id}, {victims.Count} joueur(s) marqué(s) {(kill ? "tués" : "sauvés")}");
        if (!kill) return;
        foreach (var id in victims)
            if (VotePower.FindAlive(id) is { } victim) KillPower.KillWithoutBody(_witch, victim);
    }

    private void ShowMarks(List<byte> players)
    {
        foreach (var viewer in PlayerControl.AllPlayerControls)
            if (_public.Enabled || viewer != null && CustomRoles.Of(viewer.PlayerId) == this) RoleDisplay.Refresh(viewer, players);
    }
}
