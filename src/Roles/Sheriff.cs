using System.Linq;
using EvenMoreRoles.Chat;
using EvenMoreRoles.Settings;

namespace EvenMoreRoles.Roles;

/// <summary>Shérif : un Coéquipier qui peut tuer. Se tromper de cible le tue.</summary>
internal sealed class Sheriff : FakeImpostor
{
    private readonly Setting _shots = Setting.Count("sheriff.kills-partie", "Kills par partie", 2f, 1f, 5f);
    private readonly Setting _cooldown = Setting.Seconds("sheriff.kill-cooldown", "Kill cooldown", 22.5f, 0f, 60f, 0.5f);
    private readonly Setting _firstRound = Setting.Count("sheriff.first-round", "Premier round où il peut tuer", 2f, 2f, 5f);
    private readonly Setting _neutrals = Setting.Toggle("sheriff.peut-tuer-neutres-sans-mourir", "Peut tuer les Neutres sans mourir", true);
    private readonly Setting _targetDies = Setting.Toggle("sheriff.cible-meurt-aussi-se-trompe", "La cible meurt aussi s'il se trompe", true);

    private int _given;
    private int _bullets;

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
        "Si sa cible est un Coéquipier, il meurt. Il ne peut utiliser ni les vents, ni les sabotages. Sa seule tâche ne compte pas.";

    public override Team Team => Team.Crewmate;
    public override float? KillCooldown => _cooldown.Value;
    protected override bool CanUseButton => _bullets > 0;

    public override void OnGameStart()
    {
        base.OnGameStart();
        _given = _bullets = 0;
    }

    // Une liste vide bloque le jeu sans mod sur un écran noir au début : il garde une tâche, courte si possible.
    public override byte[] ChooseTasks(byte[] tasks)
    {
        if (tasks.Length <= 1) return tasks;
        var fast = tasks.Where(id => ShipStatus.Instance.GetTaskById(id) is { Length: NormalPlayerTask.TaskLength.Short }).ToList();
        return new[] { fast.Count > 0 ? fast[0] : tasks[0] };
    }

    public override void OnMeetingStart(PlayerControl player)
    {
        base.OnMeetingStart(player);
        var next = _bullets + (NextRoundGivesBullet ? 1 : 0);
        var text = next == 0
            ? _given >= (int)_shots.Value ? "Tu n'as plus de balle." : "Tu n'auras pas encore de balle à la prochaine manche."
            : $"Tu auras {Highlight.Bold(next > 1 ? $"{next} balles" : "1 balle")} à la prochaine manche. Si ta cible est un Coéquipier, tu meurs.";
        Later.Run(RoleBriefing.Duration, () =>
        {
            if (KillPower.IsAlive(player)) ModMessage.SendPrivate(player, Highlight.Paint(Name, Team), text);
        });
    }

    private bool NextRoundGivesBullet => Round + 1 >= (int)_firstRound.Value && _given < (int)_shots.Value;

    // Le numéro du round vient de changer.
    protected override void OnNewRound()
    {
        if (Round < (int)_firstRound.Value || _given >= (int)_shots.Value) return;
        _given++;
        _bullets++;
    }

    public override void OnUpdate(PlayerControl player)
    {
        base.OnUpdate(player);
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
        else if (_bullets == 0) Later.Run(1f, () => { if (KillPower.IsAlive(killer) && _bullets == 0) TellTruth(killer); });
    }
}
