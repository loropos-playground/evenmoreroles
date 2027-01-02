using System;
using System.Linq;
using EvenMoreRoles.Chat;
using EvenMoreRoles.Roles;
using HarmonyLib;
using UnityEngine;

namespace EvenMoreRoles.Settings;

/// <summary>Une composition du mode Ranked : deux Imposteurs, quatre Coéquipiers et les deux Neutres tirés, par identifiant.</summary>
internal sealed record RankedComposition(string Name, params string[] Ids);

/// <summary>
/// Mode Ranked : la partie compte pour le classement, ses rôles viennent d'une composition tirée au hasard et ses réglages sont imposés (<see cref="RankedSettings"/>).
/// Sans lui, la partie est amicale : l'hôte choisit les rôles et aucune statistique n'est enregistrée.
/// Il ne se coche que de 10 à 12 joueurs, ou moins en mode test : la partie est alors envoyée comme un essai, hors du classement. L'hôte tire la composition dans le lobby et l'envoie aux joueurs qui ont le mod.
/// </summary>
[HarmonyPatch]
internal static class RankedMode
{
    public const int MinPlayers = 10;
    public const int MaxPlayers = 12;

    // Après une partie, les joueurs reviennent un par un dans le lobby : on leur laisse le temps avant de décocher.
    private const float ReturnTime = 45f;

    // Tous les Neutres : chaque composition en tire deux.
    private static readonly string[] Neutrals = { "jester", "taskito", "arsonist", "hitman", "cupid" };

    // Une entrée par composition et par paire de Neutres : un seul numéro à envoyer aux joueurs qui ont le mod.
    private static readonly RankedComposition[] Compositions = new RankedComposition[]
    {
        new("L'enquête", "consigliere", "mercenary", "voyante", "doctor", "mayor", "snitch"),
        new("Le duel des Devins", "inhibitor", "evil-guesser", "nice-guesser", "tracker", "journalist", "sniffeur"),
        new("La nuit grise", "camouflager", "penguin", "sniffeur", "hacker", JudgePower.Id, "doctor"),
        new("La malédiction", "witch", "deathtask", JudgePower.Id, "voyante", "tosseur", "mayor"),
        new("La traque", "bounty-hunter", "vampire", "sniffeur", "snitch", "tosseur", "journalist")
    }.SelectMany(composition => Neutrals.SelectMany((first, index) => Neutrals.Skip(index + 1)
        .Select(second => composition with { Ids = composition.Ids.Append(first).Append(second).ToArray() }))).ToArray();

    private const byte None = 255;

    private static byte _current = None;
    private static string _addOn = ""; // Tiré au lancement, chez l'hôte : le nom de la composition ne doit pas le trahir.
    private static bool _played; // La composition a servi : il en faut une autre au retour dans le lobby.
    private static int _gameId;
    private static bool _inLobby;
    private static float? _outSince;
    private static float _nextCheck;
    private static ToggleOption? _checkbox;

    /// <summary>La composition en cours, ou rien si la partie est amicale.</summary>
    public static RankedComposition? Current =>
        GameSettings.Ranked.Enabled && _current < Compositions.Length ? Compositions[_current] : null;

    /// <summary>Vrai si la partie en cours compte pour le classement. Fixé au tirage : des joueurs qui partent n'y changent rien.</summary>
    public static bool IsGameRanked { get; private set; }

    /// <summary>Vrai si cette partie Ranked est un essai : envoyée elle aussi, mais à part du classement. Fixé au tirage.</summary>
    public static bool IsGameTest { get; private set; }

    /// <summary>Vrai si le rôle ou l'add-on est dans la partie : choisi par la composition en Ranked, par l'hôte sinon.</summary>
    public static bool IsActive(string id, bool chosenByHost) => Current is { } composition ? composition.Ids.Contains(id) || id == _addOn : chosenByHost;

    public static byte Index => _current;

    public static void Receive(byte index) => _current = index;

    private static bool HasRightPlayers => IsTestLobby || CustomRoles.CountPlayers() is >= MinPlayers and <= MaxPlayers;

    // À partir de 10 joueurs, le mode test est ignoré : la partie compte.
    private static bool IsTestLobby => GameSettings.TestMode.Enabled && CustomRoles.CountPlayers() < MinPlayers;

    // ---------------------------------------------------------------- réglage du lobby

    /// <summary>La case du menu ouvert. Le mod la décoche si le nombre de joueurs change.</summary>
    public static void Watch(ToggleOption checkbox) => _checkbox = checkbox;

    /// <summary>L'hôte vient de cocher ou décocher la case.</summary>
    public static void OnChanged()
    {
        if (!GameSettings.Ranked.Enabled)
        {
            RankedSettings.Restore();
            return;
        }

        if (!HasRightPlayers)
        {
            Uncheck();
            return;
        }

        _outSince = null;
        if (_current == None) Draw();
        RankedSettings.Apply();
        SettingsMenu.Refresh(); // Même si les réglages du jeu étaient déjà les bons, ceux du mod changent.
        Tell((IsTestLobby ? "Ranked en mode test : la partie sera un essai, hors du classement." : "Ranked : les réglages de la partie sont imposés.") + " Écris /roll pour changer de composition.");
        Plugin.Logger.LogInfo($"Ranked : coché, composition « {Current?.Name} », Neutres {string.Join(", ", Current?.Ids.TakeLast(2) ?? Array.Empty<string>())}");
    }

