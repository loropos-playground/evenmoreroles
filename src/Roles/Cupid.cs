using System.Collections.Generic;
using System.Linq;
using EvenMoreRoles.Settings;
using UnityEngine;

namespace EvenMoreRoles.Roles;

/// <summary>
/// Cupidon : il unit deux joueurs en restant immobile près de chacun, et gagne avec ce couple, même mort. Les règles du couple sont dans <see cref="Couple"/>.
/// Sans couple en vie, il devient Coéquipier quand il reste peu de joueurs.
/// </summary>
internal sealed class Cupid : NeutralRole
{
    private readonly Setting _duration = Setting.Seconds("cupid.temps-immobile-choisir-amoureux", "Temps immobile pour choisir un amoureux", 3f, 1f, 10f, 0.5f);
    private readonly Setting _roundWait = Setting.Seconds("cupid.attente-debut-manche", "Attente au début de chaque manche", 10f, 0f, 60f, 1f);
    private readonly Setting _nextWait = Setting.Seconds("cupid.attente-entre-deux-choix", "Attente entre les deux choix", 3f, 0f, 60f, 1f);
    private readonly Setting _distance = Setting.Count("cupid.distance", "Distance pour choisir un amoureux (1 courte, 3 longue)", 1f, 1f, 3f);
    private readonly Setting _crewmateAt = Setting.Count("cupid.crewmate-at", "Sans couple, devient Coéquipier à ce nombre de joueurs (0 = jamais)", 5f, 0f, 10f);
    // Ces trois clés ont changé avec leur valeur de départ : la 0.44.0 a enregistré 0 chez l'hôte.
    private readonly Setting _tasks = Setting.Count("cupid.taches-recues-devient-coequipier", "Tâches reçues quand il devient Coéquipier", 5f, 0f, 5f);
    private readonly Setting _drawnInstead = Setting.Number("cupid.couple-hasard-avec-cupidon", "Couple tiré au hasard à la place de Cupidon", 30f, 0f, 100f, 5f, " %");
    private readonly Setting _drawnWithout = Setting.Number("cupid.couple-hasard-partie-sans-cupidon", "Couple tiré au hasard dans les parties sans Cupidon", 50f, 0f, 100f, 5f, " %");

    private readonly NearbyTarget _near = new();
    private byte? _first; // Le premier amoureux, en attendant le second. Lui ne le sait pas encore.
    private float _readyAt;
    private bool _isNewRound;
    private bool _isReadyShown;

    public Cupid()
    {
        Options.Add(_duration);
        Options.Add(_roundWait);
        Options.Add(_nextWait);
        Options.Add(_distance);
        Options.Add(_crewmateAt);
        Options.Add(_tasks);
        Options.Add(_drawnInstead);
        Options.Add(_drawnWithout);
    }

    public override string Id => "cupid";
    public override string Name => "Cupidon";
    public override string Blurb => "Unis deux joueurs et gagne avec eux";

    public override string Description => $"Il unit deux joueurs en restant immobile {_duration.InSeconds} près de chacun. Si un amoureux meurt, l'autre meurt aussi. " +
        "Le couple gagne avec Cupidon s'il est parmi les 3 derniers joueurs en vie, si un amoureux Neutre remplit son objectif, ou avec les Imposteurs s'ils le sont tous les deux. Cupidon gagne même mort.";

    /// <summary>Chances, sur 100, qu'un couple soit tiré au hasard au début de la partie.</summary>
    public float DrawChance(bool isInGame) => (isInGame ? _drawnInstead : _drawnWithout).Value;

    /// <summary>Vrai pour le joueur qu'il a choisi en premier, tant que le couple n'est pas formé.</summary>
    public bool IsFirstChoice(byte playerId) => _first == playerId;

    public override void OnGameStart()
    {
        _first = null;
        _isNewRound = true;
        _isReadyShown = false;
        _near.Reset();
    }

    public override void OnStolen(byte thief)
    {
        if (_first == thief) _first = null;
        _near.Reset();
        Couple.OnCupidStolen();
    }

    public override void BeforeMeeting()
    {
        _isNewRound = true;
        _near.Reset();
    }

    // Le camouflage a pu cacher ce message : s'il est prêt, il le relit.
    public override void OnCamouflageEnded() => _isReadyShown = false;

    public override void OnUpdate(PlayerControl player)
    {
        if (_isNewRound)
        {
            _isNewRound = false;
            Wait(_roundWait.Value);
            if (!Couple.WasFormed && !Couple.IsTogether) PowerWait.Start(player, _roundWait.Value); // Après son couple, il n'a plus de pouvoir à attendre.
        }

        if (GameEnd.IsSoloDecided || Couple.IsTorn || Couple.IsTogether) return;

        // Sans couple non plus : sinon, il lui suffirait d'attendre les 3 derniers joueurs pour en former un et gagner aussitôt.
        var alive = CountAlive();
        if (alive <= (int)_crewmateAt.Value)
        {
            _first = null;
            BecomeCrewmate(player, $"{alive} joueurs en vie, {(Couple.WasFormed ? "couple mort" : "pas de couple")}", (int)_tasks.Value);
            return;
        }

        if (Couple.WasFormed) return; // Un seul couple par partie.

        var first = _first is { } id ? VotePower.FindAlive(id) : null;
        if (first == null && _first != null)
        {
            _first = null; // Mort ou parti avant le second choix : il en choisit un autre.
            Wait(_nextWait.Value);
        }

        if (Time.time < _readyAt) return;
        if (!_isReadyShown) StatusLine.Notify(player, first == null ? "Prêt à choisir un amoureux" : "Prêt à choisir le deuxième amoureux", Id);
        _isReadyShown = true;
        if (player.inVent) return;

        var others = new List<PlayerControl>();
        foreach (var other in PlayerControl.AllPlayerControls)
            if (KillPower.IsAlive(other) && other.PlayerId != player.PlayerId && other.PlayerId != _first) others.Add(other);
        if (_near.Track(player, others, KillPower.DistanceOf(_distance), _duration.Value) is not { } chosen) return;

        Plugin.Logger.LogInfo($"{Time.time:0.0} s : pouvoir {Id}, {player.PlayerId} choisit {chosen.PlayerId}");
        if (first == null)
        {
            _first = chosen.PlayerId;
            Wait(_nextWait.Value);
            StatusLine.Notify(player, $"{VotePower.ColorName(chosen)} est ton premier amoureux", Id);
            RoleDisplay.Refresh(player, new List<byte> { chosen.PlayerId });
            return;
        }

        _first = null;
        Couple.Form(first, chosen);
        StatusLine.Notify(player, $"{VotePower.ColorName(first)} et {VotePower.ColorName(chosen)} sont en couple", Id);
        RoleDisplay.Refresh(player, new List<byte> { first.PlayerId, chosen.PlayerId });
    }

    private void Wait(float seconds)
    {
        _readyAt = Time.time + seconds;
        _isReadyShown = false;
        _near.Reset();
    }
}
