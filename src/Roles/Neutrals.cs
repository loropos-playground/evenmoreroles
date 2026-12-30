using System.Collections.Generic;
using System.Linq;
using EvenMoreRoles.Chat;
using EvenMoreRoles.Settings;
using HarmonyLib;
using UnityEngine;

namespace EvenMoreRoles.Roles;

/// <summary>Un Neutre joue pour lui. Pour le jeu, il est Coéquipier : GameEnd corrige l'écran de fin. Il n'a pas de tâches, sauf le Taskito.</summary>
internal abstract class NeutralRole : CustomRole
{
    public override Team Team => Team.Neutral;
    public override bool HasTasks => false;
    public override byte[] ChooseTasks(byte[] tasks) => RoleTasks.KeepOne(tasks); // Retirée après l'écran de début.

    protected static int CountAlive()
    {
        var alive = 0;
        foreach (var player in PlayerControl.AllPlayerControls)
            if (KillPower.IsAlive(player)) alive++;
        return alive;
    }

    /// <summary>Il perd son rôle et joue avec les Coéquipiers. Lui seul est prévenu.</summary>
    protected void BecomeCrewmate(PlayerControl player, string reason, int tasks)
    {
        Plugin.Logger.LogInfo($"Pouvoir : {Id} {player.PlayerId} devient Coéquipier, {reason}");
        StatusLine.Set(player, "");
        CustomRoles.Remove(player.PlayerId);
        // Sans tâche à recevoir, sa liste reste vide.
        if (tasks > 0) RoleTasks.Give(player, RoleTasks.Pick(RoleTasks.FastTasks(), tasks, new byte[0]));
        else RoleTasks.Ignore(player.PlayerId);
        GameData.Instance.RecomputeTaskCounts();
        RoleBriefing.AnnounceNewRole(player, tasks > 0 ? "" : "\nTu n'as pas de tâches.");
        RoleDisplay.Refresh(player);
    }
}

/// <summary>Bouffon : il gagne seul s'il est éjecté à la suite d'un vote. Quand il reste peu de joueurs, il devient Coéquipier.</summary>
[HarmonyPatch]
internal sealed class Jester : NeutralRole
{
    private readonly Setting _canReport = Setting.Toggle("jester.peut-signaler-corps", "Peut signaler un corps", true);
    private readonly Setting _canCall = Setting.Toggle("jester.peut-utiliser-bouton-urgence", "Peut utiliser le bouton d'urgence", true);
    private readonly Setting _crewmateAt = Setting.Count("jester.crewmate-at", "Devient Coéquipier à ce nombre de joueurs (0 = jamais)", 4f, 0f, 10f);
    private readonly Setting _tasks = Setting.Count("jester.taches-recues-quand-devient-coequipier", "Tâches reçues quand il devient Coéquipier", 0f, 0f, 5f);

    public Jester()
    {
        Options.Add(_canReport);
        Options.Add(_canCall);
        Options.Add(_crewmateAt);
        Options.Add(_tasks);
    }

    public override string Id => "jester";
    public override string Name => "Bouffon";
    public override string Blurb => "Fais-toi éjecter par un vote";
    public override string Description => "Son seul but est de se faire éjecter. Il doit paraître suspect sans que cela se voie trop. S'il est éjecté à la suite d'un vote, il gagne seul." +
        (_crewmateAt.Value > 0f ? $" À {(int)_crewmateAt.Value} joueurs en vie ou moins, il devient Coéquipier." : "");

    // Jamais pendant une réunion : un joueur mort pendant celle-ci ne change rien avant sa fin.
    public override void OnUpdate(PlayerControl player)
    {
        var alive = CountAlive();
        if (!GameEnd.IsSoloDecided && alive <= (int)_crewmateAt.Value) BecomeCrewmate(player, $"{alive} joueurs en vie", (int)_tasks.Value);
    }

