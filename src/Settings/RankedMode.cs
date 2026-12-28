using System;
using System.Linq;
using AmongUs.GameOptions;
using EvenMoreRoles.Features;
using EvenMoreRoles.Roles;
using HarmonyLib;
using UnityEngine;

namespace EvenMoreRoles.Settings;

/// <summary>Une composition du mode Ranked : deux Imposteurs, deux Neutres (un qui gagne par les votes, un sur la carte) et quatre Coéquipiers, par identifiant.</summary>
internal sealed record RankedComposition(string Name, params string[] Ids);

/// <summary>
/// Mode Ranked : la partie compte pour le classement et ses rôles viennent d'une composition tirée au hasard.
/// Sans lui, la partie est amicale : l'hôte choisit les rôles et aucune statistique n'est enregistrée.
/// Il ne se coche que de 10 à 12 joueurs. L'hôte tire la composition dans le lobby et l'envoie aux joueurs qui ont le mod.
/// </summary>
[HarmonyPatch]
internal static class RankedMode
{
    public const int MinPlayers = 10;
    public const int MaxPlayers = 12;
    private const int Impostors = 2;

    // Après une partie, les joueurs reviennent un par un dans le lobby : on leur laisse le temps avant de décocher.
    private const float ReturnTime = 45f;

    private static readonly RankedComposition[] Compositions =
    {
        new("L'enquête", "consigliere", "vampire", "jester", "taskito", "voyante", "doctor", "mayor", "snitch"),
        new("Le duel des Devins", "evil-guesser", "deathtask", "hitman", "taskito", "nice-guesser", "tracker", "journalist", "double-agent"),
        new("La nuit grise", "camouflager", "mercenary", "arsonist", "hitman", "sniffeur", "hacker", JudgePower.Id, "doctor"),
        new("La malédiction", "witch", "inhibitor", "taskito", "jester", JudgePower.Id, "voyante", "tosseur", "mayor"),
        new("La traque", "bounty-hunter", "penguin", "jester", "arsonist", "double-agent", "snitch", "tosseur", "journalist")
    };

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

    /// <summary>Vrai si le rôle ou l'add-on est dans la partie : choisi par la composition en Ranked, par l'hôte sinon.</summary>
    public static bool IsActive(string id, bool chosenByHost) => Current is { } composition ? composition.Ids.Contains(id) || id == _addOn : chosenByHost;

    public static byte Index => _current;

    public static void Receive(byte index) => _current = index;

    private static bool HasRightPlayers => CustomRoles.CountPlayers() is >= MinPlayers and <= MaxPlayers;

    // ---------------------------------------------------------------- réglage du lobby

    /// <summary>La case du menu ouvert. Le mod la décoche si le nombre de joueurs change.</summary>
    public static void Watch(ToggleOption checkbox) => _checkbox = checkbox;

    /// <summary>L'hôte vient de cocher ou décocher la case.</summary>
    public static void OnChanged()
    {
        if (!GameSettings.Ranked.Enabled) return;
        if (!HasRightPlayers)
        {
            Uncheck();
            return;
        }

        _outSince = null;
        if (_current == None) Draw();
        SetImpostors();
        Plugin.Logger.LogInfo($"Ranked : coché, composition « {Current?.Name} »");
    }

    private static void Uncheck()
    {
        GameSettings.Ranked.Save(0f);
        _outSince = null;
        ShowCheckbox();
        Tell($"Ranked demande de {MinPlayers} à {MaxPlayers} joueurs : la partie sera amicale.");
        Plugin.Logger.LogInfo($"Ranked : décoché, {CustomRoles.CountPlayers()} joueur(s)");
    }

    private static void ShowCheckbox()
    {
        if (_checkbox != null) _checkbox.CheckMark.enabled = _checkbox.oldValue = GameSettings.Ranked.Enabled;
    }

    private static void Tell(string text)
    {
        if (HudManager.InstanceExists && HudManager.Instance.Notifier != null) HudManager.Instance.Notifier.AddDisconnectMessage(text);
    }

    /// <summary>Jamais deux fois la même de suite.</summary>
    private static void Draw()
    {
        var others = Enumerable.Range(0, Compositions.Length).Where(index => index != _current).ToArray();
        _current = (byte)others[UnityEngine.Random.Range(0, others.Length)];
        _played = false;
    }

    /// <summary>Les compositions sont prévues pour deux Imposteurs. Le réglage du jeu change pour tout le lobby.</summary>
    private static void SetImpostors()
    {
        var options = GameOptionsManager.Instance.CurrentGameOptions;
        if (options.GetInt(Int32OptionNames.NumImpostors) == Impostors) return;
        options.SetInt(Int32OptionNames.NumImpostors, Impostors);
        if (GameManager.Instance != null && GameManager.Instance.LogicOptions != null) GameManager.Instance.LogicOptions.SyncOptions();
        Tell($"Ranked : le lobby passe à {Impostors} Imposteurs.");
    }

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
        SetImpostors();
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
        if (GameState.AmHost && GameSettings.Ranked.Enabled && !HasRightPlayers) Uncheck();
    }

    /// <summary>Au tirage des rôles, chez l'hôte.</summary>
    public static void OnDraw()
    {
        IsGameRanked = Current != null && HasRightPlayers && !TestMode.IsRunning;
        _addOn = "";
        if (Current != null)
        {
            _played = true;
            _addOn = AddOns.All[UnityEngine.Random.Range(0, AddOns.All.Length)].Id;
        }

        Plugin.Logger.LogInfo(Current is { } composition
            ? $"Partie Ranked{(IsGameRanked ? "" : " non comptée")} : composition « {composition.Name} », {CustomRoles.CountPlayers()} joueurs"
            : "Partie amicale : rien ne sera enregistré");
    }
}
