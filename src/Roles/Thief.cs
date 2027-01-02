using System.Collections.Generic;
using EvenMoreRoles.Chat;
using EvenMoreRoles.Settings;

namespace EvenMoreRoles.Roles;

/// <summary>
/// Voleur : s'il tue un Imposteur, il devient Imposteur sans pouvoir. S'il tue un Neutre, il prend son rôle dans l'état où il est.
/// Sur un Coéquipier, c'est le Voleur qui meurt. Reporté à la V2 : hors de CustomRoles.All, son menu est dans PlannedRole.
/// </summary>
internal sealed class Thief : NeutralRole
{
    private const float ChangeDelay = 0.3f; // Après le message de la mort.

    private readonly Setting _cooldown = Setting.Seconds("thief.cooldown-vol", "Cooldown du vol", 22.5f, 1f, 60f, 0.5f);
    private readonly Setting _neutrals = Setting.Toggle("thief.peut-voler-neutre", "Peut voler un Neutre", true);

    private bool _hasFired;

    public Thief()
    {
        Options.Add(_cooldown);
        Options.Add(_neutrals);
    }

    public override string Id => "thief";
    public override string Name => "Voleur";
    public override string Blurb => "Tue un Imposteur ou un Neutre pour voler son rôle";

    public override string Description => "Il tue un joueur pour prendre sa place. S'il tue un Neutre, il vole son rôle. S'il tue un Imposteur, il devient Imposteur sans pouvoir. " +
        "Si c'est un Coéquipier, le Voleur meurt et sa cible survit. S'il ne vole personne, il perd. Sans le mod, il tue en caressant son pet, sinon avec son bouton.";

    public override float? KillCooldown => _cooldown.Value;
    public override bool SendsOptionsAtStart => false; // Il n'a pas le Kill Button du jeu.
    public override bool ReplacesKill => true;
    public override bool KillsWithPet => true;
    public override bool CanKillNow => !_hasFired;

    public override void OnGameStart() => _hasFired = false;

    public override void OnUpdate(PlayerControl player)
    {
        if (CanKillNow) KillPower.SetLabel(player, "Voler");
    }

    public override void OnKillClick(PlayerControl killer, PlayerControl target)
    {
        if (!CanKillNow || killer.PlayerId == target.PlayerId)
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
        var tasks = new List<byte>();
        if (stolen is Taskito && target.Data.Tasks != null)
            foreach (var task in target.Data.Tasks)
                if (!task.Complete) tasks.Add((byte)task.TypeId);

        GameEnd.Hold(2f); // Si la victime était le dernier Imposteur, le Voleur prend sa place : la partie continue.
        thief.RpcMurderPlayer(target, true);

        // Tout de suite : le rôle volé garde son état, sans voir la mort de son ancien joueur. Un rôle Imposteur n'est pas repris :
        // sans le mod, le Voleur n'aurait pas ses boutons.
        if (team == Team.Neutral) CustomRoles.Transfer(target.PlayerId, thief.PlayerId);
        else CustomRoles.Remove(thief.PlayerId);
        KillPower.SetLabel(thief, "");
        StatusLine.Set(thief, "");
        Later.Run(ChangeDelay, () =>
        {
            if (!KillPower.IsAlive(thief)) return;
            KillPower.SendOptions(thief);
            if (team == Team.Impostor) CustomRoles.Convert(thief);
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
