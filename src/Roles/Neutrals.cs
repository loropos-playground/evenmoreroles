using System.Collections.Generic;
using System.Linq;
using EvenMoreRoles.Chat;
using EvenMoreRoles.Settings;
using HarmonyLib;
using UnityEngine;

namespace EvenMoreRoles.Roles;

/// <summary>Un Neutre joue pour lui. Pour le jeu, il est Coéquipier : GameEnd corrige l'écran de fin. Ses tâches ne servent qu'à faire semblant.</summary>
internal abstract class NeutralRole : CustomRole
{
    public override Team Team => Team.Neutral;
    public override bool HasTasks => false;
}

/// <summary>Bouffon : il gagne seul s'il est éjecté à la suite d'un vote.</summary>
[HarmonyPatch]
internal sealed class Jester : NeutralRole
{
    private readonly Setting _canReport = Setting.Toggle("jester.peut-signaler-corps", "Peut signaler un corps", true);
    private readonly Setting _canCall = Setting.Toggle("jester.peut-utiliser-bouton-urgence", "Peut utiliser le bouton d'urgence", true);

    public Jester()
    {
        Options.Add(_canReport);
        Options.Add(_canCall);
    }

    public override string Id => "jester";
    public override string Name => "Bouffon";
    public override string Blurb => "Fais-toi éjecter par un vote";
    public override string Description => "Son seul but est de se faire éjecter. Il doit paraître suspect sans que cela se voie trop. S'il est éjecté à la suite d'un vote, il gagne seul.";

    public override void OnEjection(PlayerControl owner, NetworkedPlayerInfo exiled, bool byJudge)
    {
        if (exiled.PlayerId == owner.PlayerId && !byJudge) GameEnd.WinAlone(this);
    }

    public override void OnUpdate(PlayerControl player) => StatusLine.Set(player, "Fais-toi éjecter", aboveName: false);

    [HarmonyPrefix, HarmonyPatch(typeof(PlayerControl), nameof(PlayerControl.ReportDeadBody))]
    private static bool OnReport(PlayerControl __instance, NetworkedPlayerInfo target)
    {
        if (!GameState.AmHost || !GameState.InGame || CustomRoles.Of(__instance.PlayerId) is not Jester role) return true;
        return (target == null ? role._canCall : role._canReport).Enabled; // Sans corps, c'est le bouton d'urgence.
    }
}

/// <summary>Taskito : il a plus de tâches que les autres, et gagne seul s'il les finit toutes en vie.</summary>
internal sealed class Taskito : NeutralRole
{
    private readonly Setting _extra = Setting.Count("taskito.taches-plus-celles-coequipiers", "Tâches en plus de celles des Coéquipiers", 3f, 1f, 10f);
    private readonly Setting _long = Setting.Count("taskito.dont-taches-longues", "Dont tâches longues", 1f, 0f, 3f);

    public Taskito()
    {
        Options.Add(_extra);
        Options.Add(_long);
    }

    public override string Id => "taskito";
    public override string Name => "Taskito";
    public override string Blurb => "Finis toutes tes tâches en vie";
    public override string Description => "Il a plus de tâches que les autres. S'il les finit toutes en restant en vie, il gagne seul.";

    public override byte[] ChooseTasks(byte[] tasks)
    {
        var longCount = Mathf.Min((int)_long.Value, (int)_extra.Value);
        var chosen = tasks.Concat(RoleTasks.Pick(ShipStatus.Instance.LongTasks, longCount, tasks)).ToList();
        // S'il manque des tâches longues sur la carte, des courtes les remplacent.
        chosen.AddRange(RoleTasks.Pick(RoleTasks.FastTasks(), tasks.Length + (int)_extra.Value - chosen.Count, chosen));
        return chosen.ToArray();
    }

    public override void OnUpdate(PlayerControl player)
    {
        var (done, total) = TaskCount.All(player.Data);
        StatusLine.Set(player, $"{done}/{total}", aboveName: false); // Sans le mod, sa liste de tâches le dit déjà.
        if (total > 0 && done >= total) GameEnd.WinAlone(this);
    }
}

/// <summary>Pyromane : il huile un joueur en restant près de lui. Il gagne seul quand tous les joueurs vivants sont huilés.</summary>
internal sealed class Arsonist : NeutralRole
{
    private const float ShownTime = 3f;

