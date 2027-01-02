using System;
using System.Collections.Generic;
using System.Linq;
using EvenMoreRoles.Roles;
using EvenMoreRoles.Settings;
using HarmonyLib;
using InnerNet;

namespace EvenMoreRoles.Stats;

/// <summary>
/// Note chez l'hôte ce qui se passe pendant la partie : votes, kills, éjections, verdicts, tâches.
/// Tout reste en mémoire pour le résumé de fin de partie. Seule une partie Ranked est enregistrée.
/// L'hôte reçoit ces informations pour tout le lobby, donc les joueurs sans mod comptent aussi.
/// </summary>
[HarmonyPatch]
internal static class GameTracker
{
    private const byte SkipVote = 253;
    private const string SoloWin = "NeutralWin";

    // Dans l'ordre des couleurs du jeu. Le site utilise les mêmes noms.
    private static readonly string[] Colors =
    {
        "Rouge", "Bleu", "Vert", "Rose", "Orange", "Jaune", "Noir", "Blanc", "Violet", "Marron", "Cyan", "Citron vert",
        "Bordeaux", "Rose pâle", "Banane", "Gris", "Beige", "Corail"
    };

    private static GameRecord? _game;
    private static bool _judgeEjection;
    private static readonly HashSet<byte> LoverDeaths = new(); // Morts avec leur amoureux.

    // ---------------------------------------------------------------- début et fin

    [HarmonyPostfix, HarmonyPatch(typeof(ShipStatus), nameof(ShipStatus.Start))]
    private static void ForgetLastGame()
    {
        _game = null;
        LoverDeaths.Clear();
        GameRecap.Messages.Clear();
    }

    [HarmonyPostfix, HarmonyPatch(typeof(HudManager), nameof(HudManager.OnGameStart))]
    private static void OnIntroEnded() => Safely(() =>
    {
        if (_game != null || !GameState.AmHost || !GameState.InGame) return;
        if (TutorialManager.InstanceExists || GameManager.Instance == null || !GameManager.Instance.IsNormal()) return;

        var game = new GameRecord { MapId = GameOptionsManager.Instance.CurrentGameOptions.MapId };
        foreach (var data in GameData.Instance.AllPlayers)
        {
            if (data == null || data.Disconnected) continue;
            var color = data.DefaultOutfit.ColorId;
            game.Players[data.PlayerId] = new PlayerRecord
            {
                Slot = data.PlayerId,
                FriendCode = FriendCodeOf(data),
                Name = data.PlayerName ?? "",
                Color = color >= 0 && color < Colors.Length ? Colors[color] : "",
                AddOns = AddOns.IdsOf(data.PlayerId)
            };
        }

        _judgeEjection = false;
        _game = game;
        RefreshRoles();
    });

    [HarmonyPrefix, HarmonyPatch(typeof(GameManager), nameof(GameManager.RpcEndGame))]
    private static void OnGameEnd(GameOverReason endReason)
    {
        if (!GameEnd.IsSoloDecided) Finish(endReason.ToString(), data => GameEnd.WinsWithTeam(data, endReason));
    }

    /// <summary>Un camp gagne, mais l'hôte doit encore changer des rôles pour l'écran de fin.</summary>
    public static void FinishTeam(GameOverReason endReason) => Finish(endReason.ToString(), data => GameEnd.WinsWithTeam(data, endReason));

    /// <summary>Un Neutre gagne seul, ou un couple avec Cupidon : tous les autres ont perdu.</summary>
    public static void FinishSolo(List<byte> winners) => Finish(SoloWin, data => winners.Contains(data.PlayerId));

    private static void Finish(string reason, Func<NetworkedPlayerInfo, bool> hasWon) => Safely(() =>
    {
        if (_game == null) return;
        var game = _game;
        RefreshRoles();
        _game = null;

        foreach (var player in game.Players.Values)
        {
            player.InCouple = Couple.HasLeftCamp(player.Slot);
            var data = GameData.Instance.GetPlayerById(player.Slot);
            if (player.Left || data == null || data.Disconnected)
            {
                // Partir avant la fin est une défaite, même mort et même si son camp gagne. La base annule alors ses actions.
                player.Left = true;
                player.Won = false;
                player.Death ??= "left";
                continue;
            }

            player.Won = data.Role != null && hasWon(data);
            // Les tâches d'un imposteur sont fausses : elles ne comptent pas.
            if (player.Team == "crewmate") (player.TasksDone, player.TasksTotal) = TaskCount.Of(data);
        }

        game.IsTest = RankedMode.IsGameTest;
        if (RankedMode.IsGameRanked && LadderConfig.Enabled) LadderUploader.Save(game, reason);
        GameRecap.Build(game, reason == SoloWin);
    });

