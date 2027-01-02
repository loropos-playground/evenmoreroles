using System.Collections.Generic;
using System.Linq;
using EvenMoreRoles.Chat;
using HarmonyLib;
using Hazel;
using UnityEngine;

namespace EvenMoreRoles.Roles;

/// <summary>
/// Le couple formé par Cupidon, ou tiré au hasard. Il n'y en a qu'un par partie, et seul l'hôte le connaît.
/// Quand un amoureux meurt, l'autre meurt aussi, sans tueur. Ils ne gagnent plus avec leur camp, sauf deux Imposteurs, ou un couple du même camp sans Cupidon.
/// Si l'un des deux quitte la partie, l'autre reste en vie et retrouve son camp.
/// </summary>
[HarmonyPatch]
internal static class Couple
{
    /// <summary>Le couple gagne s'il est parmi ces derniers joueurs en vie.</summary>
    public const int LastPlayers = 3;
    private const float DeathDelay = 0.5f; // Après l'animation du kill.
    private const float NoticeTime = 8f;
    private const string Source = "couple";

    private static byte[] _lovers = System.Array.Empty<byte>();
    private static bool _isByCupid;
    private static bool _isOver;    // Un amoureux est parti.
    private static bool _isTold;    // Les messages de la réunion sont partis.
    private static bool _isPublic;  // Tout le monde sait qu'un couple a été tiré au hasard.
    private static bool _oneDied;
    private static bool _leavesBody;
    private static float _deathAt;

    /// <summary>Vrai dès qu'un couple a existé, même s'il est mort ou séparé.</summary>
    public static bool WasFormed => _lovers.Length > 0;

    private static bool Counts => WasFormed && !_isOver;
    private static int Alive => _lovers.Count(id => VotePower.FindAlive(id) != null);

    /// <summary>Vrai quand les deux amoureux sont en vie.</summary>
    public static bool IsTogether => Counts && Alive == 2;

    /// <summary>Vrai entre la mort d'un amoureux et celle de l'autre : la partie attend la seconde pour chercher un gagnant.</summary>
    public static bool IsTorn => Counts && _oneDied && Alive == 1 && !GameEnd.IsSoloDecided;

    public static bool Includes(byte playerId) => Counts && _lovers.Contains(playerId);

    public static bool AreLovers(byte a, byte b) => a != b && Includes(a) && Includes(b);

    /// <summary>Vrai si celui qui regarde doit voir ce pseudo en rose.</summary>
    public static bool IsPinkFor(byte playerId, byte viewerId) => CustomRoles.Of(viewerId) is Cupid cupid
        ? Includes(playerId) && _isByCupid || cupid.IsFirstChoice(playerId) || Includes(viewerId) && Includes(playerId)
        : Includes(viewerId) && (Includes(playerId) || _isByCupid && CustomRoles.Of(playerId) is Cupid);

    // Chez un joueur qui a le mod sans être l'hôte : seulement pour l'afficher une fois mort.
    private static byte[] _shown = System.Array.Empty<byte>();

    /// <summary>« · Amoureux » en rose, à écrire après un rôle, ou rien. Seuls les morts le lisent.</summary>
    public static string Suffix(byte playerId) => (GameState.AmHost ? Includes(playerId) : _shown.Contains(playerId)) ? " · " + NameMarks.PaintPink("Amoureux") : "";

    private static void SendLovers() => ModRpc.SendFromHost(ModRpc.Kind.Lovers, writer =>
    {
        var lovers = Counts ? _lovers : System.Array.Empty<byte>();
        writer.Write((byte)lovers.Length);
        foreach (var id in lovers) writer.Write(id);
    });

    public static void Read(MessageReader reader)
    {
        _shown = new byte[reader.ReadByte()];
        for (var i = 0; i < _shown.Length; i++) _shown[i] = reader.ReadByte();
    }

    /// <summary>Oublie la partie précédente.</summary>
    public static void Forget()
    {
        _lovers = _shown = System.Array.Empty<byte>();
        _isByCupid = _isOver = _isTold = _isPublic = _oneDied = false;
    }

    // ---------------------------------------------------------------- formation

    /// <summary>Cupidon vient de choisir le second amoureux.</summary>
    public static void Form(PlayerControl a, PlayerControl b)
    {
        Set(a.PlayerId, b.PlayerId, isByCupid: true);
        GameData.Instance.RecomputeTaskCounts(); // Leurs tâches ne comptent plus.
        Announce();
    }

    /// <summary>Au tirage des rôles. Les amoureux l'apprennent après l'écran de début.</summary>
    public static void Draw()
    {
        var players = new List<byte>();
        foreach (var data in GameData.Instance.AllPlayers)
            if (data != null && !data.Disconnected) players.Add(data.PlayerId);
        if (players.Count < 2) return;
        players = players.OrderBy(_ => Random.value).ToList();
        Set(players[0], players[1], isByCupid: false);
    }

    private static void Set(byte a, byte b, bool isByCupid)
    {
        Forget();
        _lovers = new[] { a, b };
        _isByCupid = isByCupid;
        Plugin.Logger.LogInfo($"Couple : {a} et {b}, {(isByCupid ? "formé par Cupidon" : "tiré au hasard")}");
    }

