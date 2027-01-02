using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;

namespace EvenMoreRoles.Stats;

/// <summary>Ce que l'on sait d'un joueur pendant la partie.</summary>
internal sealed class PlayerRecord
{
    public byte Slot;
    public string FriendCode = "";
    public string Name = "";
    public string Color = "";
    public string Role = "";
    public string Team = "crewmate";
    public string[] AddOns = Array.Empty<string>();
    public bool Won;
    public bool InCouple; // Amoureux qui ne gagnait plus avec son camp : la base lui applique le barème des Neutres.
    public bool Left; // Parti avant la fin, vivant ou mort.
    public string? LeftReason; // Raison donnée par le jeu, par exemple ExitGame.
    public string? Death; // kill, vote, judge, left, other (mort avec son amoureux) ; null = vivant
    public byte? KilledBy;
    public int? DeathRound;
    public int? Lived;
    public bool FirstDeath;
    public int TasksDone;
    public int TasksTotal;
    public int? TaskTime;
    public int Reports;
    public int Buzzes;
    public int Guesses; // Tentatives des Devins, et bonnes réponses.
    public int GuessesOk;
}

/// <summary>
/// Les faits bruts d'une partie. Les points ne sont pas calculés ici mais dans la base (supabase/schema.sql),
/// pour que le barème puisse changer sans réinstaller le mod.
/// Le camp d'une cible est noté au moment de l'action, car un rôle peut changer ensuite.
/// </summary>
internal sealed class GameRecord
{
    public readonly Guid Id = Guid.NewGuid();
    public readonly DateTime StartedAt = DateTime.UtcNow;
    public readonly Dictionary<byte, PlayerRecord> Players = new();
    public readonly List<(int Meeting, byte Voter, byte? Target, string? Team, string? Role)> Votes = new();
    public readonly List<(byte Killer, byte Victim, string VictimTeam, string Manner)> Kills = new();
    public readonly List<(int Meeting, byte Target, string Team)> Ejections = new();
    public readonly List<(byte Judge, byte Target, string Team)> Verdicts = new();
    public int MapId;
    public int Meetings;
    public bool IsTest; // Partie Ranked d'essai : la base la range à part du classement.

    public int Seconds => (int)(DateTime.UtcNow - StartedAt).TotalSeconds;

    public string ToJson(DateTime endedAt, string reason) => JsonSerializer.Serialize(new
    {
        game_id = Id,
        mod_version = Plugin.Version,
        test = IsTest,
        map_id = MapId,
        started_at = StartedAt,
        ended_at = endedAt,
        end_reason = reason,
        meetings = Meetings,
        players = Players.Values.Select(p => new
        {
            slot = p.Slot,
            friend_code = p.FriendCode,
            name = p.Name,
            color = p.Color,
            role = p.Role,
            team = p.Team,
            add_ons = p.AddOns,
            won = p.Won,
            couple = p.InCouple,
            left = p.Left,
            left_reason = p.LeftReason,
            death = p.Death,
            killed_by = p.KilledBy,
            death_round = p.DeathRound,
            lived = p.Lived,
            first_death = p.FirstDeath,
            tasks_done = p.TasksDone,
            tasks_total = p.TasksTotal,
            task_time = p.TaskTime,
            reports = p.Reports,
            buzzes = p.Buzzes,
            guesses = p.Guesses,
            guesses_ok = p.GuessesOk
        }),
        votes = Votes.Select(v => new { meeting = v.Meeting, voter = v.Voter, target = v.Target, target_team = v.Team, target_role = v.Role }),
        kills = Kills.Select(k => new { killer = k.Killer, victim = k.Victim, victim_team = k.VictimTeam, manner = k.Manner == GameRecap.Mark ? "mark" : null }),
        ejections = Ejections.Select(e => new { meeting = e.Meeting, target = e.Target, target_team = e.Team }),
        verdicts = Verdicts.Select(v => new { judge = v.Judge, target = v.Target, target_team = v.Team })
    }, new JsonSerializerOptions { WriteIndented = true });
}
