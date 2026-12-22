using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Text;
#if IL2CPP
using System.Text.Json;
#else
using Newtonsoft.Json;
using Newtonsoft.Json.Serialization;
#endif
using System.Threading.Tasks;
using HarmonyLib;

namespace EHR.Modules.Ladder;

/// <summary>
/// Collecte les résultats des parties classées (mode Standard) chez l'hôte,
/// les écrit en JSON puis les envoie au ladder Supabase.
/// </summary>
public static class LadderTracker
{
    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(15) };

    // Infos prises au début de la partie : un joueur qui se déconnecte n'a plus de PlayerControl à la fin.
    private static readonly Dictionary<byte, (string FriendCode, string Name)> StartInfo = [];
    private static DateTime _startedAt;
    private static bool _tracking;

    private static string PendingFolder => Path.Combine(LadderConfig.Folder, "pending");
    private static string SentFolder => Path.Combine(LadderConfig.Folder, "sent");

    /// <summary>Appelé au lancement de la partie (fin de l'intro).</summary>
    public static void OnGameStart()
    {
        StartInfo.Clear();
        _tracking = false;

        if (!AmongUsClient.Instance.AmHost || LadderConfig.Enabled?.Value != true || Options.CurrentGameMode != CustomGameMode.Standard) return;

        foreach (PlayerControl pc in Main.EnumeratePlayerControls())
        {
            if (pc.Is(CustomRoles.GM)) continue;
            StartInfo[pc.PlayerId] = (pc.FriendCode ?? string.Empty, pc.GetRealName());
        }

        _startedAt = DateTime.UtcNow;
        _tracking = StartInfo.Count >= LadderConfig.MinPlayers.Value;
        Logger.Info($"Partie classée : {_tracking} ({StartInfo.Count} joueurs)", "Ladder");
    }

    /// <summary>Appelé par CheckGameEndPatch, une fois les gagnants connus.</summary>
    public static void OnGameEnd(GameOverReason reason)
    {
        if (!_tracking) return;
        _tracking = false;

        try
        {
            LadderGame game = BuildRecord(reason);
            Save(game);
        }
        catch (Exception e) { Utils.ThrowException(e); }
    }

    private static LadderGame BuildRecord(GameOverReason reason)
    {
        HashSet<byte> winners = [.. CustomWinnerHolder.WinnerIds];

        foreach ((byte id, PlayerState state) in Main.PlayerStates)
        {
            if (CustomWinnerHolder.WinnerRoles.Contains(state.MainRole) || state.SubRoles.Any(CustomWinnerHolder.WinnerRoles.Contains))
                winners.Add(id);
        }

        var game = new LadderGame
        {
            MapId = Main.NormalOptions.MapId,
            StartedAt = _startedAt,
            EndedAt = DateTime.UtcNow,
            EndReason = $"{CustomWinnerHolder.WinnerTeam} ({reason})",
            Meetings = MeetingStates.MeetingNum
        };

        foreach ((byte id, (string friendCode, string name)) in StartInfo)
        {
            if (!Main.PlayerStates.TryGetValue(id, out PlayerState state)) continue;

            byte killerId = state.GetRealKiller();
            bool disconnected = state.deathReason == PlayerState.DeathReason.Disconnected;

            game.Players.Add(new LadderPlayer
            {
                PlayerId = id,
                FriendCode = friendCode,
                Name = name,
                Role = state.MainRole.ToString(),
                AddOns = state.SubRoles.Select(x => x.ToString()).ToList(),
                RoleHistory = state.RoleHistory.Select(x => x.ToString()).ToList(),
                Team = TeamOf(state.MainRole),
                Won = winners.Contains(id) && !disconnected,
                Survived = !state.IsDead,
                DeathReason = state.IsDead ? state.deathReason.ToString() : null,
                KilledBy = killerId != byte.MaxValue && killerId != id && StartInfo.TryGetValue(killerId, out var killer) ? killer.FriendCode : null,
                Kills = state.GetKillCount(),
                TasksDone = state.TaskState.HasTasks ? state.TaskState.CompletedTasksCount : 0,
                TasksTotal = state.TaskState.HasTasks ? Math.Max(state.TaskState.AllTasksCount, 0) : 0,
                Disconnected = disconnected
            });
        }

        return game;
    }

    private static string TeamOf(CustomRoles role)
    {
        return role.GetCustomRoleTypes() switch
        {
            CustomRoleTypes.Impostor => "impostor",
            CustomRoleTypes.Neutral => "neutral",
            CustomRoleTypes.Coven => "coven",
            _ => "crewmate"
        };
    }

    private static void Save(LadderGame game)
    {
        Directory.CreateDirectory(PendingFolder);
        string file = Path.Combine(PendingFolder, $"{game.EndedAt:yyyyMMdd-HHmmss}_{game.GameId}.json");
        File.WriteAllText(file, Serialize(game));
        Logger.Info($"Partie enregistrée : {file}", "Ladder");

        _ = Task.Run(FlushPendingAsync);
    }

    private static string Serialize(LadderGame game)
    {
#if IL2CPP
        return JsonSerializer.Serialize(game, new JsonSerializerOptions { WriteIndented = true, PropertyNamingPolicy = new SnakeCaseNamingPolicy() });
#else
        var settings = new JsonSerializerSettings
        {
            Formatting = Formatting.Indented,
            ContractResolver = new DefaultContractResolver { NamingStrategy = new SnakeCaseNamingStrategy() }
        };

        return JsonConvert.SerializeObject(game, settings);
#endif
    }

    /// <summary>Envoie toutes les parties en attente. Celles qui échouent seront renvoyées à la partie suivante.</summary>
    private static async Task FlushPendingAsync()
    {
        string url = LadderConfig.SupabaseUrl.Value.Trim().TrimEnd('/');
        string key = LadderConfig.SupabaseAnonKey.Value.Trim();
        if (string.IsNullOrEmpty(url) || string.IsNullOrEmpty(key)) return;

        Directory.CreateDirectory(SentFolder);

        foreach (string file in Directory.GetFiles(PendingFolder, "*.json"))
        {
            try
            {
                string payload = $"{{\"payload\":{File.ReadAllText(file)}}}";
                using var request = new HttpRequestMessage(HttpMethod.Post, $"{url}/rest/v1/rpc/submit_game");
                request.Content = new StringContent(payload, Encoding.UTF8, "application/json");
                // Les clés "publishable" de Supabase ne passent que par l'en-tête apikey (pas de Bearer).
                request.Headers.Add("apikey", key);

                using HttpResponseMessage response = await Http.SendAsync(request);

                if (!response.IsSuccessStatusCode)
                {
                    string body = await response.Content.ReadAsStringAsync();
                    Logger.Warn($"Supabase a refusé {Path.GetFileName(file)} ({(int)response.StatusCode}) : {body}", "Ladder");
                    continue;
                }

                string target = Path.Combine(SentFolder, Path.GetFileName(file));
                if (File.Exists(target)) File.Delete(target);
                File.Move(file, target);
                Logger.Info($"Partie envoyée au ladder : {Path.GetFileName(file)}", "Ladder");
            }
            catch (Exception e)
            {
                Logger.Warn($"Envoi au ladder impossible, nouvel essai à la prochaine partie : {e.Message}", "Ladder");
                return;
            }
        }
    }
}

#if IL2CPP
/// <summary>GameId -> game_id, pour coller aux colonnes Supabase.</summary>
internal sealed class SnakeCaseNamingPolicy : JsonNamingPolicy
{
    public override string ConvertName(string name)
    {
        var sb = new StringBuilder(name.Length + 4);

        for (int i = 0; i < name.Length; i++)
        {
            char c = name[i];
            if (char.IsUpper(c) && i > 0) sb.Append('_');
            sb.Append(char.ToLowerInvariant(c));
        }

        return sb.ToString();
    }
}
#endif

[HarmonyPatch(typeof(HudManager), nameof(HudManager.OnGameStart))]
internal static class LadderGameStartPatch
{
    public static void Postfix()
    {
        if (!GameStates.IsInGame) return;
        LadderTracker.OnGameStart();
    }
}
