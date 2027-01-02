using System.Collections.Generic;
using System.Linq;
using EvenMoreRoles.Chat;
using EvenMoreRoles.Settings;
using UnityEngine;

namespace EvenMoreRoles.Roles;

/// <summary>
/// Sorcière : un clic sur Kill marque un joueur, deux clics rapides le tuent. Avec le mod, elle a un bouton pour chacun (MarkButton).
/// À la fin de la réunion suivante, les joueurs marqués meurent si elle est encore en vie.
/// </summary>
internal sealed class Witch : CustomRole
{
    // Le second clic d'un joueur sans mod arrive après un aller-retour jusqu'à l'hôte.
    private const float DoubleClickTime = 0.7f;
    private const float CountdownTime = 5f; // Temps d'affichage du cooldown de la marque après un essai trop tôt.

    private readonly Setting _perRound = Setting.OrInfinite("witch.marques-round", "Marques par round", 2f, 5f, 1f, "");
    private readonly Setting _cooldown = Setting.Seconds("witch.cooldown-marque", "Cooldown de la marque", 22.5f, 1f, 120f, 0.5f);
    private readonly Setting _public = Setting.Toggle("witch.joueurs-marques-visibles-tous-reunion", "Joueurs marqués visibles par tous en réunion", true);
    private readonly Setting _cancelled = Setting.Toggle("witch.marques-annulees-si-meurt-sans", "Marques annulées si elle meurt sans être éjectée", true);

    private readonly HashSet<byte> _marked = new();
    private int _markedThisRound;
    private byte? _clicked; // Premier clic, en attente d'un second.
    private int _click;
    private float _markReadyAt;
    private float _countdownUntil;
    private byte _witch;
    private bool _meetingPassed;
    private bool _diedBefore;
    private (float ReadyAt, int Marked)? _sent; // Ce que sait son bouton Marquer.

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

    public override string Description => "Avec le mod, elle a un bouton pour marquer et un pour tuer. Sans le mod, un clic sur Kill marque un joueur, deux clics rapides le tuent. " +
        $"La marque a un cooldown de {_cooldown.InSeconds}. " +
        "Une croix violette apparaît à côté du pseudo des joueurs marqués. " +
        (_public.Enabled ? "Tous les joueurs apprennent qui est marqué à la réunion suivante. " : "Les joueurs marqués l'apprennent à la réunion suivante. ") +
        "Si la Sorcière est éjectée, ils sont sauvés. Sinon, ils meurent tous.";

    public override Team Team => Team.Impostor;
    public override bool ReplacesKill => true;

    private bool HasMarksLeft => !_perRound.Enabled || _markedThisRound < (int)_perRound.Value;

    public override void OnGameStart()
    {
        _marked.Clear();
        _clicked = null;
        _markedThisRound = 0;
        _markReadyAt = _countdownUntil = 0f;
        _meetingPassed = _diedBefore = false;
        _sent = null;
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
            _countdownUntil = 0f;
            _markReadyAt = Time.time + _cooldown.Value; // Un vrai kill lance aussi le cooldown de la marque.
            killer.RpcMurderPlayer(target, true);
            return;
        }

        KillPower.ReleaseButton(killer, target); // Pour permettre le second clic. Son kill cooldown ne bouge pas.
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
        if (Time.time < _markReadyAt)
        {
            // Son Kill Button reste prêt : rien d'autre ne lui dit que la marque ne l'est pas. Même si elle vise un joueur déjà marqué.
            Plugin.Logger.LogInfo($"{Time.time:0.0} s : pouvoir {Id}, marque refusée, prête dans {_markReadyAt - Time.time:0.0} s");
            _countdownUntil = Time.time + CountdownTime;
            ShowCountdown(witch);
            return;
        }

        if (_marked.Contains(target.PlayerId)) return;
        _marked.Add(target.PlayerId);
        _markedThisRound++;
        _markReadyAt = Time.time + _cooldown.Value;
        Plugin.Logger.LogInfo($"Pouvoir : {Id} {witch.PlayerId} marque {target.PlayerId}");
        if (!witch.AmOwner) ModMessage.SendName(witch, target, RoleDisplay.NameSeenBy(target, witch));
    }

    // Le compte à rebours avance chaque seconde, puis disparaît.
    private void ShowCountdown(PlayerControl witch)
    {
        var left = Mathf.CeilToInt(_markReadyAt - Time.time);
        StatusLine.Set(witch, left > 0 && Time.time < _countdownUntil ? $"<color=#40FF40>Marque prête dans {left} s</color>" : "");
    }

    /// <summary>Vrai si celui qui regarde doit voir une croix après le pseudo de ce joueur.</summary>
    public bool ShowsMark(byte playerId, byte viewerId) =>
        _marked.Contains(playerId) && (CustomRoles.Of(viewerId) == this || _meetingPassed && _public.Enabled);

    // ---------------------------------------------------------------- réunion

    public override void BeforeMeeting()
    {
        _clicked = null;
        _click++;
        _markedThisRound = 0;
        _markReadyAt = _countdownUntil = 0f;
        _diedBefore = !KillPower.IsAlive(CustomRoles.OwnerOf(this));
        if (_diedBefore && _cancelled.Enabled) _marked.Clear();
        _marked.RemoveWhere(id => VotePower.FindAlive(id) == null);
        if (_marked.Count == 0) return;

        _meetingPassed = true;
        var victims = _marked.ToList();
        var when = _diedBefore ? "à la fin de cette réunion" : "à la fin de cette réunion si la Sorcière est encore en vie";
        ShowMarks(victims);
        Later.Run(RoleBriefing.Duration, () =>
        {
            var title = Highlight.Paint(Name, Team);
            var players = victims.Select(VotePower.FindAlive).Where(player => player != null).Select(player => player!).ToList();
            foreach (var player in players)
                ModMessage.SendPrivate(player, title, $"{Highlight.Bold("Tu es marqué")}. Tu meurs {when}.");
            if (_public.Enabled && players.Count > 0)
                Later.Run(1f, () => ModMessage.SendPublic(title, $"Joueurs marqués : {string.Join(", ", players.Select(player => Highlight.Bold(ModMessage.PlainName(player))))}. Ils meurent {when}."));
        });
    }

    public override void OnUpdate(PlayerControl player)
    {
        if (_meetingPassed) Finish(kill: true);
        ShowCountdown(player);
        KillPower.SetLabel(player, !HasMarksLeft ? KillPower.NormalLabel : _perRound.Enabled ? $"Marquer ({(int)_perRound.Value - _markedThisRound})" : "Marquer");
        if (_sent == (_markReadyAt, _marked.Count)) return;
        _sent = (_markReadyAt, _marked.Count);
        MarkButton.Send(player, Mathf.Max(0f, _markReadyAt - Time.time), _cooldown.Value, _marked);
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
