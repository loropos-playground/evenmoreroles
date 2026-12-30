using EvenMoreRoles.Settings;
using UnityEngine;

namespace EvenMoreRoles.Roles;

/// <summary>Inhibiteur : il tue souvent, mais seulement pendant un sabotage et quelques secondes après sa réparation.</summary>
internal sealed class Inhibitor : CustomRole
{
    private readonly Setting _cooldown = Setting.Seconds("inhibitor.kill-cooldown", "Kill cooldown", 12.5f, 1f, 60f, 0.5f);
    private readonly Setting _after = Setting.Seconds("inhibitor.temps-tuer-reparation", "Temps pour tuer après la réparation", 3f, 0f, 10f, 1f);
    private readonly Setting _alwaysDown = Setting.Toggle("inhibitor.kill-cooldown-descend-aussi-hors", "Le kill cooldown descend aussi hors sabotage", true);

    private const string NoSabotage = "Il faut un sabotage pour tuer";
    private const string Refusal = "inhibitor.refus"; // À part de « Tu peux tuer ».

    private float _until;    // Fin du temps pour tuer.
    private bool _wasOpen;
    private float _left;     // Cooldown compté par l'hôte, s'il ne descend que pendant un sabotage.
    private float _lastTick;

    public Inhibitor()
    {
        Options.Add(_cooldown);
        Options.Add(_after);
        Options.Add(_alwaysDown);
    }

    public override string Id => "inhibitor";
    public override string Name => "Inhibiteur";
    public override string Blurb => "Tue souvent, mais seulement pendant un sabotage";

    public override string Description => "Il peut tuer bien plus souvent que les autres Imposteurs, mais seulement pendant un sabotage. " +
        "Le reste du temps, son Kill Button ne fait rien.";

    public override Team Team => Team.Impostor;
    public override float? KillCooldown => _cooldown.Value;
    public override bool ReplacesKill => true;

    public override void OnGameStart() => StartRound();

    // La réunion répare les sabotages et relance tous les cooldowns.
    public override void BeforeMeeting() => StartRound();

    private void StartRound()
    {
        _until = 0f;
        _wasOpen = false;
        _left = _cooldown.Value;
    }

    public override void OnKillClick(PlayerControl killer, PlayerControl target)
    {
        var isOpen = Sabotages.IsAnyActive() || Time.time < _until;
        if (!isOpen || !_alwaysDown.Enabled && _left > 0f)
        {
            Plugin.Logger.LogInfo($"Pouvoir : {Id} {killer.PlayerId}, kill refusé, {(isOpen ? $"encore {_left:0.0} s de cooldown" : "pas de sabotage")}");
            KillPower.ReleaseButton(killer, target); // Sans perdre son cooldown.
            if (!isOpen) StatusLine.Notify(killer, NoSabotage, Refusal);
            return;
        }

        _left = _cooldown.Value;
        killer.RpcMurderPlayer(target, true);
    }

    public override void OnUpdate(PlayerControl player)
    {
        var isSabotage = Sabotages.IsAnyActive();
        if (isSabotage) _until = Time.time + _after.Value;
        var isOpen = isSabotage || Time.time < _until;

        // Son jeu fait toujours descendre le cooldown : on lui rend ce qu'il lui restait vraiment.
        if (isOpen && !_wasOpen && !_alwaysDown.Enabled && _left > 0f) KillPower.RestartCooldown(player, player, _left);
        if (isOpen && !_wasOpen) StatusLine.SetAlert(player, "", Refusal);
        if (isOpen && _wasOpen) _left -= Time.time - _lastTick;
        _wasOpen = isOpen;
        _lastTick = Time.time;

        StatusLine.Set(player, !isOpen ? "" : isSabotage ? $"{InlineIcons.Sabotage}Tu peux tuer" : $"{InlineIcons.Sabotage}Tu peux tuer : {Mathf.CeilToInt(_until - Time.time)} s");
    }
}
