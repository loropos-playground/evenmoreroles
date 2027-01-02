using System;
using System.Collections.Generic;
using System.Linq;
using AmongUs.GameOptions;
using EvenMoreRoles.Settings;
using HarmonyLib;
using Hazel;
using UnityEngine;

namespace EvenMoreRoles.Roles;

/// <summary>
/// Liste des rôles du mod, leur tirage chez l'hôte et leur envoi aux joueurs qui ont aussi le mod.
/// Les compositions sont préréglées : tous les rôles activés sont dans la partie, tant qu'il y a assez de joueurs de leur camp.
/// Un rôle prend la place d'un joueur de son camp, qui reçoit alors le rôle de base du jeu.
/// </summary>
[HarmonyPatch]
internal static class CustomRoles
{
    public static readonly CustomRole[] All =
    {
        new Consigliere(), new Tracker(), new Voyante(), new Tosseur(), new Vampire(), new Penguin(), new Foreman(), new Sniffeur(), new Mayor(), new DoubleAgent(),
        new Hacker(), new Doctor(), new Journalist(), new Inhibitor(), new Mercenary(),
        new Snitch(), new NiceGuesser(), new EvilGuesser(), new Witch(),
        new BountyHunter(), new Camouflager(), new Jester(), new Arsonist(), new Taskito(), new Hitman(), new Cupid()
    };

    private static readonly Dictionary<byte, CustomRole> Assigned = new();

    // Devenus Imposteurs pendant la partie. Leur propre jeu, sans le mod, peut encore les croire Coéquipiers.
    private static readonly HashSet<byte> Converted = new();

    // Pendant le tirage du jeu : place d'un Imposteur (0 pour le premier choisi) et rôle du mod qui l'attend.
    private static readonly Dictionary<int, CustomRole> ImpostorSlots = new();
    private static readonly HashSet<byte> Impostors = new();
    private static readonly HashSet<byte> RobbedNeutrals = new(); // Morts en perdant leur rôle : ils ne gagnent avec personne.
    private static readonly HashSet<byte> NotPlainCrewmates = new(); // Imposteurs et rôles gardés du jeu, comme le Juge.
    private static bool _selecting;
    private static int _impostorsSeen;

    // Mode test : le jeu ne tire pas d'Imposteur à moins de quatre joueurs. Le mod choisit donc qui l'est, et l'hôte peut choisir son rôle.
    private static bool _testing;
    private static byte? _testImpostor;
    private static Features.TestRole.Choice? _hostChoice;
    private static float _nextUpdate;
    private static bool _introEnded;
    private static bool _meetingAnnounced;

    public static CustomRole? Of(byte playerId) => Assigned.TryGetValue(playerId, out var role) ? role : null;

    public static bool IsConverted(byte playerId) => Converted.Contains(playerId);

    /// <summary>Vrai après l'écran de début, chez l'hôte.</summary>
    public static bool IsIntroEnded => _introEnded;

    public static CustomRole? OfLocalPlayer => PlayerControl.LocalPlayer == null ? null : Of(PlayerControl.LocalPlayer.PlayerId);

    /// <summary>Le rôle s'il est dans la partie, même si son joueur est mort.</summary>
    public static T? Get<T>() where T : CustomRole => Assigned.Values.OfType<T>().FirstOrDefault();

    /// <summary>Les rôles de ce type présents dans la partie. C'est une copie : la liste peut changer pendant le parcours.</summary>
    public static List<T> InGame<T>() where T : CustomRole => Assigned.Values.OfType<T>().ToList();

    /// <summary>Vrai aussi pour un Neutre mort en perdant son rôle.</summary>
    public static bool IsNeutral(byte playerId) => Of(playerId)?.Team == Team.Neutral || RobbedNeutrals.Contains(playerId);

    /// <summary>Les joueurs Neutres encore là, morts compris.</summary>
    public static List<PlayerControl> Neutrals()
    {
        var neutrals = new List<PlayerControl>();
        foreach (var player in PlayerControl.AllPlayerControls)
            if (player != null && player.Data != null && !player.Data.Disconnected && IsNeutral(player.PlayerId)) neutrals.Add(player);
        return neutrals;
    }

