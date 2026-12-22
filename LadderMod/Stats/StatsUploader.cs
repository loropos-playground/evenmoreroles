using System;
using System.IO;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using Reactor.Utilities;

namespace LadderMod.Stats;

/// <summary>
/// Écrit chaque partie dans BepInEx/config/laddermod/games/ puis l'envoie à Supabase.
/// Les fichiers non envoyés restent dans "pending" et sont renvoyés à la partie suivante.
/// </summary>
public static class StatsUploader
{
    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(15) };
    private static readonly JsonSerializerOptions Json = new() { WriteIndented = true };

    private static string PendingFolder => Path.Combine(StatsConfig.LocalFolder, "pending");
    private static string SentFolder => Path.Combine(StatsConfig.LocalFolder, "sent");

    public static void Save(GameRecord game)
    {
        Directory.CreateDirectory(PendingFolder);
        var file = Path.Combine(PendingFolder, $"{game.EndedAt:yyyyMMdd-HHmmss}_{game.GameId}.json");
        File.WriteAllText(file, JsonSerializer.Serialize(game, Json));
        Logger<LadderModPlugin>.Info($"Stats de la partie enregistrées : {file}");

        _ = Task.Run(FlushPendingAsync);
    }

    private static async Task FlushPendingAsync()
    {
        var url = StatsConfig.SupabaseUrl.Value.TrimEnd('/');
        var key = StatsConfig.SupabaseAnonKey.Value;
        if (string.IsNullOrWhiteSpace(url) || string.IsNullOrWhiteSpace(key))
        {
            return;
        }

        Directory.CreateDirectory(SentFolder);
        foreach (var file in Directory.GetFiles(PendingFolder, "*.json"))
        {
            try
            {
                var payload = $"{{\"payload\":{await File.ReadAllTextAsync(file)}}}";
                using var request = new HttpRequestMessage(HttpMethod.Post, $"{url}/rest/v1/rpc/submit_game")
                {
                    Content = new StringContent(payload, Encoding.UTF8, "application/json"),
                };
                request.Headers.Add("apikey", key);
                request.Headers.Add("Authorization", $"Bearer {key}");

                using var response = await Http.SendAsync(request);
                if (!response.IsSuccessStatusCode)
                {
                    var body = await response.Content.ReadAsStringAsync();
                    Logger<LadderModPlugin>.Warning($"Supabase a refusé {Path.GetFileName(file)} ({(int)response.StatusCode}) : {body}");
                    continue;
                }

                File.Move(file, Path.Combine(SentFolder, Path.GetFileName(file)), overwrite: true);
                Logger<LadderModPlugin>.Info($"Stats envoyées au ladder : {Path.GetFileName(file)}");
            }
            catch (Exception e)
            {
                Logger<LadderModPlugin>.Warning($"Envoi au ladder impossible, nouvel essai à la prochaine partie : {e.Message}");
                return;
            }
        }
    }
}