    /// <summary>Commande /roll de l'hôte, dans le lobby : tire une autre composition. Il la lit tout de suite, les autres joueurs quand il a fini (<see cref="Welcome"/>).</summary>
    public static void Reroll(PlayerControl host)
    {
        // Pendant le compte à rebours, les joueurs viennent de recevoir la composition de la partie.
        var refusal = LobbyBehaviour.Instance == null ? "Cette commande ne marche que dans le lobby."
            : Current == null ? "Coche d'abord « Ranked » dans les réglages de la partie."
            : GameStartManager.InstanceExists && GameStartManager.Instance.startState != GameStartManager.StartingStates.NotStarting ? "La partie se lance : annule le lancement pour changer de composition."
            : null;
        if (refusal != null)
        {
            ModMessage.SendPrivate(host, "Ranked", refusal);
            return;
        }

        Draw();
        GameSettings.Send();
        Welcome.ShowToHost();
        Plugin.Logger.LogInfo($"Ranked : nouvelle composition « {Current?.Name} », Neutres {string.Join(", ", Current?.Ids.TakeLast(2) ?? Array.Empty<string>())}");
    }

    private static void Uncheck()
    {
        GameSettings.Ranked.Save(0f);
        _outSince = null;
        RankedSettings.Restore();
        ShowCheckbox();
        Tell($"Ranked demande de {MinPlayers} à {MaxPlayers} joueurs : la partie sera amicale.");
        Plugin.Logger.LogInfo($"Ranked : décoché, {CustomRoles.CountPlayers()} joueur(s)");
    }

    private static void ShowCheckbox()
    {
        if (_checkbox != null) _checkbox.CheckMark.enabled = _checkbox.oldValue = GameSettings.Ranked.Enabled;
    }

    public static void Tell(string text)
    {
        if (HudManager.InstanceExists && HudManager.Instance.Notifier != null) HudManager.Instance.Notifier.AddDisconnectMessage(text);
    }

    /// <summary>Jamais deux fois la même de suite, quels que soient ses Neutres. Le Bouffon est dans une partie sur quatre, et Cupidon joue dans une sur trois.</summary>
    private static void Draw()
    {
        var others = Enumerable.Range(0, Compositions.Length).Where(index => _current >= Compositions.Length || Compositions[index].Name != Compositions[_current].Name)
            .SelectMany(index => Enumerable.Repeat(index, ChancesOf(Compositions[index]))).ToArray();
        _current = (byte)others[UnityEngine.Random.Range(0, others.Length)];
        _played = false;
    }

    // Sur 252 par composition : Bouffon 63, Cupidon 120, et 107 pour chacun des trois autres.
    // Un couple au hasard remplace Cupidon 3 fois sur 10 (RankedSettings) : il joue donc 84 fois sur 252, une partie sur trois. Changer ce réglage change ces chances.
    private static int ChancesOf(RankedComposition composition) => (composition.Ids.Contains("jester"), composition.Ids.Contains("cupid")) switch
    {
        (true, true) => 30,
        (true, false) => 11,
        (false, true) => 30,
        _ => 33
    };

    [HarmonyPostfix, HarmonyPatch(typeof(HudManager), nameof(HudManager.Update))]
    private static void Update()
    {
        if (Time.time < _nextCheck && _nextCheck - Time.time < 1f) return;
        _nextCheck = Time.time + 0.5f;

        var wasInLobby = _inLobby;
        _inLobby = GameState.AmHost && LobbyBehaviour.Instance != null;
        if (!_inLobby) return;

        if (_gameId != AmongUsClient.Instance.GameId)
        {
            // Un nouveau lobby commence toujours en amicale.
            _gameId = AmongUsClient.Instance.GameId;
            GameSettings.Ranked.Save(0f);
            RankedSettings.Restore();
            _outSince = null;
            ShowCheckbox();
        }

        if (!wasInLobby)
        {
            _outSince = null;
            _addOn = "";
            if (_played) Draw();
        }

        if (!GameSettings.Ranked.Enabled) return;
        RankedSettings.Apply();
        if (HasRightPlayers) _outSince = null;
        else if (_outSince is not { } since) _outSince = Time.time;
        else if (Time.time > since + ReturnTime)
        {
            Uncheck();
            GameSettings.Send();
        }
    }

    // Avant l'envoi de la composition et des réglages, qui suivent la même action.
    [HarmonyPrefix, HarmonyPatch(typeof(GameStartManager), nameof(GameStartManager.ReallyBegin))]
    private static void OnCountdown()
    {
        if (!GameState.AmHost) return;
        if (!GameSettings.Ranked.Enabled)
        {
            // La case se décoche à chaque nouveau lobby : sans ce rappel, un essai oublié ne se voit qu'après la partie.
            if (GameSettings.TestMode.Enabled) Tell("Ranked est décoché : cette partie ne sera pas envoyée au site.");
            return;
        }

        if (!HasRightPlayers)
        {
            Uncheck();
            return;
        }

        RankedSettings.Apply();
        foreach (var data in GameData.Instance.AllPlayers)
            if (data != null && !data.Disconnected && Stats.GameTracker.FriendCodeOf(data) == "") Tell($"{data.PlayerName} n'a pas de code ami : il ne sera pas classé.");
    }

    /// <summary>Au tirage des rôles, chez l'hôte.</summary>
    public static void OnDraw()
    {
        IsGameRanked = Current != null && HasRightPlayers;
        IsGameTest = IsGameRanked && IsTestLobby;
        _addOn = "";
        if (Current != null)
        {
            _played = true;
            _addOn = AddOns.All[UnityEngine.Random.Range(0, AddOns.All.Length)].Id;
        }

        Plugin.Logger.LogInfo(Current is { } composition
            ? $"Partie Ranked{(IsGameTest ? " d'essai" : IsGameRanked ? "" : " non comptée")} : composition « {composition.Name} », Neutres {string.Join(", ", composition.Ids.TakeLast(2))}, {CustomRoles.CountPlayers()} joueurs"
            : "Partie amicale : rien ne sera enregistré");
    }
}
