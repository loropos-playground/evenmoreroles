using System.Collections.Generic;
using System.Linq;
using EvenMoreRoles.Settings;
using UnityEngine;

namespace EvenMoreRoles.Roles;

/// <summary>Vampire : son Kill Button mord. La victime n'est pas prévenue et meurt plus tard, même si une réunion commence avant.</summary>
internal sealed class Vampire : CustomRole
{
    private readonly Setting _delay = Setting.Seconds("vampire.temps-mort", "Temps avant la mort", 4f, 1f, 120f, 1f);
    private readonly Setting _cooldown = Setting.Seconds("vampire.cooldown-morsure", "Cooldown de la morsure", 23.5f, 1f, 120f, 0.5f);

    private readonly Dictionary<byte, float> _bitten = new(); // Victime, et heure de sa mort.
    private byte _vampire;
    private float _nextBite;

    public Vampire()
    {
        Options.Add(_delay);
        Options.Add(_cooldown);
    }

    public override string Id => "vampire";
    public override string Name => "Vampire";
    public override string Blurb => "Mords un joueur, il mourra un peu plus tard";

    public override string Description => "Il mord un joueur, qui continue de jouer sans rien remarquer, puis meurt un peu plus tard. " +
        "Le Vampire a le temps de s'éloigner avant que le corps tombe.";

    public override Team Team => Team.Impostor;
    public override float? KillCooldown => _cooldown.Value;
    public override bool ReplacesKill => true;

    public override void OnGameStart()
    {
        _bitten.Clear();
        _nextBite = 0f;
    }

    public override void OnKillClick(PlayerControl killer, PlayerControl target)
    {
        // Un second clic peut partir avant que le cooldown n'arrive chez lui.
        if (Time.time < _nextBite || _bitten.ContainsKey(target.PlayerId))
        {
            KillPower.ReleaseButton(killer, target);
            return;
        }

        _vampire = killer.PlayerId;
        _nextBite = Time.time + Mathf.Min(1f, _cooldown.Value);
        _bitten[target.PlayerId] = Time.time + _delay.Value;
        KillPower.RestartCooldown(killer, target, _cooldown.Value);
        Later.Run(_delay.Value, () => Finish(target));
        Plugin.Logger.LogInfo($"Vampire : {killer.PlayerId} mord {target.PlayerId}");
    }

    private void Finish(PlayerControl victim)
    {
        if (victim == null || !_bitten.ContainsKey(victim.PlayerId)) return;
        if (KillPower.IsAlive(victim) && KillPower.IsInTransit(victim))
        {
            Later.Run(0.25f, () => Finish(victim));
            return;
        }

        _bitten.Remove(victim.PlayerId);
        if (KillPower.IsAlive(victim)) KillPower.KillFromAfar(_vampire, victim);
    }

    public override void BeforeMeeting()
    {
        var victims = _bitten.Keys.ToList();
        _bitten.Clear();
        foreach (var id in victims)
            if (VotePower.FindAlive(id) is { } victim) KillPower.KillFromAfar(_vampire, victim);
    }

    public override void OnUpdate(PlayerControl player)
    {
        KillPower.SetLabel(player, "Mordre");
        StatusLine.Set(player, _bitten.Count == 0 ? "" : $"Morsure : {Mathf.Max(1, Mathf.CeilToInt(_bitten.Values.Min() - Time.time))} s");
    }
}