    // ---------------------------------------------------------------- réunions

    [HarmonyPostfix, HarmonyPatch(typeof(PlayerControl), nameof(PlayerControl.StartMeeting))]
    private static void OnMeetingCalled(PlayerControl __instance, NetworkedPlayerInfo target) => Safely(() =>
    {
        if (_game == null) return;
        _game.Meetings++;
        RefreshRoles();
        if (!_game.Players.TryGetValue(__instance.PlayerId, out var caller)) return;
        if (target == null) caller.Buzzes++;
        else caller.Reports++;
    });

    [HarmonyPostfix, HarmonyPatch(typeof(MeetingHud), nameof(MeetingHud.CastVote), typeof(PlayerId), typeof(PlayerId))]
    private static void OnVote(PlayerId srcPlayerId, PlayerId suspectPlayerId, bool __runOriginal)
    {
        if (!__runOriginal) return; // Vote annulé par un pouvoir : seul le vote suivant compte.
        var voter = srcPlayerId.Value;
        var suspect = suspectPlayerId.Value;
        Safely(() =>
        {
            if (_game == null || _game.Votes.Any(v => v.Meeting == _game.Meetings && v.Voter == voter)) return;
            if (_game.Players.TryGetValue(suspect, out var target))
                _game.Votes.Add((_game.Meetings, voter, suspect, target.Team, target.Role));
            else if (suspect == SkipVote)
                _game.Votes.Add((_game.Meetings, voter, null, null, null));
        });
    }

    // Le vote est rendu au joueur, par exemple si sa cible quitte la partie.
    [HarmonyPostfix, HarmonyPatch(typeof(MeetingHud), nameof(MeetingHud.ClearVote))]
    private static void OnVoteCleared(PlayerId voterIdToClear)
    {
        var voter = voterIdToClear.Value;
        Safely(() => _game?.Votes.RemoveAll(v => v.Meeting == _game.Meetings && v.Voter == voter));
    }

    [HarmonyPrefix, HarmonyPatch(typeof(ExileController), nameof(ExileController.BeginForGameplay))]
    private static void OnEjection(NetworkedPlayerInfo player, bool wasOverruled) => Safely(() =>
    {
        _judgeEjection = wasOverruled;
        if (_game == null || player == null || !_game.Players.TryGetValue(player.PlayerId, out var ejected)) return;

        if (!wasOverruled)
        {
            _game.Ejections.Add((_game.Meetings, ejected.Slot, ejected.Team));
            return;
        }

        // Verdict juste : la cible est éjectée. Verdict faux : c'est le Juge.
        if (JudgePower.VerdictOn(ejected.Slot) is not var (judge, target))
        {
            Plugin.Logger.LogWarning("Classement : verdict sans Juge connu, il ne sera pas compté.");
            return;
        }

        if (_game.Players.TryGetValue(target, out var judged)) _game.Verdicts.Add((judge, target, judged.Team));
    });

    // Plusieurs fonctions du mod écoutent déjà ce départ. La raison sert à comprendre un litige, elle ne change pas les points.
    [HarmonyPrefix, HarmonyPatch(typeof(AmongUsClient), nameof(AmongUsClient.OnPlayerLeft))]
    private static void OnPlayerLeft(InnerNet.ClientData data, DisconnectReasons reason) => Safely(() =>
    {
        if (_game == null || !GameState.InGame || data?.Character == null || !_game.Players.TryGetValue(data.Character.PlayerId, out var player)) return;
        player.Left = true;
        player.LeftReason = reason.ToString();
    });

    // ---------------------------------------------------------------- morts et tâches

    [HarmonyPrefix, HarmonyPatch(typeof(PlayerControl), nameof(PlayerControl.MurderPlayer))]
    private static void OnMurder(PlayerControl __instance, PlayerControl target, MurderResultFlags resultFlags) => Safely(() =>
    {
        if (_game == null || target == null || target.Data == null || target.Data.IsDead) return;
        if ((resultFlags & MurderResultFlags.Succeeded) == 0) return;
        RefreshRoles(); // Avant que le jeu ne remplace le rôle de la victime par « fantôme ».
        if (!_game.Players.TryGetValue(target.PlayerId, out var victim)) return;
        AddKill(Roles.KillPower.KillerId(__instance), victim, fromAfar: __instance.PlayerId == target.PlayerId, withoutBody: false);
    });