    private readonly Setting _duration = Setting.Seconds("arsonist.duree-huiler-joueur", "Durée pour huiler un joueur", 3f, 0f, 5f, 1f);
    private readonly Setting _cooldown = Setting.Seconds("arsonist.cooldown-huilage", "Cooldown de l'huilage", 10f, 0f, 60f, 0.5f);
    private readonly Setting _distance = Setting.Count("arsonist.distance", "Distance pour huiler un joueur (1 courte, 3 longue)", 1f, 1f, 3f);

    private readonly HashSet<byte> _oiled = new();
    private byte? _target;
    private float _started;
    private float _nextAt;
    private float _shownUntil;
    private bool _isMeeting;

    public Arsonist()
    {
        Options.Add(_duration);
        Options.Add(_cooldown);
        Options.Add(_distance);
    }

    public override string Id => "arsonist";
    public override string Name => "Pyromane";
    public override string Blurb => "Reste près des joueurs pour les huiler tous";
    public override string Description => "Il doit huiler tous les joueurs vivants en restant près d'eux quelques secondes. Quand le dernier est huilé, il gagne seul.";

    public override void OnGameStart()
    {
        _oiled.Clear();
        _target = null;
        _nextAt = _shownUntil = 0f;
        _isMeeting = false;
    }

    public bool ShowsMark(byte playerId, byte viewerId) => _isMeeting && _oiled.Contains(playerId) && CustomRoles.Of(viewerId) == this;

    // Les marques se voient seulement en réunion.
    public override void BeforeMeeting()
    {
        _target = null;
        _isMeeting = true;
        RoleDisplay.Refresh(CustomRoles.OwnerOf(this), _oiled.ToList());
    }

    public override void OnOwnerDied() => HideMarks();

    private void HideMarks()
    {
        if (!_isMeeting) return;
        _isMeeting = false;
        _nextAt = Time.time + _cooldown.Value;
        RoleDisplay.Refresh(CustomRoles.OwnerOf(this), _oiled.ToList());
    }

    public override void OnUpdate(PlayerControl player)
    {
        HideMarks();
        var others = new List<PlayerControl>();
        foreach (var other in PlayerControl.AllPlayerControls)
            if (KillPower.IsAlive(other) && other.PlayerId != player.PlayerId) others.Add(other);

        if (Time.time >= _nextAt && !player.inVent) Oil(player, others);
        var done = others.Count(other => _oiled.Contains(other.PlayerId));
        var score = $"{done}/{others.Count}";
        var target = _target is { } id ? VotePower.FindAlive(id) : null;
        var progress = target == null ? "" : $"{VotePower.ColorName(target)} : {Mathf.CeilToInt(Mathf.Max(0f, _started + _duration.Value - Time.time))} s";
        StatusLine.Set(player, progress == "" ? $"{InlineIcons.Oil}Huilés : {score}" : $"{InlineIcons.Timer}{progress}\n{InlineIcons.Oil}Huilés : {score}", aboveName: progress != "" || Time.time < _shownUntil);
        if (others.Count > 0 && done == others.Count) GameEnd.WinAlone(this);
    }

    private void Oil(PlayerControl player, List<PlayerControl> others)
    {
        var position = player.GetTruePosition();
        var reach = KillPower.DistanceOf(_distance);
        bool IsClose(PlayerControl other) => !other.inVent && Vector2.Distance(position, other.GetTruePosition()) <= reach
            && !PhysicsHelpers.AnythingBetween(position, other.GetTruePosition(), Constants.ShipAndObjectsMask, false);

        var target = _target is { } id ? VotePower.FindAlive(id) : null;
        if (target == null || !IsClose(target))
        {
            target = others.Where(other => !_oiled.Contains(other.PlayerId) && IsClose(other)).OrderBy(other => Vector2.Distance(position, other.GetTruePosition())).FirstOrDefault();
            _target = target?.PlayerId;
            _started = Time.time;
        }

        if (target == null || Time.time < _started + _duration.Value) return;
        _oiled.Add(target.PlayerId);
        _target = null;
        _nextAt = Time.time + _cooldown.Value;
        _shownUntil = Time.time + ShownTime;
        Plugin.Logger.LogInfo($"Pouvoir : {Id} {player.PlayerId} huile {target.PlayerId}");
    }
}

