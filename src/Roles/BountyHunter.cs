using System.Collections.Generic;
using System.Linq;
using EvenMoreRoles.Settings;
using UnityEngine;

namespace EvenMoreRoles.Roles;

/// <summary>Chasseur de primes : sa cible change souvent. La tuer raccourcit son prochain Kill cooldown, tuer un autre joueur l'allonge.</summary>
internal sealed class BountyHunter : CustomRole
{
    private const float CloseDistance = 3f; // Le compte à rebours s'arrête quand il est aussi près.
    private const float ShownTime = 5f;     // Sans le mod, la ligne ne reste pas au-dessus de son pseudo.
    private const float KillDelay = 0.15f;  // Le nouveau cooldown doit arriver chez lui avant le kill.

    private readonly Setting _time = Setting.Seconds("bounty-hunter.temps-nouvelle-cible", "Temps avant une nouvelle cible", 25f, 10f, 120f, 1f);
    private readonly Setting _rightCooldown = Setting.Seconds("bounty-hunter.kill-cooldown-tue-cible", "Kill cooldown après avoir tué sa cible", 5f, 1f, 60f, 0.5f);
    private readonly Setting _wrongCooldown = Setting.Seconds("bounty-hunter.kill-cooldown-tue-autre-joueur", "Kill cooldown après avoir tué un autre joueur", 32.5f, 1f, 120f, 0.5f);
    private readonly Setting _arrow = Setting.Toggle("bounty-hunter.fleche-vers-cible", "Flèche vers sa cible", true);

    private byte? _target;
    private float _left;
    private float _lastTick;
    private float _shownUntil;
    private float? _cooldown; // Null pour celui de la partie.
    private bool _isKilling;
    private bool _justKilled;

    public BountyHunter()
    {
        Options.Add(_time);
        Options.Add(_rightCooldown);
        Options.Add(_wrongCooldown);
        Options.Add(_arrow);
    }

    public override string Id => "bounty-hunter";
    public override string Name => "Chasseur de primes";
    public override string Blurb => "Tue ta cible pour retuer presque aussitôt";

    public override string Description => $"Il reçoit une cible à abattre toutes les {_time.InSeconds}, dont lui seul voit le pseudo en violet. " +
        $"S'il tue sa cible, il peut retuer après {_rightCooldown.InSeconds}. S'il tue quelqu'un d'autre, il doit attendre {_wrongCooldown.InSeconds}.";

    public override Team Team => Team.Impostor;
    public override bool ReplacesKill => true;
    public override float? KillCooldown => _cooldown;
    public override byte? NamedTarget => _target;

    public override void OnGameStart()
    {
        _target = null;
        _cooldown = null;
        _isKilling = _justKilled = false;
        _shownUntil = 0f;
        _lastTick = 0f;
    }

    public override void OnKillClick(PlayerControl killer, PlayerControl target)
    {
        if (_isKilling) return;
        _isKilling = true;
        var isTarget = target.PlayerId == _target;
        _cooldown = isTarget ? _rightCooldown.Value : _wrongCooldown.Value;
        Plugin.Logger.LogInfo($"Pouvoir : {Id} {killer.PlayerId} tue {target.PlayerId}, {(isTarget ? "sa cible" : "pas sa cible")}");
        KillPower.SendOptions(killer);
        Later.Run(killer.AmOwner ? 0f : KillDelay, () =>
        {
            _isKilling = false;
            if (!KillPower.IsAlive(killer)) return;
            if (!KillPower.IsAlive(target) || StatusLine.IsPaused || MeetingHud.Instance != null)
            {
                KillPower.ReleaseButton(killer, target);
                return;
            }

            _justKilled = isTarget;
            killer.RpcMurderPlayer(target, true);
        });
    }

    // Après une réunion, le jeu relance le cooldown de la partie.
    public override void BeforeMeeting()
    {
        _lastTick = 0f;
        _left = _time.Value;
        if (_cooldown == null) return;
        _cooldown = null;
        if (CustomRoles.OwnerOf(this) is { } owner && KillPower.IsAlive(owner)) KillPower.SendOptions(owner);
    }

    public override void OnUpdate(PlayerControl player)
    {
        var elapsed = _lastTick == 0f ? 0f : Time.time - _lastTick;
        _lastTick = Time.time;

        var target = _target is { } id && id != player.PlayerId && !Couple.AreLovers(id, player.PlayerId) ? VotePower.FindAlive(id) : null; // Un Voleur peut avoir pris ce rôle.
        if (target != null && Distance(player, target) > CloseDistance) _left -= elapsed;
        if (target == null || _left <= 0f) target = PickTarget(player);
        if (target == null)
        {
            StatusLine.Set(player, "");
            return;
        }

        var arrow = _arrow.Enabled ? $" {Arrow.To(player, target.GetTruePosition())}" : "";
        StatusLine.Set(player, $"{InlineIcons.Target}Cible : {VotePower.ColorName(target)}{arrow} {Mathf.Max(0, Mathf.CeilToInt(_left))} s", aboveName: Time.time < _shownUntil);
    }

    private PlayerControl? PickTarget(PlayerControl player)
    {
        var alive = 0;
        var choices = new List<PlayerControl>();
        foreach (var other in PlayerControl.AllPlayerControls)
        {
            if (!KillPower.IsAlive(other)) continue;
            alive++;
            // Viser l'Agent double le trahirait.
            if (other.PlayerId != player.PlayerId && !Couple.AreLovers(other.PlayerId, player.PlayerId) && CustomRoles.TeamOf(other.Data) != Team.Impostor && !DoubleAgent.Fools(other.Data, player.Data)) choices.Add(other);
        }

        // Après une prime réussie, la suivante ne doit pas être offerte.
        if (_justKilled && alive > 4 && choices.Count > 2) choices = choices.OrderBy(other => Distance(player, other)).Skip(2).ToList();
        if (choices.Count > 1) choices.RemoveAll(other => other.PlayerId == _target);
        _justKilled = false;

        var before = _target;
        var target = choices.Count == 0 ? null : choices[Random.Range(0, choices.Count)];
        _target = target?.PlayerId;
        _left = _time.Value;
        if (_target == before) return target;

        _shownUntil = Time.time + ShownTime;
        Plugin.Logger.LogInfo($"Pouvoir : {Id} {player.PlayerId} vise {_target}");
        RoleDisplay.Refresh(player, new[] { before, _target }.OfType<byte>().ToList());
        return target;
    }

    private static float Distance(PlayerControl a, PlayerControl b) => Vector2.Distance(a.GetTruePosition(), b.GetTruePosition());
}
