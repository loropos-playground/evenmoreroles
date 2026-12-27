using System.Collections.Generic;
using System.Linq;
using EvenMoreRoles.Chat;
using EvenMoreRoles.Settings;
using UnityEngine;

namespace EvenMoreRoles.Roles;

/// <summary>
/// Journaliste : il note tout seul les duos qu'il voit arrêtés devant une même tâche. À chaque réunion, il relit ses notes en privé,
/// et un de ces duos est révélé à tous. Un Imposteur qui fait semblant est noté comme les autres.
/// </summary>
internal sealed class Journalist : CustomRole
{
    // Plus longues que celles d'un kill : il doit voir les deux joueurs, pas les toucher.
    private static readonly float[] Distances = { 1.5f, 3f, 5f };

    private const float StillTime = 1f; // Un joueur qui passe devant une tâche n'est pas dessus.

    // Réparer un sabotage n'est pas une quête.
    private static readonly HashSet<TaskTypes> Sabotages = new()
    {
        TaskTypes.FixLights, TaskTypes.FixComms, TaskTypes.RestoreOxy, TaskTypes.ResetReactor, TaskTypes.ResetSeismic, TaskTypes.StopCharles, TaskTypes.MushroomMixupSabotage
    };

    private readonly Setting _perRound = Setting.Count("journalist.duos-notes-manche-maximum", "Duos notés par manche, au maximum", 3f, 1f, 3f);
    private readonly Setting _distance = Setting.Count("journalist.distance", "Distance pour croiser un duo (1 courte, 3 longue)", 3f, 1f, 3f);
    private readonly Setting _revealed = Setting.Count("journalist.duos-reveles-reunion", "Duos révélés par réunion", 1f, 1f, 3f);

    private readonly HashSet<(byte, byte)> _known = new(); // Toute la partie.
    private readonly List<string> _notes = new();          // Cette manche.
    private readonly Dictionary<byte, (Vector2 Position, float Since)> _still = new();

    public Journalist()
    {
        Options.Add(_perRound);
        Options.Add(_revealed);
        Options.Add(_distance);
    }

    public override string Id => "journalist";
    public override string Name => "Journaliste";
    public override string Blurb => "Croise des duos sur une même tâche, la table en apprendra un";

    public override string Description => "Il note automatiquement les duos qu'il croise sur une même tâche. " +
        "À chaque réunion, un de ces duos est révélé à toute la table.";

    public override Team Team => Team.Crewmate;

    public override void OnGameStart()
    {
        _known.Clear();
        _notes.Clear();
        _still.Clear();
    }

    public override void OnUpdate(PlayerControl player)
    {
        if (_notes.Count >= (int)_perRound.Value) return;

        var seen = new List<PlayerControl>();
        foreach (var other in PlayerControl.AllPlayerControls)
            if (IsStill(other) && other.PlayerId != player.PlayerId && Sees(player, other)) seen.Add(other);
        if (seen.Count < 2) return;

        foreach (var console in ShipStatus.Instance.AllConsoles)
        {
            if (console == null || console.TaskTypes == null || console.TaskTypes.Length == 0 || console.TaskTypes.All(Sabotages.Contains)) continue;
            Vector2 place = console.transform.position;
            var duo = seen.Where(other => Vector2.Distance(other.GetTruePosition(), place) <= console.UsableDistance).OrderBy(other => other.PlayerId).ToList();
            for (var i = 0; i < duo.Count; i++)
                for (var j = i + 1; j < duo.Count; j++)
                    if (_notes.Count < (int)_perRound.Value && _known.Add((duo[i].PlayerId, duo[j].PlayerId)))
                    {
                        _notes.Add($"{Highlight.Bold(ModMessage.PlainName(duo[i]))} et {Highlight.Bold(ModMessage.PlainName(duo[j]))} à la quête « {TaskName(console, duo[i], duo[j])} »");
                        Plugin.Logger.LogInfo($"Pouvoir : {Id} {player.PlayerId} note {duo[i].PlayerId} et {duo[j].PlayerId}");
                    }
        }
    }

    // Une même console peut servir à plusieurs quêtes : celle que l'un des deux a dans sa liste d'abord.
    private static string TaskName(Console console, params PlayerControl[] players)
    {
        var name = console.TaskTypes[0];
        foreach (var type in console.TaskTypes)
            if (players.Any(player => HasTask(player, type)))
            {
                name = type;
                break;
            }

        return TranslationController.Instance.GetString(name);
    }

    private static bool HasTask(PlayerControl player, TaskTypes type)
    {
        if (player.Data.Tasks == null) return false;
        foreach (var info in player.Data.Tasks)
        {
            var task = ShipStatus.Instance.GetTaskById(info.TypeId);
            if (task != null && task.TaskType == type) return true;
        }

        return false;
    }

    private bool IsStill(PlayerControl player)
    {
        if (!KillPower.IsAlive(player) || player.inVent) return false;
        var position = player.GetTruePosition();
        if (!_still.TryGetValue(player.PlayerId, out var last) || Vector2.Distance(position, last.Position) > 0.1f)
        {
            _still[player.PlayerId] = (position, Time.time);
            return false;
        }

        return Time.time - last.Since >= StillTime;
    }

    private bool Sees(PlayerControl viewer, PlayerControl other)
    {
        var from = viewer.GetTruePosition();
        var to = other.GetTruePosition();
        return Vector2.Distance(from, to) <= Distances[(int)_distance.Value - 1] && !PhysicsHelpers.AnythingBetween(from, to, Constants.ShipAndObjectsMask, false);
    }

    public override void OnMeetingStart(PlayerControl player)
    {
        var notes = _notes.OrderBy(_ => Random.value).ToList();
        _notes.Clear();
        _still.Clear();
        var title = Highlight.Paint(Name, Team);
        Later.Run(RoleBriefing.Duration, () =>
        {
            if (player != null && player.Data != null && !player.Data.Disconnected)
                ModMessage.SendPrivate(player, title, notes.Count == 0 ? "Tu n'as croisé aucun duo pendant ce round." : $"Dans ton carnet pendant ce round : {string.Join(", ", notes)}.");
        });
        if (notes.Count == 0) return;
        Later.Run(RoleBriefing.Duration + 1f, () => ModMessage.SendPublic(title,
            string.Join(" ", notes.Take((int)_revealed.Value).Select(duo => $"J'ai croisé {duo} pendant ce round."))));
    }
}
