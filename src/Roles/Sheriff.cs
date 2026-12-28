using System.Linq;
using EvenMoreRoles.Chat;
using EvenMoreRoles.Settings;

namespace EvenMoreRoles.Roles;

/// <summary>Shérif : un Coéquipier qui peut tuer. Se tromper de cible le tue. Reporté à la V2 : hors de CustomRoles.All, son menu est dans PlannedRole.</summary>
internal sealed class Sheriff : CustomRole
{
    private readonly Setting _shots = Setting.Count("sheriff.kills-partie", "Kills par partie", 2f, 1f, 5f);
    private readonly Setting _cooldown = Setting.Seconds("sheriff.kill-cooldown", "Kill cooldown", 22.5f, 0f, 60f, 0.5f);
    private readonly Setting _firstRound = Setting.Count("sheriff.first-round", "Premier round où il peut tuer", 2f, 1f, 5f);
    private readonly Setting _neutrals = Setting.Toggle("sheriff.peut-tuer-neutres-sans-mourir", "Peut tuer les Neutres sans mourir", true);
    private readonly Setting _targetDies = Setting.Toggle("sheriff.cible-meurt-aussi-se-trompe", "La cible meurt aussi s'il se trompe", true);

    private int _given;
    private int _bullets;
    private int _round;
    private bool _roundStarted;

    public Sheriff()
    {
        Options.Add(_shots);
        Options.Add(_cooldown);
        Options.Add(_firstRound);
        Options.Add(_neutrals);
        Options.Add(_targetDies);
    }

    public override string Id => "sheriff";
    public override string Name => "Shérif";
    public override string Blurb => "Abats les Imposteurs, mais ne te trompe pas";

    public override string Description => "Son travail est d'abattre les coupables. Il gagne une balle par round. " +
        "Si sa cible est un Coéquipier, il meurt. Sans le mod, il tue en caressant son pet, sinon avec son bouton. Sa seule tâche ne compte pas.";

    public override Team Team => Team.Crewmate;
    public override float? KillCooldown => _cooldown.Value;
    public override bool SendsOptionsAtStart => false; // Il n'a pas le Kill Button du jeu.
    public override bool ReplacesKill => true;
    public override bool KillsWithPet => true;
    public override bool CanKillNow => _bullets > 0;
    public override bool HasTasks => false;

    public override void OnGameStart()
    {
        _given = _bullets = _round = 0;
        _roundStarted = false;
    }

    public override byte[] ChooseTasks(byte[] tasks) => RoleTasks.KeepOne(tasks);

    public override void OnMeetingStart(PlayerControl player)
    {
        _roundStarted = false;
        var next = _bullets + (NextRoundGivesBullet ? 1 : 0);
        var text = next == 0
            ? _given >= (int)_shots.Value ? "Tu n'as plus de balle." : "Tu n'auras pas encore de balle à la prochaine manche."
            : $"Tu auras {Highlight.Bold(next > 1 ? $"{next} balles" : "1 balle")} à la prochaine manche. Sans le mod, caresse ton pet pour tirer sur le joueur le plus proche. Si c'est un Coéquipier, tu meurs.";
        Later.Run(RoleBriefing.Duration, () =>
        {
            if (KillPower.IsAlive(player)) ModMessage.SendPrivate(player, Highlight.Paint(Name, Team), text);
        });
    }

    private bool NextRoundGivesBullet => _round + 1 >= (int)_firstRound.Value && _given < (int)_shots.Value;

    public override void OnUpdate(PlayerControl player)
    {
        if (!_roundStarted)
        {
            _roundStarted = true;
            var givesBullet = NextRoundGivesBullet;
            _round++;
            if (givesBullet)
            {
                _given++;
                _bullets++;
            }
        }

        if (_bullets > 0) KillPower.SetLabel(player, $"Tirer ({_bullets})");
    }

    public override void OnKillClick(PlayerControl killer, PlayerControl target)
    {
        if (_bullets == 0 || killer.PlayerId == target.PlayerId)
        {
            KillPower.ReleaseButton(killer, target);
            return;
        }

        _bullets--;
        var team = CustomRoles.TeamOf(target.Data);
        var isGood = team == Team.Impostor || team == Team.Neutral && _neutrals.Enabled;
        Plugin.Logger.LogInfo($"Shérif : {killer.PlayerId} tire sur {target.PlayerId}, {(isGood ? "bonne" : "mauvaise")} cible, reste {_bullets}");

        if (isGood || _targetDies.Enabled) killer.RpcMurderPlayer(target, true);
        else KillPower.ReleaseButton(killer, target);

        // Après l'animation du premier kill, qui déplace le tueur.
        if (!isGood) Later.Run(0.5f, () => { if (KillPower.IsAlive(killer)) KillPower.KillFromAfar(killer.PlayerId, killer); });
    }
}
