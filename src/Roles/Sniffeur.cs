using System.Collections.Generic;
using EvenMoreRoles.Chat;
using EvenMoreRoles.Settings;
using UnityEngine;

namespace EvenMoreRoles.Roles;

/// <summary>
/// Sniffeur : au début de chaque réunion, il apprend en privé s'il a croisé un Imposteur de près pendant la manche.
/// Les premières secondes de chaque manche ne comptent pas, car tout le monde part du même endroit.
/// </summary>
internal sealed class Sniffeur : CustomRole
{

    private readonly Setting _distance = Setting.Count("sniffeur.distance", "Distance pour croiser un Imposteur (1 courte, 3 longue)", 3f, 1f, 3f);
    private readonly Setting _tellCount = Setting.Toggle("sniffeur.dire-aussi-combien-imposteurs-croises", "Dire aussi combien d'Imposteurs il a croisés");
    private readonly Setting _pause = Setting.Seconds("sniffeur.pause-sans-detection-debut-chaque", "Pause sans détection au début et après chaque réunion", 10f, 0f, 30f, 1f);

    private readonly HashSet<byte> _smelled = new();
    private float? _startsAt;

    public Sniffeur()
    {
        Options.Add(_distance);
        Options.Add(_tellCount);
        Options.Add(_pause);
    }

    public override string Id => "sniffeur";
    public override string Name => "Sniffeur";
    public override string Blurb => "Apprends en réunion si tu as croisé un Imposteur";

    public override string Description => "À chaque réunion, il apprend en privé s'il a croisé un Imposteur de près pendant la manche." +
        (_pause.Value > 1f ? $" Les {_pause.NumberText} premières secondes de chaque manche ne comptent pas." : "");

    public override Team Team => Team.Crewmate;

    public override void OnGameStart() => StartRound();

    public override void OnUpdate(PlayerControl player)
    {
        if (IntroCutscene.Instance != null) return;
        if (_startsAt == null)
        {
            _startsAt = Time.time + _pause.Value;
            PowerWait.Start(player, _pause.Value);
        }

        if (Time.time < _startsAt) return;

        var position = player.GetTruePosition();
        var distance = KillPower.DistanceOf(_distance);
        foreach (var other in PlayerControl.AllPlayerControls)
        {
            // Un Imposteur caché dans un vent n'est pas croisé.
            if (other == null || other.PlayerId == player.PlayerId || other.inVent || VotePower.FindAlive(other.PlayerId) == null) continue;
            if (!CustomRoles.IsImpostor(other.Data) || Vector2.Distance(position, other.GetTruePosition()) > distance) continue;
            // Ni à travers un mur, ni à travers une porte fermée.
            if (!PhysicsHelpers.AnythingBetween(position, other.GetTruePosition(), Constants.ShipAndObjectsMask, false)) _smelled.Add(other.PlayerId);
        }
    }

    public override void OnMeetingStart(PlayerControl player)
    {
        var count = _smelled.Count;
        StartRound();

        var text = count == 0 ? $"Tu n'as croisé {Highlight.Bold("aucun")} Imposteur pendant cette manche."
            : !_tellCount.Enabled ? $"Tu as croisé {Highlight.Bold("au moins un")} Imposteur pendant cette manche."
            : $"Tu as croisé {Highlight.Bold($"{count}")} Imposteur{(count > 1 ? "s" : "")} pendant cette manche.";
        Plugin.Logger.LogInfo($"Pouvoir : {Id} {player.PlayerId} a croisé {count} Imposteur(s)");
        Later.Run(RoleBriefing.Duration, () =>
        {
            if (player != null && player.Data != null && !player.Data.Disconnected)
                ModMessage.SendPrivate(player, Highlight.Paint(Name, Team), Highlight.PaintNames(text));
        });
    }

    private void StartRound()
    {
        _smelled.Clear();
        _startsAt = null;
    }
}