    /// <summary>Un joueur prend le rôle d'un Neutre, dans l'état où il est. L'autre le perd.</summary>
    public static void Transfer(byte from, byte to)
    {
        if (!Assigned.Remove(from, out var role)) return;
        Assigned[to] = role;
        role.OnStolen(to);
        RobbedNeutrals.Add(from);
        RoleTasks.Ignore(from);
        Send();
    }

    /// <summary>Le joueur passe dans le camp des Imposteurs, sans pouvoir.</summary>
    public static void Convert(PlayerControl player)
    {
        Converted.Add(player.PlayerId);
        RoleChange.Apply(player, RoleTypes.Impostor);
        GameData.Instance.RecomputeTaskCounts(); // Ses tâches ne comptent plus.
        Send();
    }

    /// <summary>Les joueurs convertis encore là, morts compris.</summary>
    public static List<PlayerControl> ConvertedPlayers()
    {
        var players = new List<PlayerControl>();
        foreach (var player in PlayerControl.AllPlayerControls)
            if (player != null && player.Data != null && !player.Data.Disconnected && IsConverted(player.PlayerId)) players.Add(player);
        return players;
    }

    /// <summary>Le joueur qui a ce rôle, même mort, s'il n'est pas parti.</summary>
    public static PlayerControl? OwnerOf(CustomRole role)
    {
        foreach (var player in PlayerControl.AllPlayerControls)
            if (player != null && player.Data != null && !player.Data.Disconnected && Of(player.PlayerId) == role) return player;
        return null;
    }

    /// <summary>Le joueur perd son rôle du mod, et garde seulement celui du jeu.</summary>
    public static void Remove(byte playerId)
    {
        if (Assigned.Remove(playerId)) Send();
    }

    /// <summary>Nom du rôle exact d'un joueur vivant.</summary>
    public static string RoleName(NetworkedPlayerInfo data) => Of(data.PlayerId)?.Name ?? (IsConverted(data.PlayerId) ? RoleTypes.Impostor : data.Role.Role) switch
    {
        RoleTypes.Judge => JudgePower.Name,
        RoleTypes.Crewmate => BaseRole.Crewmate.Name,
        RoleTypes.Impostor => BaseRole.Impostor.Name,
        _ => data.Role.NiceName
    };

    public static Team TeamOf(NetworkedPlayerInfo data) => Of(data.PlayerId)?.Team ?? (IsConverted(data.PlayerId) || data.Role.IsImpostor ? Team.Impostor : Team.Crewmate);

    /// <summary>Vrai aussi pour un joueur converti pendant la partie, que le jeu peut encore croire Coéquipier.</summary>
    public static bool IsImpostor(NetworkedPlayerInfo data) => data.Role != null && TeamOf(data) == Team.Impostor;

    [HarmonyPostfix, HarmonyPatch(typeof(ShipStatus), nameof(ShipStatus.Start))]
    private static void ForgetLastGame()
    {
        _introEnded = _meetingAnnounced = false;
        // Selon le chargement, le tirage peut déjà être en cours chez l'hôte : il fait son propre nettoyage.
        if (GameState.AmHost) return;
        Couple.Forget();
        Assigned.Clear();
        Converted.Clear();
    }

    [HarmonyPostfix, HarmonyPatch(typeof(AmongUsClient), nameof(AmongUsClient.OnGameJoined))]
    private static void OnGameJoined()
    {
        Couple.Forget();
        Assigned.Clear();
        Converted.Clear();
    }

    // ---------------------------------------------------------------- tirage

