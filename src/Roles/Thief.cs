using System.Collections.Generic;
using AmongUs.GameOptions;
using EvenMoreRoles.Chat;
using EvenMoreRoles.Settings;

namespace EvenMoreRoles.Roles;

/// <summary>Voleur : son Kill Button vole le rôle d'un Imposteur ou d'un Neutre, qui meurt. Sur un Coéquipier, c'est le Voleur qui meurt.</summary>
internal sealed class Thief : FakeImpostor
{
    private const float ChangeDelay = 0.3f; // Après le message de la mort.

    private readonly Setting _cooldown = Setting.Seconds("thief.cooldown-vol", "Cooldown du vol", 22.5f, 1f, 60f, 0.5f);
    private readonly Setting _neutrals = Setting.Toggle("thief.peut-voler-neutre", "Peut voler un Neutre", true);
    private readonly Setting _firstRound = Setting.Toggle("thief.peut-voler-premier-round", "Peut voler dès le premier round");

    private bool _hasFired;

    public Thief()
    {
        Options.Add(_cooldown);
        Options.Add(_neutrals);
        Options.Add(_firstRound);
    }

    public override string Id => "thief";
    public override string Name => "Voleur";
    public override string Blurb => "Tue un Imposteur ou un Neutre pour voler son rôle";

    public override string Description => "Il tue un joueur pour lui voler son rôle. Si sa cible est Imposteur ou Neutre, elle meurt et il prend sa place. " +
        "Si c'est un Coéquipier, le Voleur meurt et sa cible survit. S'il ne vole personne, il perd.";

    public override Team Team => Team.Neutral;
    public override float? KillCooldown => _cooldown.Value;
    protected override bool CanUseButton => !_hasFired && (Round > 1 || _firstRound.Enabled);

    public override void OnGameStart()
    {
        base.OnGameStart();
        _hasFired = false;
    }

    public override void OnUpdate(PlayerControl player)
    {
        base.OnUpdate(player);
        if (CanUseButton) KillPower.SetLabel(player, "Voler");
    }

    public override void OnKillClick(PlayerControl killer, PlayerControl target)
    {
        if (!CanUseButton || killer.PlayerId == target.PlayerId)
        {
            KillPower.ReleaseButton(killer, target);
            return;
        }

        _hasFired = true;
        var team = CustomRoles.TeamOf(target.Data);
        var isGood = team == Team.Impostor || team == Team.Neutral && _neutrals.Enabled;
        Plugin.Logger.LogInfo($"Pouvoir : {Id} {killer.PlayerId} vise {target.PlayerId}, {(isGood ? "vol réussi" : "mauvaise cible")}");
        if (isGood) Steal(killer, target, team);
        else
        {
            KillPower.ReleaseButton(killer, target);
            KillPower.KillFromAfar(killer.PlayerId, killer);
        }
    }

    private void Steal(PlayerControl thief, PlayerControl target, Team team)
    {
        // Avant la mort, qui les effacerait.
        var stolen = CustomRoles.Of(target.PlayerId);
        var baseType = stolen?.BaseType ?? target.Data.Role.Role;
        var tasks = new List<byte>();
        if (stolen is Taskito && target.Data.Tasks != null)
            foreach (var task in target.Data.Tasks)
                if (!task.Complete) tasks.Add((byte)task.TypeId);

        GameEnd.Hold(2f); // Si la victime était le dernier Imposteur, le Voleur prend sa place : la partie continue.
        thief.RpcMurderPlayer(target, true);

        // Tout de suite : le rôle volé garde son état, sans voir la mort de son ancien joueur.
        CustomRoles.Transfer(target.PlayerId, thief.PlayerId);
        KillPower.SetLabel(thief, "");
        StatusLine.Set(thief, "");
        Later.Run(ChangeDelay, () =>
        {
            if (!KillPower.IsAlive(thief)) return;
            KillPower.SendOptions(thief);
            if (team == Team.Impostor) BecomeRealImpostor(thief, baseType);
            else TellTruth(thief);
            if (tasks.Count > 0) RoleTasks.Give(thief, tasks); // Le reste des tâches du Taskito.
            GameData.Instance.RecomputeTaskCounts();
        });
        Later.Run(ChangeDelay + 0.7f, () =>
        {
            if (!KillPower.IsAlive(thief)) return;
            if (thief.AmOwner) HudManager.Instance.SetHudActive(MeetingHud.Instance == null);
            RoleBriefing.AnnounceNewRole(thief);
            RoleDisplay.Refresh(thief);
            if (team != Team.Impostor) return;
            foreach (var viewer in PlayerControl.AllPlayerControls)
                if (KillPower.IsAlive(viewer) && viewer.PlayerId != thief.PlayerId && CustomRoles.TeamOf(viewer.Data) == Team.Impostor)
                    RoleDisplay.Refresh(viewer, new List<byte> { thief.PlayerId });
        });
    }
}
