using System.Linq;
using EvenMoreRoles.Features;
using EvenMoreRoles.Settings;
using UnityEngine;

namespace EvenMoreRoles.Roles;

/// <summary>
/// Contremaître : il choisit un joueur proche dans le menu du Métamorphe. Après un délai, ce joueur doit finir une de ses tâches courtes ou communes
/// avant la fin du temps, ou rejoindre une salle s'il n'en a plus. Sinon, il meurt. Une réunion annule l'ordre.
/// </summary>
internal sealed class Foreman : MenuRole
{
    private const float StayTime = 3f;
    private const float Margin = 0.5f; // L'hôte voit les autres joueurs avec un peu de retard.

    private readonly Setting _time = Setting.Seconds("deathtask.temps-finir-tache", "Temps pour finir la tâche", 40f, 10f, 120f, 1f);
    private readonly Setting _cooldown = Setting.Seconds("deathtask.cooldown-pouvoir", "Cooldown du pouvoir", 45f, 1f, 120f, 0.5f);
    private readonly Setting _delayMin = Setting.Seconds("deathtask.delay-min", "Délai minimum avant la tâche", 2f, 0f, 20f, 1f);
    private readonly Setting _delayMax = Setting.Seconds("deathtask.delay-max", "Délai maximum avant la tâche", 10f, 0f, 20f, 1f);
    private readonly Setting _distance = Setting.Count("deathtask.distance", "Distance pour désigner un joueur (1 courte, 3 longue)", 3f, 1f, 3f);

    private PlayerControl? _victim;
    private byte _foreman;
    private float _wait;
    private float _left;
    private float _lastTick;
    private float _stayed;
    private NetworkedPlayerInfo.TaskInfo? _task; // Null s'il doit rejoindre une salle.
    private string _order = "";
    private SystemTypes _room;

    public Foreman()
    {
        Options.Add(_time);
        Options.Add(_cooldown);
        Options.Add(_delayMin);
        Options.Add(_delayMax);
        Options.Add(_distance);
    }

    public override string Id => "deathtask";
    public override string Name => "Contremaître";
    public override string Blurb => "Impose une tâche à un joueur : s'il échoue, il meurt";

    public override string Description => "Avec le bouton du Métamorphe, il choisit un joueur proche de lui et l'oblige à finir une tâche courte ou commune tirée au hasard. " +
        "Si ce joueur ne finit pas à temps, il meurt. Une réunion annule l'ordre. Il ne se transforme jamais. En jeu, il tue normalement.";

    public override float? AbilityCooldown => _cooldown.Value;
    protected override string ButtonLabel => "Désigner";

    public override void OnGameStart()
    {
        base.OnGameStart();
        _victim = null;
    }

    // ---------------------------------------------------------------- choix de la victime

    protected override bool IsInReach(PlayerControl foreman, PlayerControl target) => DistanceTo(foreman, target) <= KillPower.DistanceOf(_distance);

    private static float DistanceTo(PlayerControl foreman, PlayerControl target) => Vector2.Distance(foreman.GetTruePosition(), target.GetTruePosition());

    protected override bool Choose(PlayerControl foreman, PlayerControl target)
    {
        if (_victim != null || !KillPower.IsAlive(target) || target.PlayerId == foreman.PlayerId || FirstDeathShield.IsProtected(target))
        {
            Plugin.Logger.LogInfo($"Contremaître : choix de {target.PlayerId} refusé, {(_victim != null ? "ordre déjà en cours" : "joueur mort, protégé ou lui-même")}");
            return false;
        }

        // Sans le mod, le menu montre tout le monde : c'est l'hôte qui refuse. Son cooldown ne repart pas.
        if (DistanceTo(foreman, target) > KillPower.DistanceOf(_distance) + Margin)
        {
            Plugin.Logger.LogInfo($"Contremaître : {target.PlayerId} est trop loin de {foreman.PlayerId}");
            StatusLine.Notify(foreman, "Trop loin", Id);
            return false;
        }

        _victim = target;
        _foreman = foreman.PlayerId;
        _wait = Random.Range(_delayMin.Value, Mathf.Max(_delayMin.Value, _delayMax.Value));
        _left = _time.Value;
        _lastTick = Time.time;
        _order = "";
        Plugin.Logger.LogInfo($"Contremaître : {_foreman} vise {target.PlayerId}, tâche dans {_wait:0.0} s");
        return true;
    }