    public override void OnEjection(PlayerControl owner, NetworkedPlayerInfo exiled, bool byJudge)
    {
        if (exiled.PlayerId == owner.PlayerId && !byJudge) GameEnd.WinAlone(this);
    }

    /// <summary>Son vote contre lui-même s'affiche, mais ne compte pas.</summary>
    public override int VoteWeight(PlayerControl voter, byte target) => target == voter.PlayerId ? 0 : 1;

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
    private readonly Setting _long = Setting.Count("taskito.dont-taches-longues", "Dont tâches longues", 0f, 0f, 3f);

    private int _done;
    private int _doneBefore;

    public Taskito()
    {
        Options.Add(_extra);
        Options.Add(_long);
    }

    public override string Id => "taskito";
    public override string Name => "Taskito";
    public override string Blurb => "Finis toutes tes tâches en vie";
    public override string Description => "Il a plus de tâches que les autres, mais courtes. S'il les finit toutes en restant en vie, il gagne seul.";

    public override void OnGameStart() => _doneBefore = 0;

    // Le Voleur reçoit les tâches qui restaient : le compte continue.
    public override void OnStolen(byte thief) => _doneBefore = _done;

    public override byte[] ChooseTasks(byte[] tasks)
    {
        var ship = ShipStatus.Instance;
        var total = tasks.Length + (int)_extra.Value;
        var chosen = RoleTasks.Pick(ship.LongTasks, Mathf.Min((int)_long.Value, total), new byte[0]).ToList();
        chosen.AddRange(RoleTasks.Pick(ship.ShortTasks, total - chosen.Count, chosen));
        // S'il manque des tâches courtes sur la carte, des communes les remplacent.
        chosen.AddRange(RoleTasks.Pick(ship.CommonTasks, total - chosen.Count, chosen));
        return chosen.ToArray();
    }

    public override void OnUpdate(PlayerControl player)
    {
        var (done, total) = TaskCount.All(player.Data);
        _done = _doneBefore + done;
        if (total > 0 && done >= total) GameEnd.WinAlone(this);
    }
}

/// <summary>Pyromane : il huile un joueur en restant immobile près de lui, ou en votant pour lui. Il gagne seul quand tous les joueurs vivants sont huilés.</summary>
internal sealed class Arsonist : NeutralRole
{
    private const int WarnedFrom = 3; // Joueurs huilés encore vivants.
    private const float StillDistance = 0.1f; // La position reçue d'un autre joueur tremble un peu.

    private readonly Setting _duration = Setting.Seconds("arsonist.duree-huiler-joueur", "Durée pour huiler un joueur", 3f, 0f, 5f, 1f);
    private readonly Setting _cooldown = Setting.Seconds("arsonist.cooldown-huilage", "Cooldown de l'huilage", 10f, 0f, 60f, 0.5f);
    private readonly Setting _distance = Setting.Count("arsonist.distance", "Distance pour huiler un joueur (1 courte, 3 longue)", 1f, 1f, 3f);

    private readonly HashSet<byte> _oiled = new();
    private byte? _target;
    private float _started;
    private float _nextAt;
    private Vector2 _place; // Où il se trouvait au début de l'huilage.
    private bool _isTableWarned;
    private bool _isNewRound; // Le cooldown repart en entier quand les joueurs peuvent bouger, au début de la partie comme après une réunion.
    private bool _isReadyShown;

    public Arsonist()
    {
        Options.Add(_duration);
        Options.Add(_cooldown);
        Options.Add(_distance);
    }

    public override string Id => "arsonist";
    public override string Name => "Pyromane";
    public override string Blurb => "Reste immobile près des joueurs pour les huiler tous";
    public override string Description => "Il doit huiler tous les joueurs vivants en restant immobile près d'eux quelques secondes, ou en votant contre eux. Leur pseudo devient violet pour lui seul. Quand le dernier joueur est huilé, il gagne seul.";