    /// <summary>Kill d'un pouvoir qui ne passe pas par <c>MurderPlayer</c>. À appeler juste avant la mort.</summary>
    public static void OnKillWithoutBody(byte killer, byte target) => Safely(() =>
    {
        if (_game == null) return;
        RefreshRoles();
        if (!_game.Players.TryGetValue(target, out var victim)) return;
        AddKill(killer, victim, fromAfar: true, withoutBody: true);
    });

    /// <summary>Il meurt avec son amoureux, sans tueur. À appeler juste avant la mort.</summary>
    public static void OnLoverDeath(byte victim) => LoverDeaths.Add(victim);

    private static void AddKill(byte killer, PlayerRecord victim, bool fromAfar, bool withoutBody)
    {
        if (LoverDeaths.Contains(victim.Slot)) return;
        var role = _game!.Players.TryGetValue(killer, out var player) ? player.Role : "";
        victim.KilledBy = killer;
        _game.Kills.Add((killer, victim.Slot, victim.Team, GameRecap.MannerOf(role, killer == victim.Slot, fromAfar, withoutBody)));
    }

    public static void OnGuess(byte guesser, bool isRight) => Safely(() =>
    {
        if (_game == null || !_game.Players.TryGetValue(guesser, out var player)) return;
        player.Guesses++;
        if (isRight) player.GuessesOk++;
    });

    [HarmonyPostfix, HarmonyPatch(typeof(PlayerControl), nameof(PlayerControl.Die))]
    private static void OnDeath(PlayerControl __instance, DeathReason reason) => Safely(() =>
    {
        if (_game == null || reason == DeathReason.Disconnect) return;
        if (!_game.Players.TryGetValue(__instance.PlayerId, out var player) || player.Death != null) return;

        var ejected = reason == DeathReason.Exile && !Roles.KillPower.IsKillingWithoutBody;
        player.Death = LoverDeaths.Contains(player.Slot) ? "other" : !ejected ? "kill" : _judgeEjection ? "judge" : "vote";
        // Une éjection appartient au tour qui vient de finir.
        player.DeathRound = ejected ? Math.Max(1, _game.Meetings) : _game.Meetings + 1;
        player.Lived = _game.Seconds;
        player.FirstDeath = _game.Players.Values.All(p => p == player || p.Death == null);
    });

    [HarmonyPostfix, HarmonyPatch(typeof(PlayerControl), nameof(PlayerControl.CompleteTask))]
    private static void OnTask(PlayerControl __instance) => Safely(() =>
    {
        if (_game == null || __instance.Data == null) return;
        if (!_game.Players.TryGetValue(__instance.PlayerId, out var player) || player.Team != "crewmate") return;
        // Noté à chaque tâche, pour ne rien perdre si le joueur part après sa mort.
        (player.TasksDone, player.TasksTotal) = TaskCount.Of(__instance.Data);
        if (player.TasksTotal > 0 && player.TasksDone >= player.TasksTotal) player.TaskTime ??= _game.Seconds;
    });

    // ---------------------------------------------------------------- outils

    /// <summary>Garde le dernier rôle connu de chaque joueur vivant.</summary>
    private static void RefreshRoles()
    {
        if (_game == null) return;
        foreach (var player in _game.Players.Values)
        {
            var data = GameData.Instance.GetPlayerById(player.Slot);
            if (player.FriendCode == "" && data != null) player.FriendCode = FriendCodeOf(data); // Il a pu arriver après le début.
            if (data == null || data.IsDead || data.Disconnected || data.Role == null) continue;
            var custom = CustomRoles.Of(player.Slot);
            player.Role = custom?.Id ?? (CustomRoles.IsConverted(player.Slot) ? "Impostor" : data.Role.Role.ToString());
            player.Team = custom?.Team == Team.Neutral ? "neutral" : CustomRoles.IsImpostor(data) ? "impostor" : "crewmate";
        }
    }

    /// <summary>Vide pour un invité : la base ne peut pas le classer.</summary>
    public static string FriendCodeOf(NetworkedPlayerInfo data)
    {
        if (!string.IsNullOrEmpty(data.FriendCode)) return data.FriendCode;
        try { return AmongUsClient.Instance.GetClientFromPlayerInfo(data)?.FriendCode ?? ""; }
        catch (Exception e)
        {
            Plugin.Logger.LogWarning($"Classement : code ami de {data.PlayerId} illisible. {e.Message}"); // Ne doit pas gêner le lancement.
            return "";
        }
    }

    /// <summary>Une erreur dans les stats ne doit jamais gêner la partie.</summary>
    private static void Safely(Action action)
    {
        try { action(); }
        catch (Exception e) { Plugin.Logger.LogError($"Classement : {e}"); }
    }
}