    // ---------------------------------------------------------------- compte à rebours

    public override void OnUpdate(PlayerControl player)
    {
        base.OnUpdate(player);
        Tick();
        StatusLine.Set(player, _victim == null ? "" : $"{InlineIcons.Timer}{VotePower.ColorName(_victim)} : {Mathf.CeilToInt(_left)} s");
    }

    // La victime garde sa tâche même si le Contremaître meurt.
    public override void OnOwnerDied() => Tick();

    // Un report ou le bouton d'urgence sauve la victime.
    public override void BeforeMeeting()
    {
        base.BeforeMeeting();
        if (_victim != null) Stop("réunion");
    }

    private void Tick()
    {
        if (_victim == null) return;
        var elapsed = Time.time - _lastTick;
        _lastTick = Time.time;

        if (!KillPower.IsAlive(_victim))
        {
            Stop("morte ou partie");
            return;
        }

        if (_order == "")
        {
            _wait -= elapsed;
            if (_wait > 0f) return;
            PickOrder(_victim);
        }
        else _left -= elapsed;

        if (IsDone(_victim, elapsed))
        {
            Stop("sauvée");
            return;
        }

        if (_left <= 0f && !KillPower.IsInTransit(_victim))
        {
            var victim = _victim;
            Stop("temps écoulé");
            KillPower.KillFromAfar(_foreman, victim);
            return;
        }

        StatusLine.SetAlert(_victim, $"{_order} {ArrowTo(_victim)} {InlineIcons.Timer}{Mathf.Max(0, Mathf.CeilToInt(_left))} s", Id);
    }

    private void Stop(string reason)
    {
        Plugin.Logger.LogInfo($"Contremaître : fin pour {_victim?.PlayerId}, {reason}");
        if (_victim != null && _victim.Data != null && !_victim.Data.Disconnected) StatusLine.SetAlert(_victim, "", Id);
        _victim = null;
    }

    private void PickOrder(PlayerControl victim)
    {
        _stayed = 0f;
        _task = null;
        var ship = ShipStatus.Instance;
        if (CustomRoles.TeamOf(victim.Data) == Team.Crewmate && victim.Data.Tasks != null)
        {
            var left = new System.Collections.Generic.List<(NetworkedPlayerInfo.TaskInfo Info, NormalPlayerTask Task)>();
            foreach (var info in victim.Data.Tasks)
                if (!info.Complete && ship.GetTaskById(info.TypeId) is { Length: not NormalPlayerTask.TaskLength.Long } task) left.Add((info, task));

            if (left.Count > 0)
            {
                var (info, task) = left[Random.Range(0, left.Count)];
                _task = info;
                _room = task.StartAt;
                _order = $"{TranslationController.Instance.GetString(task.TaskType)} à {TranslationController.Instance.GetString(_room)}";
                return;
            }
        }

        var position = victim.GetTruePosition();
        var rooms = ship.AllRooms.Where(room => room != null && room.roomArea != null && room.RoomId is not (SystemTypes.Hallway or SystemTypes.Outside)
            && !room.roomArea.OverlapPoint(position)).ToList();
        _room = rooms[Random.Range(0, rooms.Count)].RoomId;
        _order = $"Reste {StayTime:0} s à {TranslationController.Instance.GetString(_room)}";
    }

    private bool IsDone(PlayerControl victim, float elapsed)
    {
        if (_task != null) return _task.Complete;
        var position = victim.GetTruePosition();
        var isInside = ShipStatus.Instance.AllRooms.Any(room => room != null && room.RoomId == _room && room.roomArea != null && room.roomArea.OverlapPoint(position));
        _stayed = isInside ? _stayed + elapsed : 0f;
        return _stayed >= StayTime;
    }

    private string ArrowTo(PlayerControl victim)
    {
        var room = ShipStatus.Instance.AllRooms.FirstOrDefault(room => room != null && room.RoomId == _room && room.roomArea != null);
        if (room == null || room.roomArea.OverlapPoint(victim.GetTruePosition())) return "•";
        return Arrow.To(victim, room.roomArea.bounds.center);
    }
}