    public override void OnGameStart()
    {
        _oiled.Clear();
        _target = null;
        _isReadyShown = _isTableWarned = false;
        _isNewRound = true;
    }

    public override void OnStolen(byte thief)
    {
        _oiled.Remove(thief);
        _target = null;
        WaitCooldown();
    }

    /// <summary>Lui seul voit les joueurs huilés, avec leur pseudo en violet.</summary>
    public bool IsOiledFor(byte playerId, byte viewerId) => _oiled.Contains(playerId) && CustomRoles.Of(viewerId) == this;

    public override void BeforeMeeting()
    {
        _target = null;
        _isNewRound = true;
    }

    /// <summary>
    /// La table apprend qui est huilé dès qu'assez de joueurs huilés sont encore vivants. Les morts ne comptent pas.
    /// Ensuite, le rappel revient à chaque réunion tant qu'il est en vie, même si tous les joueurs huilés sont morts.
    /// S'il s'est huilé lui-même, il est dans la liste : son absence le trahirait.
    /// </summary>
    public override void OnMeetingStart(PlayerControl player)
    {
        var alive = 0;
        var oiled = new List<string>();
        foreach (var data in GameData.Instance.AllPlayers)
        {
            if (data != null && VotePower.FindAlive(data.PlayerId) is { } other)
            {
                alive++;
                if (_oiled.Contains(data.PlayerId)) oiled.Add(Highlight.Bold(ModMessage.PlainName(other)));
            }
        }

        if (!_isTableWarned && oiled.Count < WarnedFrom) return;
        _isTableWarned = true;
        Plugin.Logger.LogInfo($"Pouvoir : {Id} {player.PlayerId}, la table est prévenue : {oiled.Count} vivant(s) huilé(s) sur {alive}");
        var players = oiled.Count > 1 ? "joueurs vivants" : "joueur vivant";
        var text = oiled.Count == 0
            ? $"Le Pyromane est toujours en vie. Pour l'instant, aucun des {Highlight.Bold($"{alive}")} joueurs vivants n'est huilé."
            : $"Un Pyromane a huilé {Highlight.Bold($"{oiled.Count}")} {players} sur {Highlight.Bold($"{alive}")} : {string.Join(", ", oiled)}.";
        Later.Run(RoleBriefing.Duration, () => ModMessage.SendPublic(Highlight.Paint(Name, Team), $"{text} Il gagne si tous les joueurs vivants sont huilés."));
    }

    // Son vote huile aussi, et compte comme un vrai vote. Il peut se huiler lui-même, mais cela ne compte pas pour gagner.
    public override bool UsesVote(PlayerControl voter, PlayerControl target)
    {
        if (!_oiled.Add(target.PlayerId)) return false;
        Plugin.Logger.LogInfo($"{Time.time:0.0} s : pouvoir {Id}, {voter.PlayerId} huile {target.PlayerId} par son vote");
        ModMessage.SendPrivate(voter, Highlight.Paint(Name, Team), target.PlayerId == voter.PlayerId
            ? "Tu t'es huilé toi-même. Cela ne compte pas pour gagner."
            : $"{Highlight.Bold(ModMessage.PlainName(target))} est huilé, et ton vote compte.");
        RoleDisplay.Refresh(voter, new List<byte> { target.PlayerId });
        return false;
    }

    public override void OnUpdate(PlayerControl player)
    {
        if (_isNewRound)
        {
            _isNewRound = false;
            WaitCooldown();
            Plugin.Logger.LogInfo($"{Time.time:0.0} s : pouvoir {Id}, cooldown de {_cooldown.Value:0.#} s au début de la manche");
        }

        var others = new List<PlayerControl>();
        foreach (var other in PlayerControl.AllPlayerControls)
            if (KillPower.IsAlive(other) && other.PlayerId != player.PlayerId) others.Add(other);

        if (Time.time >= _nextAt)
        {
            if (!_isReadyShown && others.Exists(other => !_oiled.Contains(other.PlayerId))) StatusLine.Notify(player, "Prêt à huiler un joueur", Id);
            _isReadyShown = true;
            if (!player.inVent) Oil(player, others);
        }

        // Rien d'autre à l'écran : le pseudo en violet suffit à dire qui est huilé.
        if (others.Count > 0 && others.All(other => _oiled.Contains(other.PlayerId))) GameEnd.WinAlone(this);
    }

