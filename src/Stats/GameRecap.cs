using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using EvenMoreRoles.Chat;
using EvenMoreRoles.Roles;

namespace EvenMoreRoles.Stats;

/// <summary>
/// Résumé de la dernière partie, lu par tous au retour dans le lobby : les gagnants, les kills, puis les votes des Coéquipiers.
/// Il reste en mémoire jusqu'à la partie suivante, même pour une partie amicale : rien n'est écrit ni envoyé.
/// </summary>
internal static class GameRecap
{
    // Un message trop long serait difficile à lire : les lignes en trop partent dans un autre.
    private const int MaxLength = 450;

    private const string Jester = "jester";

    public static List<(string Title, string Text)> Messages { get; } = new();

    public static void Build(GameRecord game, bool isSolo)
    {
        Messages.Clear();
        Add("Fin de partie", Winners(game, isSolo));
        Add("Kills", Kills(game));
        Add("Votes des Coéquipiers", Votes(game));
    }

    private static void Add(string title, List<string> lines)
    {
        var text = "";
        foreach (var line in lines)
        {
            if (text != "" && text.Length + line.Length > MaxLength)
            {
                Messages.Add((title, text));
                text = "";
            }

            text += text == "" ? line : $"\n{line}";
        }

        if (text != "") Messages.Add((title, text));
    }

    private static List<string> Winners(GameRecord game, bool isSolo)
    {
        var winners = game.Players.Values.Where(player => player.Won).ToList();
        if (winners.Count == 0) return new List<string> { "Personne n'a gagné." };
        if (isSolo && winners.Count == 1) return new List<string> { $"{NameAndRole(winners[0])} a gagné seul." };
        if (isSolo) return winners.Select(NameAndRole).Prepend($"Le {Highlight.Bold("couple")} a gagné :").ToList();

        // Cupidon peut gagner avec les Imposteurs.
        var team = winners.Exists(player => TeamOf(player) == Team.Impostor) ? Team.Impostor : TeamOf(winners[0]);
        var lines = new List<string> { $"Les {Highlight.Paint(team == Team.Impostor ? "Imposteurs" : "Coéquipiers", team)} ont gagné :" };
        lines.AddRange(winners.Select(NameAndRole));
        return lines;
    }

    private static List<string> Kills(GameRecord game)
    {
        var lines = new List<string>();
        foreach (var kills in game.Kills.Where(kill => kill.Killer != kill.Victim).GroupBy(kill => kill.Killer).OrderByDescending(kills => kills.Count()))
        {
            if (!game.Players.TryGetValue(kills.Key, out var killer)) continue;
            var count = kills.Count();
            lines.Add($"{NameAndRole(killer)}, {count} kill{(count > 1 ? "s" : "")} : {string.Join(", ", kills.Select(kill => Victim(game, kill.Victim, kill.Manner)))}");
        }

        if (lines.Count == 0) lines.Add("Aucun kill.");
        // Un Devin qui se trompe, ou un Mercenaire trop lent : ce n'est le kill de personne.
        var alone = game.Kills.Where(kill => kill.Killer == kill.Victim).Select(kill => Victim(game, kill.Victim, kill.Manner)).ToList();
        if (alone.Count > 0) lines.Add($"Morts par leur faute : {string.Join(", ", alone)}");
        var lovers = game.Players.Values.Where(player => player.Death == "other").Select(PlainName).ToList();
        if (lovers.Count > 0) lines.Add($"Morts avec leur amoureux : {string.Join(", ", lovers)}");
        return lines;
    }

    private static string Victim(GameRecord game, byte victim, string manner) =>
        (game.Players.TryGetValue(victim, out var player) ? PlainName(player) : "?") + (manner == "" ? "" : $" ({manner})");

    /// <summary>Un bon vote vise un Imposteur ou un Neutre. Voter le Bouffon l'aide : ce n'en est pas un.</summary>
    private static List<string> Votes(GameRecord game)
    {
        var lines = new List<string>();
        foreach (var player in game.Players.Values.Where(player => TeamOf(player) == Team.Crewmate))
        {
            var votes = game.Votes.Where(vote => vote.Voter == player.Slot).ToList();
            if (votes.Count == 0) continue;
            var blank = votes.Count(vote => vote.Target == null);
            var cast = votes.Count - blank;
            var right = votes.Count(vote => vote.Target != null && vote.Team != "crewmate" && vote.Role != Jester);
            var parts = new List<string>();
            if (cast > 0) parts.Add($"{right}/{cast} {(right > 1 ? "bons" : "bon")}");
            if (blank > 0) parts.Add($"{blank} {(blank > 1 ? "blancs" : "blanc")}");
            lines.Add($"{Highlight.Bold(PlainName(player))} : {string.Join(", ", parts)}");
        }

        return lines;
    }

    /// <summary>Texte d'un kill par marque. La base, elle, reçoit un code fixe (<see cref="GameRecord"/>).</summary>
    public const string Mark = "marque";

    /// <summary>Façon de tuer à écrire après le nom de la victime, vide pour un kill normal.</summary>
    /// <param name="fromAfar">Le tueur n'a pas bougé : la victime est morte sur place.</param>
    public static string MannerOf(string role, bool isOwnFault, bool fromAfar, bool withoutBody) => (role, isOwnFault, withoutBody) switch
    {
        (_, true, true) => "s'est trompé de rôle",
        ("mercenary", true, _) => "temps écoulé",
        (_, true, _) => "",
        ("witch", _, true) => Mark,
        (_, _, true) => "rôle deviné",
        ("vampire", _, _) => "morsure",
        ("penguin", _, _) => "attrapé",
        ("deathtask", _, _) when fromAfar => "tâche non finie",
        _ => ""
    };

    private static string NameAndRole(PlayerRecord player) => $"{Highlight.Bold(PlainName(player))} ({Highlight.Paint(RoleName(player), TeamOf(player))})";

    private static string PlainName(PlayerRecord player) => Regex.Replace(player.Name, "<[^>]*>", "");

    private static Team TeamOf(PlayerRecord player) => player.Team switch
    {
        "impostor" => Team.Impostor,
        "neutral" => Team.Neutral,
        _ => Team.Crewmate
    };

    // Un rôle du mod est noté par son identifiant, un rôle du jeu par son nom anglais.
    private static string RoleName(PlayerRecord player)
    {
        if (Array.Find(CustomRoles.All, role => role.Id == player.Role) is { } custom) return custom.Name;
        if (player.Role == "Judge") return JudgePower.Name;
        return (TeamOf(player) == Team.Impostor ? BaseRole.Impostor : BaseRole.Crewmate).Name;
    }
}