    [HarmonyPrefix, HarmonyPatch(typeof(RoleManager), nameof(RoleManager.SelectRoles))]
    private static void BeforeSelection()
    {
        Couple.Forget();
        Assigned.Clear();
        Converted.Clear();
        ImpostorSlots.Clear();
        NotPlainCrewmates.Clear();
        Impostors.Clear();
        RobbedNeutrals.Clear();
        RoleTasks.OnGameStart();
        _impostorsSeen = 0;
        _hostChoice = null;
        _testImpostor = null;
        _testing = false;
        _selecting = false;
        if (!GameState.AmHost || GameManager.Instance == null || !GameManager.Instance.IsNormal()) return;

        RankedMode.OnDraw();
        VanillaRoles.PrepareDraw();
        foreach (var role in All) role.OnGameStart();

        var impostors = GameOptionsManager.Instance.CurrentGameOptions.GetAdjustedNumImpostors(CountPlayers());
        if (Features.TestMode.WillRun && RankedMode.Current == null)
        {
            _testing = true;
            _hostChoice = Features.TestRole.Chosen;
            _testImpostor = ChooseTestImpostor();
            impostors = _testImpostor == null ? 0 : 1;
        }

        var drawn = Shuffle(All.Where(r => r.Team == Team.Impostor && r.IsActive && r != _hostChoice?.Role
            && !(r is EvilGuesser && _hostChoice?.Role is DoubleAgent)));
        var slots = Shuffle(Enumerable.Range(0, impostors));
        // Le Solitaire est seul : le jeu ne tire alors qu'un Imposteur. Activé, il est toujours là : la composition annonce deux
        // autres rôles à sa place, et ils seraient faux sans lui.
        if (drawn.FirstOrDefault(role => role is Loner) is { } loner)
        {
            VanillaRoles.DrawOneImpostor();
            ImpostorSlots[0] = loner;
        }
        else
            for (var i = 0; i < drawn.Count && i < slots.Count; i++) ImpostorSlots[slots[i]] = drawn[i];
        _selecting = true;
    }

    [HarmonyPrefix, HarmonyPatch(typeof(PlayerControl), nameof(PlayerControl.RpcSetRole))]
    private static void Assign(PlayerControl __instance, ref RoleTypes roleType)
    {
        if (!_selecting) return;
        if (_testing)
        {
            if (_hostChoice != null && __instance.AmOwner)
            {
                GiveHostChoice(__instance.PlayerId, ref roleType);
                return;
            }

            if (__instance.PlayerId == _testImpostor) roleType = RoleTypes.Impostor;
            else if (RoleManager.IsImpostorRole(roleType)) roleType = RoleTypes.Crewmate;
        }

        if (roleType != RoleTypes.Crewmate) NotPlainCrewmates.Add(__instance.PlayerId);
        if (!RoleManager.IsImpostorRole(roleType)) return;
        Impostors.Add(__instance.PlayerId);
        if (!ImpostorSlots.Remove(_impostorsSeen++, out var role)) return;
        Assigned[__instance.PlayerId] = role;
        roleType = role.BaseType;
    }

    /// <summary>Le joueur qui sera Imposteur, ou rien si l'hôte a choisi de l'être ou joue seul un autre rôle.</summary>
    private static byte? ChooseTestImpostor()
    {
        if (_hostChoice is { } choice && RoleManager.IsImpostorRole(choice.Type)) return null;
        var host = PlayerControl.LocalPlayer.PlayerId;
        var players = new List<byte>();
        foreach (var data in GameData.Instance.AllPlayers)
            if (data != null && !data.Disconnected && (_hostChoice == null || data.PlayerId != host)) players.Add(data.PlayerId);
        if (players.Count == 0) return null;
        if (CountPlayers() > 1) return Shuffle(players)[0];

        // Seul et sans choix : un des rôles activés, au hasard.
        return Shuffle(All.Where(role => role.IsActive)).FirstOrDefault()?.Team == Team.Impostor ? host : null;
    }

    private static void GiveHostChoice(byte host, ref RoleTypes roleType)
    {
        var choice = _hostChoice!;
        var isImpostor = RoleManager.IsImpostorRole(choice.Type);
        NotPlainCrewmates.Add(host); // Il ne participe pas au tirage des autres rôles.
        if (isImpostor) Impostors.Add(host);
        if (choice.Role != null) Assigned[host] = choice.Role;
        roleType = choice.Type;
        Plugin.Logger.LogInfo($"Tirage : l'hôte a choisi {choice.Name}, donné comme {choice.Type}");
    }

