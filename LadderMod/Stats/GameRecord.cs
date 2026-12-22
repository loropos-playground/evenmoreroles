using System;
using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace LadderMod.Stats;

/// <summary>
/// Résumé d'une partie, envoyé tel quel (JSON) à Supabase.
/// </summary>
public sealed class GameRecord
{
    [JsonPropertyName("game_id")]
    public Guid GameId { get; set; } = Guid.NewGuid();

    [JsonPropertyName("mod_version")]
    public string ModVersion { get; set; } = LadderModPlugin.Version;

    [JsonPropertyName("map_id")]
    public int MapId { get; set; }

    [JsonPropertyName("started_at")]
    public DateTime StartedAt { get; set; }

    [JsonPropertyName("ended_at")]
    public DateTime EndedAt { get; set; }

    [JsonPropertyName("end_reason")]
    public string EndReason { get; set; } = "";

    [JsonPropertyName("meetings")]
    public int Meetings { get; set; }

    [JsonPropertyName("players")]
    public List<PlayerRecord> Players { get; set; } = [];
}

public sealed class PlayerRecord
{
    [JsonPropertyName("player_id")]
    public byte PlayerId { get; set; }

    /// <summary>Identifiant stable du joueur pour le ladder.</summary>
    [JsonPropertyName("friend_code")]
    public string FriendCode { get; set; } = "";

    [JsonPropertyName("name")]
    public string Name { get; set; } = "";

    [JsonPropertyName("role")]
    public string Role { get; set; } = "";

    /// <summary>crewmate, impostor ou neutral.</summary>
    [JsonPropertyName("team")]
    public string Team { get; set; } = "";

    [JsonPropertyName("won")]
    public bool Won { get; set; }

    [JsonPropertyName("survived")]
    public bool Survived { get; set; }

    [JsonPropertyName("kills")]
    public int Kills { get; set; }

    [JsonPropertyName("tasks_done")]
    public int TasksDone { get; set; }

    [JsonPropertyName("tasks_total")]
    public int TasksTotal { get; set; }

    [JsonPropertyName("ejected")]
    public bool Ejected { get; set; }

    [JsonPropertyName("killed_by")]
    public string? KilledBy { get; set; }

    [JsonPropertyName("disconnected")]
    public bool Disconnected { get; set; }
}
