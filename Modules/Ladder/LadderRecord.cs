using System;
using System.Collections.Generic;

namespace EHR.Modules.Ladder;

/// <summary>Résumé d'une partie, envoyé tel quel à la fonction Supabase submit_game (noms convertis en snake_case).</summary>
public sealed class LadderGame
{
    public Guid GameId { get; set; } = Guid.NewGuid();
    public string ModVersion { get; set; } = Main.PluginVersion;
    public int MapId { get; set; }
    public DateTime StartedAt { get; set; }
    public DateTime EndedAt { get; set; }
    public string EndReason { get; set; } = "";
    public int Meetings { get; set; }
    public List<LadderPlayer> Players { get; set; } = [];
}

public sealed class LadderPlayer
{
    public byte PlayerId { get; set; }
    public string FriendCode { get; set; } = "";
    public string Name { get; set; } = "";
    public string Role { get; set; } = "";
    public List<string> AddOns { get; set; } = [];
    public List<string> RoleHistory { get; set; } = [];

    /// <summary>crewmate, impostor, neutral ou coven.</summary>
    public string Team { get; set; } = "";
    public bool Won { get; set; }
    public bool Survived { get; set; }
    public string DeathReason { get; set; }
    public string KilledBy { get; set; }
    public int Kills { get; set; }
    public int TasksDone { get; set; }
    public int TasksTotal { get; set; }
    public bool Disconnected { get; set; }
}