    [HarmonyPostfix, HarmonyPatch(typeof(RoleManager), nameof(RoleManager.SelectRoles))]
    private static void AfterSelection()
    {
        if (!_selecting) return;
        _selecting = false;
        VanillaRoles.RestoreAfterDraw();
        if (ImpostorSlots.Count > 0)
            Plugin.Logger.LogWarning($"Tirage : {ImpostorSlots.Count} rôle(s) sans joueur, {_impostorsSeen} Imposteur(s) vus");
        if (Get<Loner>() != null && _impostorsSeen > 1) Plugin.Logger.LogWarning($"Tirage : {_impostorsSeen} Imposteurs malgré le Solitaire");
        AssignCrewmates();
        DrawCouple();
        Plugin.Logger.LogInfo($"Tirage : {Assigned.Count} rôle(s) du mod dans la partie");
        Send();
        AddOns.Draw(Impostors);
    }

    // Les Neutres prennent la place de Coéquipiers. Le rôle du jeu ne change pas : il suffit de choisir parmi les Coéquipiers qui n'ont rien reçu de spécial.
    private static void AssignCrewmates()
    {
        var free = new List<byte>();
        foreach (var data in GameData.Instance.AllPlayers)
            if (data != null && !data.Disconnected && !NotPlainCrewmates.Contains(data.PlayerId)) free.Add(data.PlayerId);

        var drawn = Shuffle(All.Where(r => r.Team != Team.Impostor && r.IsActive && r != _hostChoice?.Role && !DoubleAgent.IsUseless(r, Impostors.Count)
            && !(r is DoubleAgent && Get<EvilGuesser>() != null)));
        var neutrals = drawn.Where(role => role.Team == Team.Neutral).Take(RankedMode.NeutralCount - (_hostChoice?.Role?.Team == Team.Neutral ? 1 : 0));
        // Les Neutres passent d'abord, pour que leur nombre soit tenu même avec plus de rôles que de joueurs.
        drawn = neutrals.Concat(drawn.Where(role => role.Team != Team.Neutral)).ToList();
        if (_testing) drawn = Shuffle(drawn); // À deux ou trois, l'hôte veut essayer tous ses rôles.
        var players = Shuffle(free);
        for (var i = 0; i < drawn.Count && i < players.Count; i++) Assigned[players[i]] = drawn[i];
    }

    // Un couple au hasard prend la place de Cupidon : son joueur devient alors un simple Coéquipier.
    private static void DrawCouple()
    {
        if (CountPlayers() <= Couple.LastPlayers) return; // Le couple gagnerait dès le début.
        var cupid = Get<Cupid>();
        var chance = All.OfType<Cupid>().First().DrawChance(cupid != null);
        if (cupid != null && _hostChoice?.Role == cupid || UnityEngine.Random.value * 100f >= chance) return;
        if (cupid != null)
        {
            var owner = Assigned.First(pair => pair.Value == cupid).Key;
            Assigned.Remove(owner);
            Plugin.Logger.LogInfo($"Tirage : {owner} perd {cupid.Name}, remplacé par un couple au hasard");
        }

        Couple.Draw();
    }

    public static int CountPlayers()
    {
        var players = 0;
        foreach (var data in GameData.Instance.AllPlayers)
            if (data != null && !data.Disconnected) players++;
        return players;
    }

    private static List<T> Shuffle<T>(IEnumerable<T> items) => items.OrderBy(_ => UnityEngine.Random.value).ToList();

    // ---------------------------------------------------------------- envoi

    private static void Send() => ModRpc.SendFromHost(ModRpc.Kind.Roles, writer =>
    {
        writer.Write((byte)Assigned.Count);
        foreach (var (player, role) in Assigned)
        {
            writer.Write(player);
            writer.Write(role.Id);
        }

        writer.Write((byte)Converted.Count);
        foreach (var player in Converted) writer.Write(player);
    });

    public static void Read(MessageReader reader)
    {
        Assigned.Clear();
        var count = reader.ReadByte();
        for (var i = 0; i < count; i++)
        {
            var player = reader.ReadByte();
            var id = reader.ReadString();
            // Une version plus ancienne du mod peut ne pas connaître ce rôle.
            var role = Array.Find(All, r => r.Id == id);
            if (role != null) Assigned[player] = role;
        }

        Converted.Clear();
        for (var left = reader.ReadByte(); left > 0; left--) Converted.Add(reader.ReadByte());
        foreach (var player in ConvertedPlayers())
            if (!player.Data.IsDead && player.Data.Role is { IsImpostor: false }) RoleChange.ApplyHere(player, RoleTypes.Impostor);
    }