    private void WaitCooldown()
    {
        _nextAt = Time.time + _cooldown.Value;
        _isReadyShown = false;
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
            _place = position;
        }
        else if (Vector2.Distance(position, _place) > StillDistance)
        {
            // Il doit rester immobile. Sa cible peut bouger, tant qu'elle reste à portée.
            _started = Time.time;
            _place = position;
        }

        if (target == null || Time.time < _started + _duration.Value) return;
        _oiled.Add(target.PlayerId);
        _target = null;
        WaitCooldown();
        RoleDisplay.Refresh(player, new List<byte> { target.PlayerId });
        Plugin.Logger.LogInfo($"{Time.time:0.0} s : pouvoir {Id}, {player.PlayerId} huile {target.PlayerId}");
    }
}

/// <summary>Hitman : il gagne seul si sa cible est éjectée pendant qu'il est en vie. Sinon, il finit par devenir Coéquipier.</summary>
internal sealed class Hitman : NeutralRole
{
    private readonly Setting _crewmateAt = Setting.Count("hitman.crewmate-at", "Devient Coéquipier à ce nombre de joueurs (0 = jamais)", 4f, 0f, 10f);
    private readonly Setting _tasks = Setting.Count("hitman.taches-recues-quand-devient-coequipier", "Tâches reçues quand il devient Coéquipier", 0f, 0f, 5f);

    private byte? _target;
    private bool _isTold;

    public Hitman()
    {
        Options.Add(_crewmateAt);
        Options.Add(_tasks);
    }

    public override string Id => "hitman";
    public override string Name => "Hitman";
    public override string Blurb => "Fais éjecter ta cible";
    public override string Description => "Il reçoit une cible, un Coéquipier ou un Neutre dont lui seul voit le pseudo en violet. Si elle est éjectée en réunion pendant qu'il est en vie, il gagne seul.";

    public override void OnGameStart()
    {
        _target = null;
        _isTold = false;
    }

    public override byte? NamedTarget => _target;

    public override void OnStolen(byte thief) => _isTold = false; // Le Voleur doit lire la même cible à la prochaine réunion.

    public override void OnMeetingStart(PlayerControl player)
    {
        var target = _target is { } id ? VotePower.FindAlive(id) : null;
        if (target == null || _isTold) return;
        _isTold = true; // À la première réunion seulement : ensuite, le pseudo en violet suffit.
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

        var alive = CountAlive();
        if (target == null || alive <= (int)_crewmateAt.Value)
        {
            _target = null;
            BecomeCrewmate(player, target == null ? "sans cible" : $"{alive} joueurs en vie", (int)_tasks.Value);
            return;
        }

        StatusLine.Set(player, $"{InlineIcons.Contract}Cible : {VotePower.ColorName(target)}", aboveName: false);
    }

    private void PickTarget(PlayerControl player)
    {
        // Pas le Bouffon : son éjection ferait gagner les deux.
        var choices = new List<PlayerControl>();
        foreach (var other in PlayerControl.AllPlayerControls)
            if (KillPower.IsAlive(other) && other.PlayerId != player.PlayerId && !CustomRoles.IsImpostor(other.Data) && CustomRoles.Of(other.PlayerId) is not Jester) choices.Add(other);
        if (choices.Count == 0) return;
        _target = choices[Random.Range(0, choices.Count)].PlayerId;
        Plugin.Logger.LogInfo($"Pouvoir : {Id} {player.PlayerId} vise {_target}");
        RoleDisplay.Refresh(player);
    }
}