    [HarmonyPostfix, HarmonyPatch(typeof(HudManager), nameof(HudManager.OnGameStart))]
    private static void OnIntroEnded()
    {
        if (GameState.AmHost && GameState.InGame && IsTogether) Announce();
    }

    private static void Announce()
    {
        SendLovers();
        foreach (var id in _lovers)
        {
            if (VotePower.FindAlive(id) is not { } lover || PartnerOf(id) is not { } partner) continue;
            RoleDisplay.Refresh(lover, PinkNames());
            StatusLine.Notify(lover, $"Tu es en couple avec {VotePower.ColorName(partner)} ({RoleGuide.ExactName(partner.Data)})", Source, seconds: NoticeTime);
        }
    }

    private static List<byte> PinkNames() => CupidPlayer is { } owner ? _lovers.Append(owner.PlayerId).ToList() : _lovers.ToList();

    /// <summary>Le joueur qui a formé le couple, mort ou vif, ou celui qui a volé son rôle.</summary>
    private static PlayerControl? CupidPlayer => _isByCupid && CustomRoles.Get<Cupid>() is { } cupid ? CustomRoles.OwnerOf(cupid) : null;

    /// <summary>Le Voleur a pris le rôle de Cupidon : les amoureux doivent voir son pseudo en rose, et plus celui de l'ancien.</summary>
    public static void OnCupidStolen()
    {
        if (!Counts) return;
        foreach (var id in _lovers) RoleDisplay.Refresh(VotePower.FindAlive(id));
    }

    private static PlayerControl? PartnerOf(byte id) => VotePower.FindAlive(_lovers[0] == id ? _lovers[1] : _lovers[0]);

    /// <summary>À la première réunion, tout le monde apprend qu'un couple a été tiré au hasard, Cupidon apprend les deux rôles, et chaque amoureux celui de l'autre et les règles du couple.</summary>
    [HarmonyPostfix, HarmonyPatch(typeof(MeetingHud), nameof(MeetingHud.Start))]
    private static void OnMeetingStart()
    {
        if (!GameState.AmHost || !GameState.InGame || !WasFormed) return;
        var title = Highlight.Paint("Couple", Team.Neutral);
        if (!_isByCupid && !_isPublic)
        {
            // Pas avant : les vivants n'ouvrent le chat qu'en réunion. Même si le couple est déjà mort ou séparé, et sans dire qui.
            _isPublic = true;
            Later.Run(RoleBriefing.Duration, () =>
            {
                Plugin.Logger.LogInfo("Couple : tirage au hasard annoncé à tous");
                ModMessage.SendPublic(title, "Un couple a été tiré au hasard au début de la partie.");
            });
        }

        if (_isTold || !IsTogether) return;
        _isTold = true;
        var lovers = _lovers.Select(VotePower.FindAlive).OfType<PlayerControl>().ToList();
        var roles = string.Join(" et ", lovers.Select(NameAndRole));
        Later.Run(RoleBriefing.Duration, () =>
        {
            var cupid = CupidPlayer;
            Plugin.Logger.LogInfo("Couple : messages de la réunion envoyés");
            if (cupid != null) ModMessage.SendPrivate(cupid, Highlight.Paint("Cupidon", Team.Neutral), $"Ton couple : {roles}. Tu gagnes avec eux, même mort.");
            foreach (var lover in lovers)
                if (KillPower.IsAlive(lover) && PartnerOf(lover.PlayerId) is { } partner)
                    ModMessage.SendPrivate(lover, title, $"Tu es en couple avec {NameAndRole(partner)}. {(cupid == null || cupid.PlayerId == lover.PlayerId || cupid.PlayerId == partner.PlayerId ? "" : $"Cupidon est {Highlight.Bold(ModMessage.PlainName(cupid))}. ")}Si l'un de vous meurt, l'autre meurt aussi. {HowToWin(lover)}");
        });
    }

    private static string NameAndRole(PlayerControl player) =>
        $"{Highlight.Bold(ModMessage.PlainName(player))} ({Highlight.Paint(RoleGuide.ExactName(player.Data), CustomRoles.TeamOf(player.Data))})";

    private static string HowToWin(PlayerControl lover)
    {
        if (AreBothImpostors) return "Vous gagnez avec les Imposteurs.";
        var goal = $"Vous gagnez si vous êtes tous les deux parmi les {LastPlayers} derniers en vie{(_lovers.Any(id => TeamOf(id) == Team.Neutral) ? ", ou si le Neutre du couple remplit son objectif" : "")}.";
        if (CustomRoles.TeamOf(lover.Data) == Team.Neutral) return goal;
        return HasLeftCamp(lover.PlayerId) ? $"{goal} Tu ne gagnes plus avec ton camp." : $"{goal} Vous gagnez aussi avec votre camp.";
    }

    // ---------------------------------------------------------------- mort et départ