    // ---------------------------------------------------------------- pendant la partie

    // Avant la fin de l'écran de début, les autres joueurs chargent encore la carte et perdraient ce que l'hôte leur envoie.
    [HarmonyPostfix, HarmonyPatch(typeof(HudManager), nameof(HudManager.OnGameStart))]
    private static void OnIntroEnded()
    {
        if (!_introEnded && GameState.AmHost && GameState.InGame) LogRoles();
        _introEnded = true;
    }

    // Une partie amicale ne laisse aucune statistique : le journal suffit pour comprendre un bug.
    private static void LogRoles()
    {
        foreach (var data in GameData.Instance.AllPlayers)
            if (data != null && !data.Disconnected && data.Role != null)
                Plugin.Logger.LogInfo($"Rôle : {data.PlayerId} est {RoleName(data)}{AddOns.Suffix(data.PlayerId)}");
    }

    [HarmonyPrefix, HarmonyPatch(typeof(PlayerControl), nameof(PlayerControl.StartMeeting))]
    private static void BeforeMeeting()
    {
        if (!GameState.AmHost || !GameState.InGame || _meetingAnnounced) return;
        _meetingAnnounced = true;
        foreach (var role in Assigned.Values) role.BeforeMeeting();
    }

    [HarmonyPostfix, HarmonyPatch(typeof(HudManager), nameof(HudManager.Update))]
    private static void Update()
    {
        if (!GameState.AmHost || !GameState.InGame || !_introEnded || Assigned.Count == 0 || Time.time < _nextUpdate && _nextUpdate - Time.time < 1f) return;
        _nextUpdate = Time.time + 0.25f;
        if (StatusLine.IsPaused) return;

        foreach (var player in PlayerControl.AllPlayerControls)
        {
            if (player == null || player.Data == null || player.Data.Disconnected || Of(player.PlayerId) is not { } role) continue;
            if (player.Data.IsDead) StatusLine.Set(player, ""); // Un mort perd son pouvoir.
            else role.OnUpdate(player);
        }

        foreach (var (id, role) in Assigned)
            if (VotePower.FindAlive(id) == null) role.OnOwnerDied();
    }

    // ---------------------------------------------------------------- réunions

    [HarmonyPrefix, HarmonyPatch(typeof(ExileController), nameof(ExileController.BeginForGameplay))]
    private static void OnEjection(NetworkedPlayerInfo player, bool wasOverruled)
    {
        if (!GameState.AmHost || !GameState.InGame || player == null) return;
        Plugin.Logger.LogInfo($"Éjection de {player.PlayerId}{(wasOverruled ? ", par le Juge" : "")}");
        foreach (var role in InGame<CustomRole>())
            if (OwnerOf(role) is { } owner) role.OnEjection(owner, player, wasOverruled);
    }

    public static void OnCamouflageEnded()
    {
        foreach (var (id, role) in Assigned)
            if (VotePower.FindAlive(id) != null) role.OnCamouflageEnded();
    }

    // Pour comprendre une partie d'après le journal : un départ peut cacher un écran bloqué.
    [HarmonyPrefix, HarmonyPatch(typeof(AmongUsClient), nameof(AmongUsClient.OnPlayerLeft))]
    private static void OnPlayerLeft(InnerNet.ClientData data, DisconnectReasons reason)
    {
        if (!GameState.AmHost || !GameState.InGame || data?.Character == null) return;
        var id = data.Character.PlayerId;
        Plugin.Logger.LogInfo($"Départ de {id} ({Of(id)?.Id ?? "sans rôle"}), raison : {reason}{(MeetingHud.Instance != null ? ", pendant une réunion" : "")}");
    }

    [HarmonyPostfix, HarmonyPatch(typeof(MeetingHud), nameof(MeetingHud.Start))]
    private static void OnMeetingStart()
    {
        if (!GameState.AmHost) return;
        BeforeMeeting(); // Au cas où la réunion commencerait sans annonce.
        _meetingAnnounced = false;
        foreach (var (id, role) in Assigned)
        {
            var player = VotePower.FindAlive(id);
            if (player != null) role.OnMeetingStart(player);
        }
    }
}