/// <summary>Hitman : il gagne seul si sa cible est éjectée pendant qu'il est en vie. Sinon, il finit par devenir Coéquipier.</summary>
internal sealed class Hitman : NeutralRole
{
    private readonly Setting _crewmateAt = Setting.Count("hitman.crewmate-at", "Devient Coéquipier à ce nombre de joueurs (0 = jamais)", 4f, 0f, 10f);
    private readonly Setting _tasks = Setting.Count("hitman.taches-recues-quand-devient-coequipier", "Tâches reçues quand il devient Coéquipier", 0f, 0f, 5f);

    private byte? _target;

    public Hitman()
    {
        Options.Add(_crewmateAt);
        Options.Add(_tasks);
    }

    public override string Id => "hitman";
    public override string Name => "Hitman";
    public override string Blurb => "Fais éjecter ta cible";
    public override string Description => "Il reçoit une cible, un Coéquipier dont lui seul voit le pseudo en violet. Si elle est éjectée en réunion pendant qu'il est en vie, il gagne seul.";

    public override void OnGameStart() => _target = null;

    public override byte? NamedTarget => _target;

    public override void OnMeetingStart(PlayerControl player)
    {
        var target = _target is { } id ? VotePower.FindAlive(id) : null;
        if (target == null) return;
        Later.Run(RoleBriefing.Duration, () =>
        {
            if (KillPower.IsAlive(player) && KillPower.IsAlive(target))
                ModMessage.SendPrivate(player, Highlight.Paint(Name, Team), $"Ta cible est {Highlight.Bold(ModMessage.PlainName(target))}. Fais-la éjecter.");
        });
    }

    public override void OnEjection(PlayerControl owner, NetworkedPlayerInfo exiled, bool byJudge)
    {
        if (exiled.PlayerId == _target && KillPower.IsAlive(owner)) GameEnd.WinAlone(this);
    }

    public override void OnUpdate(PlayerControl player)
    {
        if (GameEnd.IsSoloDecided) return;
        if (_target == null || _target == player.PlayerId) PickTarget(player); // Le Voleur peut avoir pris le rôle qui le visait.
        var target = _target is { } id ? VotePower.FindAlive(id) : null;

        var alive = 0;
        foreach (var other in PlayerControl.AllPlayerControls)
            if (KillPower.IsAlive(other)) alive++;
        if (target == null || alive <= (int)_crewmateAt.Value)
        {
            BecomeCrewmate(player);
            return;
        }

        StatusLine.Set(player, $"{InlineIcons.Contract}Cible : {VotePower.ColorName(target)}", aboveName: false);
    }

    private void PickTarget(PlayerControl player)
    {
        var choices = new List<PlayerControl>();
        foreach (var other in PlayerControl.AllPlayerControls)
            if (KillPower.IsAlive(other) && other.PlayerId != player.PlayerId && CustomRoles.TeamOf(other.Data) == Team.Crewmate) choices.Add(other);
        if (choices.Count == 0) return;
        _target = choices[Random.Range(0, choices.Count)].PlayerId;
        Plugin.Logger.LogInfo($"Pouvoir : {Id} {player.PlayerId} vise {_target}");
        RoleDisplay.Refresh(player);
    }

    private void BecomeCrewmate(PlayerControl player)
    {
        Plugin.Logger.LogInfo($"Pouvoir : {Id} {player.PlayerId} devient Coéquipier");
        _target = null;
        StatusLine.Set(player, "");
        CustomRoles.Remove(player.PlayerId);
        // Sans tâche à recevoir, il garde sa fausse liste : une liste vide peut bloquer un jeu sans mod.
        if (_tasks.Value > 0f) RoleTasks.Give(player, RoleTasks.Pick(RoleTasks.FastTasks(), (int)_tasks.Value, new byte[0]));
        else RoleTasks.Ignore(player.PlayerId);
        GameData.Instance.RecomputeTaskCounts();
        RoleBriefing.AnnounceNewRole(player, _tasks.Value > 0f ? "" : "\nTes tâches ne comptent pas.");
        RoleDisplay.Refresh(player);
    }
}
