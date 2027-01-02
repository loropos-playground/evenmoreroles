using System.Collections.Generic;
using System.Linq;
using EvenMoreRoles.Chat;
using EvenMoreRoles.Settings;
using UnityEngine;

namespace EvenMoreRoles.Roles;

/// <summary>
/// Journaliste : il note tout seul les duos qu'il voit arrêtés devant une même tâche. À chaque réunion,
/// un de ces duos est révélé à tous. Un même duo peut être noté de nouveau à une autre manche. Il ne peut pas lire ses notes. Un Imposteur qui fait semblant est noté comme les autres.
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

    private readonly Setting _wait = Setting.Seconds("journalist.attente-debut-partie", "Attente au début de la partie", 10f, 0f, 30f, 1f);

    private readonly HashSet<(byte, byte)> _known = new(); // Cette manche.
    private readonly List<string> _notes = new();          // Cette manche.
    private readonly Dictionary<byte, (Vector2 Position, float Since)> _still = new();
    private float? _startsAt; // Au début de la partie seulement : après une réunion, il note tout de suite.

    public Journalist()
    {
        Options.Add(_perRound);
        Options.Add(_revealed);
        Options.Add(_distance);
        Options.Add(_wait);
    }

    public override string Id => "journalist";
    public override string Name => "Journaliste";
    public override string Blurb => "Croise des duos sur une même tâche, la table l'apprendra";

    public override string Description => $"Il note automatiquement {(_perRound.Value > 1f ? $"jusqu'à {(int)_perRound.Value} duos" : "un duo")} par manche, quand il les croise sur une même tâche. " +
        $"À chaque réunion, {(_revealed.Value > 1f && _perRound.Value > 1f ? _revealed.Value >= _perRound.Value ? $"les {(int)_perRound.Value} duos sont révélés" : $"{(int)_revealed.Value} de ces duos sont révélés" : _perRound.Value > 1f ? "un de ces duos est révélé" : "ce duo est révélé")} à toute la table." +
        (_wait.Value > 1f ? $" Les {_wait.NumberText} premières secondes de la partie ne comptent pas." : "");

    public override Team Team => Team.Crewmate;

    public override void OnGameStart()
    {
        _known.Clear();
        _notes.Clear();
        _still.Clear();
        _startsAt = null;
    }

    public override void OnUpdate(PlayerControl player)
    {
        if (_startsAt == null)
        {
            _startsAt = Time.time + _wait.Value;
            PowerWait.Start(player, _wait.Value);
        }

        if (Time.time < _startsAt) return;
        if (_notes.Count >= (int)_perRound.Value) return;

        var seen = new List<PlayerControl>();
        foreach (var other in PlayerControl.AllPlayerControls)
            if (IsStill(other) && other.PlayerId != player.PlayerId && Sees(player, other)) seen.Add(other);
        if (seen.Count < 2) return;

        seen.Sort((a, b) => a.PlayerId.CompareTo(b.PlayerId));
        for (var i = 0; i < seen.Count; i++)
            for (var j = i + 1; j < seen.Count; j++)
            {
                if (_notes.Count >= (int)_perRound.Value || _known.Contains((seen[i].PlayerId, seen[j].PlayerId)) || SharedTask(seen[i], seen[j]) is not { } task) continue;
                _known.Add((seen[i].PlayerId, seen[j].PlayerId));
                _notes.Add($"{Highlight.Bold(ModMessage.PlainName(seen[i]))} et {Highlight.Bold(ModMessage.PlainName(seen[j]))} devant la tâche {Highlight.Bold(task)}");
                Plugin.Logger.LogInfo($"Pouvoir : {Id} {player.PlayerId} note {seen[i].PlayerId} et {seen[j].PlayerId} devant {task}");
            }
    }

    /// <summary>
    /// La tâche du poste le plus proche où ces deux joueurs sont arrêtés, dans la langue de l'hôte, ou rien.
    /// Un poste peut servir à plusieurs tâches : on ne sait pas laquelle est faite, donc toutes sont citées.
    /// </summary>
    private static string? SharedTask(PlayerControl a, PlayerControl b)
    {
        string? task = null;
        var nearest = float.MaxValue;
        foreach (var console in ShipStatus.Instance.AllConsoles)
        {
            if (console == null || console.TaskTypes == null) continue;
            Vector2 place = console.transform.position;
            var (first, second) = (Vector2.Distance(a.GetTruePosition(), place), Vector2.Distance(b.GetTruePosition(), place));
            if (Mathf.Max(first, second) > console.UsableDistance || first + second >= nearest) continue;
            var names = console.TaskTypes.Where(type => !Sabotages.Contains(type)).Select(type => TranslationController.Instance.GetString(type)).Distinct().ToList();
            if (names.Count == 0) continue;
            nearest = first + second;
            task = string.Join(" ou ", names);
        }

        return task;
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
        _known.Clear();
        _still.Clear();
        _startsAt = 0f;
        var title = Highlight.Paint(Name, Team);
        if (notes.Count == 0) return;
        Later.Run(RoleBriefing.Duration, () => ModMessage.SendPublic(title,
            string.Join(" ", notes.Take((int)_revealed.Value).Select(duo => $"J'ai croisé {duo} pendant ce round."))));
    }
}