    [HarmonyPostfix, HarmonyPatch(typeof(PlayerControl), nameof(PlayerControl.Die))]
    private static void OnDeath(PlayerControl __instance, DeathReason reason)
    {
        if (!GameState.AmHost || !GameState.InGame || reason == DeathReason.Disconnect || _oneDied || !Includes(__instance.PlayerId)) return;
        _oneDied = true;
        _leavesBody = reason == DeathReason.Kill;
        _deathAt = Time.time + DeathDelay;
    }

    [HarmonyPostfix, HarmonyPatch(typeof(HudManager), nameof(HudManager.Update))]
    private static void Update()
    {
        if (!GameState.AmHost || !GameState.InGame || !WasFormed || _isOver) return;
        NoticeDeparture();
        if (!IsTorn || Time.time < _deathAt) return;

        var meeting = MeetingHud.Instance;
        if (meeting != null)
        {
            // Une fois le résultat affiché, il meurt après la réunion.
            if (meeting.CurrentState is MeetingHud.MeetingStates.Results or MeetingHud.MeetingStates.Proceeding) return;
            if (Survivor is not { } lover) return;
            var name = Highlight.Bold(ModMessage.PlainName(lover));
            KillPower.KillWithLover(lover, inMeeting: true, leavesBody: false);
            Later.Run(0.5f, () => ModMessage.SendPublic("Réunion", $"{name} est mort pendant la réunion."));
            return;
        }

        if (StatusLine.IsPaused) return;
        if (Survivor is { } survivor && !KillPower.IsInTransit(survivor)) KillPower.KillWithLover(survivor, inMeeting: false, _leavesBody);
    }

    private static PlayerControl? Survivor => _lovers.Select(VotePower.FindAlive).FirstOrDefault(player => player != null);

    // Un corps signalé aussitôt ne sauve pas l'autre. Après les pouvoirs qui tuent juste avant une réunion, comme le Vampire.
    [HarmonyPrefix, HarmonyPriority(Priority.Low), HarmonyPatch(typeof(PlayerControl), nameof(PlayerControl.StartMeeting))]
    private static void BeforeMeeting()
    {
        if (GameState.AmHost && GameState.InGame && IsTorn && Survivor is { } lover) KillPower.KillWithLover(lover, inMeeting: false, _leavesBody);
    }

    /// <summary>Un amoureux qui quitte la partie ne tue pas l'autre : le couple est fini.</summary>
    public static void NoticeDeparture()
    {
        if (!Counts || _oneDied) return;
        if (_lovers.All(IsHere)) return;
        _isOver = true;
        Plugin.Logger.LogInfo("Couple : séparé par un départ");
        SendLovers();
        GameData.Instance.RecomputeTaskCounts();
        foreach (var id in _lovers)
        {
            if (VotePower.FindAlive(id) is not { } lover) continue;
            RoleDisplay.Refresh(lover);
            StatusLine.Notify(lover, "Ton amoureux est parti : tu retrouves ton camp", Source, seconds: NoticeTime);
        }
    }

    private static bool IsHere(byte id) => GameData.Instance.GetPlayerById(id) is { Disconnected: false };

    // ---------------------------------------------------------------- victoire

    /// <summary>Les joueurs qui gagnent avec ce Neutre : lui seul, ou le couple et Cupidon s'il est amoureux.</summary>
    public static List<byte> WinnersWith(byte winner) => Includes(winner) ? Winners() : new List<byte> { winner };

    private static List<byte> Winners()
    {
        var winners = _lovers.ToList();
        if (CupidPlayer is { } cupid) winners.Add(cupid.PlayerId);
        return winners;
    }

    /// <summary>
    /// Appelé avant que le jeu ne cherche un gagnant. Renvoie vrai si le couple est parmi les derniers en vie : il passe avant les deux camps.
    /// Pendant une réunion, rien n'est encore décidé.
    /// </summary>
    public static bool IsWinning()
    {
        if (!CustomRoles.IsIntroEnded || !IsTogether || AreBothImpostors) return false;
        var alive = 0;
        foreach (var player in PlayerControl.AllPlayerControls)
            if (KillPower.IsAlive(player)) alive++;
        if (alive > LastPlayers) return false;
        if (MeetingHud.Instance == null && ExileController.Instance == null && !StatusLine.IsPaused) GameEnd.Win("couple", Winners());
        return true;
    }

    /// <summary>Vrai si Cupidon gagne avec les Imposteurs.</summary>
    public static bool WinsWithImpostors => _isByCupid && IsTogether && AreBothImpostors;

    /// <summary>Vrai pour un amoureux qui ne gagne plus avec son camp, mort ou vif.</summary>
    public static bool HasLeftCamp(byte playerId) => Includes(playerId) && !AreBothImpostors && (_isByCupid || TeamOf(_lovers[0]) != TeamOf(_lovers[1]));

    private static bool AreBothImpostors => _lovers.Length > 0 && _lovers.All(id => TeamOf(id) == Team.Impostor);

    private static Team? TeamOf(byte id) => GameData.Instance.GetPlayerById(id) is { Role: not null } data ? CustomRoles.TeamOf(data) : null;
}
