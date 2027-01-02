using System.Collections.Generic;
using AmongUs.GameOptions;
using EvenMoreRoles.Settings;

namespace EvenMoreRoles.Roles;

/// <summary>
/// Balance : quand il lui reste peu de tâches, les Imposteurs voient une flèche vers elle. Quand elle les a toutes finies,
/// c'est elle qui voit des flèches vers eux.
/// </summary>
internal sealed class Snitch : CustomRole
{
    private readonly Setting _tasksLeft = Setting.Count("snitch.tasks-left", "Tâches restantes quand elle est repérée", 1f, 1f, 5f);
    private readonly Setting _neutrals = Setting.Toggle("snitch.fleches-aussi-vers-neutres", "Flèches aussi vers les Neutres");

    public Snitch()
    {
        Options.Add(_tasksLeft);
        Options.Add(_neutrals);
    }

    public override string Id => "snitch";
    public override string Name => "Balance";
    public override string Blurb => "Finis tes tâches pour trouver les Imposteurs";

    public override string Description => $"Quand la Balance {Progress()}, les Imposteurs voient une flèche qui pointe vers elle. " +
        $"Si elle termine sa dernière tâche, les Imposteurs gardent leur flèche et elle voit des flèches vers les Imposteurs{(_neutrals.Enabled ? " et les Neutres" : "")}.";

    private string Progress()
    {
        var options = GameOptionsManager.Instance.CurrentGameOptions;
        var total = options.GetInt(Int32OptionNames.NumCommonTasks) + options.GetInt(Int32OptionNames.NumLongTasks) + options.GetInt(Int32OptionNames.NumShortTasks);
        var done = total - (int)_tasksLeft.Value;
        return done > 0 ? $"finit {done} tâche{(done > 1 ? "s" : "")} sur {total}" : "a presque fini ses tâches";
    }

    public override Team Team => Team.Crewmate;

    public override void OnUpdate(PlayerControl player)
    {
        var (done, total) = TaskCount.All(player.Data);
        var left = total - done;
        if (total == 0 || left > (int)_tasksLeft.Value) return;

        var found = new List<string>();
        foreach (var other in PlayerControl.AllPlayerControls)
        {
            if (!KillPower.IsAlive(other) || other.PlayerId == player.PlayerId) continue;
            var team = CustomRoles.TeamOf(other.Data);
            if (team == Team.Impostor) StatusLine.SetAlert(other, $"{Name} {Arrow.To(other, player.GetTruePosition())}", Id);
            if (left > 0 || team != Team.Impostor && (team != Team.Neutral || !_neutrals.Enabled)) continue;
            found.Add(Arrow.To(player, other.GetTruePosition())); // Sans couleur : elle doit aller voir qui est au bout.
        }

        StatusLine.Set(player, string.Join("  ", found));
    }

    public override void OnOwnerDied()
    {
        foreach (var other in PlayerControl.AllPlayerControls)
            if (other != null && other.Data != null && !other.Data.Disconnected) StatusLine.SetAlert(other, "", Id);
    }
}
