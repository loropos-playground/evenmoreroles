using System;
using System.Collections.Generic;
using System.Linq;
using MiraAPI.Events;
using MiraAPI.Events.Vanilla.Gameplay;
using MiraAPI.Events.Vanilla.Meeting;
using MiraAPI.Events.Vanilla.Player;
using MiraAPI.Roles;
using Reactor.Utilities;

namespace LadderMod.Stats;

/// <summary>
/// Collecte les stats de la partie, uniquement chez l'hôte (source de vérité),
/// puis les sauvegarde en JSON et les envoie à Supabase si c'est configuré.
/// </summary>
[RegisterEventContainer]
public static class GameStatsTracker
{
    private static GameRecord? _current;
    private static readonly Dictionary<byte, PlayerRecord> Players = [];

    private static bool Active => _current != null && AmongUsClient.Instance.AmHost && StatsConfig.Enabled.Value;

    [RegisterEvent]
    public static void OnIntroEnd(IntroEndEvent _)
    {
        _current = null;
        Players.Clear();

        if (!AmongUsClient.Instance.AmHost || !StatsConfig.Enabled.Value)
        {
            return;
        }

        _current = new GameRecord
        {
            StartedAt = DateTime.UtcNow,
            MapId = GameOptionsManager.Instance.CurrentGameOptions.MapId,
        };

        foreach (var info in GameData.Instance.AllPlayers.ToArray())
        {
            var record = new PlayerRecord
            {
                PlayerId = info.PlayerId,
                FriendCode = info.FriendCode ?? "",
                Name = info.PlayerName,
                TasksTotal = info.Tasks?.Count ?? 0,
            };
            UpdateRole(record, info.Role);
            Players[info.PlayerId] = record;
        }
    }

    [RegisterEvent]
    public static void OnSetRole(SetRoleEvent @event)
    {
        // Rôle changé en cours de partie (ex. Thief qui vole un rôle) : on garde le dernier.
        // Les rôles fantômes donnés à la mort sont ignorés.
        if (Active && !@event.Player.Data.IsDead && Players.TryGetValue(@event.Player.PlayerId, out var record))
        {
            UpdateRole(record, @event.Player.Data.Role);
        }
    }

    [RegisterEvent]
    public static void OnMurder(AfterMurderEvent @event)
    {
        if (!Active)
        {
            return;
        }

        if (@event.Source != @event.Target && Players.TryGetValue(@event.Source.PlayerId, out var killer))
        {
            killer.Kills++;
        }

        if (Players.TryGetValue(@event.Target.PlayerId, out var victim))
        {
            victim.KilledBy = @event.Source == @event.Target ? "suicide" : KillerId(@event.Source);
        }

        static string KillerId(PlayerControl source) => source.Data.FriendCode ?? source.Data.PlayerName;
    }

    [RegisterEvent]
    public static void OnTask(CompleteTaskEvent @event)
    {
        if (Active && Players.TryGetValue(@event.Player.PlayerId, out var record))
        {
            record.TasksDone++;
        }
    }

    [RegisterEvent]
    public static void OnEjection(EjectionEvent @event)
    {
        if (!Active)
        {
            return;
        }

        _current!.Meetings++;
        var exiled = @event.ExileController?.initData?.networkedPlayer;
        if (exiled != null && Players.TryGetValue(exiled.PlayerId, out var record))
        {
            record.Ejected = true;
        }
    }

    [RegisterEvent]
    public static void OnGameEnd(BeforeGameEndEvent @event)
    {
        if (!Active || @event.IsCancelled)
        {
            return;
        }

        var game = _current!;
        game.EndedAt = DateTime.UtcNow;
        game.EndReason = @event.Reason.ToString();

        foreach (var info in GameData.Instance.AllPlayers.ToArray())
        {
            if (!Players.TryGetValue(info.PlayerId, out var record))
            {
                continue;
            }

            record.Survived = !info.IsDead && !info.Disconnected;
            record.Disconnected = info.Disconnected;
            record.Won = info.Role != null && info.Role.DidWin(@event.Reason);
        }

        game.Players = [.. Players.Values];
        _current = null;

        try
        {
            StatsUploader.Save(game);
        }
        catch (Exception e)
        {
            Logger<LadderModPlugin>.Error($"Impossible d'enregistrer les stats : {e}");
        }
    }

    private static void UpdateRole(PlayerRecord record, RoleBehaviour? role)
    {
        if (role == null)
        {
            return;
        }

        if (role is ICustomRole custom)
        {
            record.Role = custom.IdPart;
            record.Team = custom.Team switch
            {
                ModdedRoleTeams.Impostor => "impostor",
                ModdedRoleTeams.Crewmate => "crewmate",
                _ => "neutral",
            };
        }
        else
        {
            record.Role = role.Role.ToString();
            record.Team = role.IsImpostor ? "impostor" : "crewmate";
        }
    }
}
