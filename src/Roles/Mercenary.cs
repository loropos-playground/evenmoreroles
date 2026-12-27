using EvenMoreRoles.Settings;
using UnityEngine;

namespace EvenMoreRoles.Roles;

/// <summary>Mercenaire : il tue plus vite, mais dès son premier kill il doit retuer avant la fin d'un compte à rebours, ou mourir.</summary>
internal sealed class Mercenary : CustomRole
{
    private const float MaxBonus = 10f;
    private const float TimeWithFewPlayers = 50f;
    private const int FewPlayers = 5;
    private const float MinTimeToAct = 5f;
    private const float TimeAboveName = 15f; // Sans le mod, le texte ne reste pas au-dessus du pseudo.

    private readonly Setting _cooldown = Setting.Seconds("mercenary.kill-cooldown", "Kill cooldown", 17f, 1f, 60f, 0.5f);
    private readonly Setting _time = Setting.Seconds("mercenary.temps-retuer", "Temps pour retuer", 35f, 10f, 120f, 1f);

    private float? _left; // Null avant son premier kill.
    private float _lastTick;
    private float _nextExpulsion; // Il ne peut pas attendre dans un vent.

    public Mercenary()
    {
        Options.Add(_cooldown);
        Options.Add(_time);
    }

    public override string Id => "mercenary";
    public override string Name => "Mercenaire";
    public override string Blurb => "Tue vite, et ne t'arrête plus";

    public override string Description => "Il tue plus vite que les autres, mais dès son premier kill, un compte à rebours se lance et repart à chaque victime. " +
        "S'il arrive à zéro, le Mercenaire meurt. Il s'arrête pendant les réunions.";

    public override Team Team => Team.Impostor;
    public override float? KillCooldown => _cooldown.Value;
    public override bool ReplacesKill => true;

    public override void OnGameStart() => _left = null;

    // Il repart sans compte à rebours, jusqu'à son premier kill.
    public override void OnStolen() => _left = null;

    // Après la réunion, il repart de sa valeur de départ.
    public override void BeforeMeeting()
    {
        if (_left != null) _left = FullTime();
    }

    public override void OnKillClick(PlayerControl killer, PlayerControl target)
    {
        killer.RpcMurderPlayer(target, true);
        _left = FullTime() + Mathf.Min(MaxBonus, Mathf.Max(0f, _left ?? 0f) / 2f);
        _lastTick = Time.time;
    }

    // Jamais moins que son cooldown : il mourrait sans avoir pu tuer.
    private float FullTime()
    {
        var alive = 0;
        foreach (var player in PlayerControl.AllPlayerControls)
            if (KillPower.IsAlive(player)) alive++;
        var time = alive <= FewPlayers ? Mathf.Max(_time.Value, TimeWithFewPlayers) : _time.Value;
        return Mathf.Max(time, _cooldown.Value + MinTimeToAct);
    }

    public override void OnUpdate(PlayerControl player)
    {
        if (_left == null) return;
        var elapsed = Time.time - _lastTick;
        _lastTick = Time.time;
        if (elapsed <= 1f) _left -= elapsed; // Rien n'est appelé pendant une réunion : le premier écart est long.

        if (_left <= 0f && player.inVent)
        {
            if (Time.time < _nextExpulsion) return;
            _nextExpulsion = Time.time + 1f;
            KillPower.ExpelFromVent(player);
        }
        else if (_left <= 0f && !KillPower.IsInTransit(player))
        {
            _left = null;
            Plugin.Logger.LogInfo($"Mercenaire : temps écoulé pour {player.PlayerId}");
            KillPower.KillFromAfar(player.PlayerId, player);
            return;
        }

        var text = $"{InlineIcons.Timer}Retue avant {Mathf.Max(0, Mathf.CeilToInt(_left.Value))} s";
        StatusLine.Set(player, _left <= 10f ? $"<color=red>{text}</color>" : text, aboveName: _left <= TimeAboveName);
    }
}
