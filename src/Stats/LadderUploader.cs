using System;
using System.Collections.Concurrent;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using EvenMoreRoles.Chat;
using HarmonyLib;

namespace EvenMoreRoles.Stats;

/// <summary>
/// Écrit chaque partie Ranked sur le PC de l'hôte, puis envoie celles qui sont classées.
/// Une partie d'essai (Ranked en mode test) est envoyée aussi, et la base la range à part. L'hôte lit le résultat dans le chat du lobby.
/// Sans clé d'hôte autorisé, aucune partie n'est classée ni envoyée.
/// Dossiers : « non-classees », « a-envoyer », « envoyees » et « refusees ».
/// </summary>
[HarmonyPatch]
internal static class LadderUploader
{
    private const float ReadingTime = 6f; // Après l'arrivée dans le lobby : le résumé de la partie passe d'abord.

    private static readonly ConcurrentQueue<string> Results = new(); // L'envoi ne se fait pas sur le fil du jeu.
    private static float? _lobbySince;

    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(15) };
    private static readonly SemaphoreSlim OneAtATime = new(1, 1);

    public static void Save(GameRecord game, string reason)
    {
        var isAuthorized = LadderConfig.HostKey != "";
        var ranked = isAuthorized && (game.IsTest || game.Players.Count >= LadderConfig.MinPlayers);
        var now = DateTime.UtcNow;
        var folder = Folder(ranked ? "a-envoyer" : "non-classees");
        var file = Path.Combine(folder, $"{now:yyyyMMdd-HHmmss}_{game.Id}.json");
        File.WriteAllText(file, game.ToJson(now, reason));
        Plugin.Logger.LogInfo($"Classement : partie {(game.IsTest ? "d'essai" : ranked ? "classée" : "non classée")} ({game.Players.Count} joueurs{(isAuthorized ? "" : ", hôte sans clé")}) enregistrée dans {file}");
        var guests = game.Players.Values.Where(player => player.FriendCode == "").ToList();
        if (guests.Count > 0) Plugin.Logger.LogInfo($"Classement : sans code ami, donc sans points : {string.Join(", ", guests.Select(player => player.Slot))}");
        if (ranked) _ = Task.Run(SendPending);
        else if (game.IsTest) Results.Enqueue("Partie d'essai non envoyée : ce PC n'a pas de clé d'hôte.");
    }

    /// <summary>Envoie aussi les parties restées en attente, de la plus ancienne à la plus récente.</summary>
    private static async Task SendPending()
    {
        if (LadderConfig.Url == "" || LadderConfig.Key == "") return;
        await OneAtATime.WaitAsync();
        try
        {
            var files = Directory.GetFiles(Folder("a-envoyer"), "*.json");
            Array.Sort(files, StringComparer.Ordinal);
            foreach (var file in files)
                if (!await Send(file)) return;
        }
        catch (Exception e)
        {
            Plugin.Logger.LogWarning($"Classement : envoi impossible, nouvel essai après la prochaine partie. {e.Message}");
            Results.Enqueue("Le site ne répond pas. La partie reste sur ton PC et repartira après la prochaine partie Ranked.");
        }
        finally
        {
            OneAtATime.Release();
        }
    }

    /// <returns>Faux si la base ne répond pas : les parties suivantes attendront, pour garder l'ordre.</returns>
    private static async Task<bool> Send(string file)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, $"{LadderConfig.Url}/rest/v1/rpc/submit_game");
        request.Headers.Add("apikey", LadderConfig.Key);
        request.Content = new StringContent($"{{\"payload\":{await File.ReadAllTextAsync(file)},\"host_key\":{JsonSerializer.Serialize(LadderConfig.HostKey)}}}", Encoding.UTF8, "application/json");

        using var response = await Http.SendAsync(request);
        var answer = await response.Content.ReadAsStringAsync();

        // 403 : clé d'hôte refusée. La partie attend une clé valable.
        // 400 : la base a lu la partie et la juge invalide, la renvoyer ne servirait à rien.
        if (!response.IsSuccessStatusCode && response.StatusCode != HttpStatusCode.BadRequest)
        {
            Plugin.Logger.LogWarning($"Classement : erreur {(int)response.StatusCode}, nouvel essai après la prochaine partie. {answer}");
            Results.Enqueue(response.StatusCode == HttpStatusCode.Forbidden
                ? "Ta clé d'hôte est refusée. La partie reste sur ton PC."
                : $"Erreur {(int)response.StatusCode} du site. La partie reste sur ton PC et repartira après la prochaine partie Ranked.");
            return false;
        }

        var isKept = response.IsSuccessStatusCode && !answer.Contains("unranked");
        Results.Enqueue(!isKept ? "La partie est arrivée, mais la base l'a refusée."
            : answer.Contains("ok_test") ? "Partie d'essai reçue. Elle est sur la page d'essai du site, hors du classement."
            : "Partie reçue. Le classement est à jour sur le site.");
        File.Move(file, Path.Combine(Folder(isKept ? "envoyees" : "refusees"), Path.GetFileName(file)), true);
        Plugin.Logger.LogInfo($"Classement : {Path.GetFileName(file)}, réponse {answer}");
        return true;
    }

    [HarmonyPostfix, HarmonyPatch(typeof(HudManager), nameof(HudManager.Update))]
    private static void TellHost()
    {
        var host = PlayerControl.LocalPlayer;
        if (!GameState.AmHost || LobbyBehaviour.Instance == null || host == null || host.Data == null)
        {
            _lobbySince = null;
            return;
        }

        _lobbySince ??= UnityEngine.Time.time;
        if (UnityEngine.Time.time > _lobbySince + ReadingTime && Results.TryDequeue(out var result)) ModMessage.SendPrivate(host, "Classement", result);
    }

    private static string Folder(string name) => Directory.CreateDirectory(Path.Combine(LadderConfig.Folder, name)).FullName;
}
