using System;
using System.Collections.Generic;
using System.Text;
using EvenMoreRoles.Features;
using EvenMoreRoles.Roles;
using EvenMoreRoles.Settings;
using HarmonyLib;

namespace EvenMoreRoles.Chat;

/// <summary>
/// Commandes du chat, pour tous les joueurs. L'hôte les lit et répond toujours en privé.
/// « ! » remplace « / » pour les joueurs dont un autre mod bloque les messages en « / ». Toute la table lit alors la question.
/// Avec « /cmd » devant, les serveurs officiels n'envoient le message qu'à l'hôte. Sans cela, tout le monde voit la question.
/// </summary>
[HarmonyPatch]
internal static class ChatCommands
{
    private const string PrivatePrefix = "/cmd";
    private const string TestCommand = "/test";
    private const string RollCommand = "/roll";

    private static readonly string[] TaskCommands = { "/task", "/tasks", "/tache", "/taches", "/tâche", "/tâches" };

    // Commandes des pouvoirs, avec leurs autres écritures.
    private static readonly Dictionary<string, string[]> PowerCommands = new()
    {
        ["guess"] = new[] { "/guess", "/devine", "/deviner" },
        ["recruit"] = new[] { "/recruit", "/recrute", "/recruter" }
    };

    /// <summary>Commandes reçues par l'hôte. Elles ne s'affichent pas chez lui.</summary>
    [HarmonyPrefix, HarmonyPatch(typeof(ChatController), nameof(ChatController.AddChat))]
    private static bool OnMessage(PlayerControl sourcePlayer, string chatText)
    {
        // Les réponses du mod passent aussi par ici : elles ne commencent jamais par « / ».
        if (!GameState.AmHost || sourcePlayer == null || sourcePlayer.AmOwner) return true;
        return !TryAnswer(sourcePlayer, chatText);
    }

    /// <summary>Commandes écrites par le joueur local.</summary>
    [HarmonyPrefix, HarmonyPatch(typeof(ChatController), nameof(ChatController.SendChat))]
    private static bool OnSend(ChatController __instance)
    {
        var field = __instance.freeChatField;
        if (__instance.quickChatField.Visible || !TryParse(field.Text, out _) && !TryParsePower(field.Text, out _, out _) && !IsTaskCommand(field.Text) && !IsTestCommand(field.Text) && !IsRollCommand(field.Text)) return true;

        if (IsTestCommand(field.Text))
        {
            TestRole.Choose(PlayerControl.LocalPlayer, WithoutPrefix(field.Text)[TestCommand.Length..].Trim());
            field.Clear();
            return false;
        }

        if (IsRollCommand(field.Text))
        {
            RankedMode.Reroll(PlayerControl.LocalPlayer);
            field.Clear();
            return false;
        }

        if (GameState.AmHost)
        {
            TryAnswer(PlayerControl.LocalPlayer, field.Text);
            field.Clear();
            return false;
        }

        // Avec le mod, la question reste privée sans avoir à écrire « /cmd ».
        var text = field.Text.Trim();
        if (IsShouted(text))
        {
            // Envoyée directement : un autre mod pourrait bloquer un message en « / » écrit dans le champ.
            PlayerControl.LocalPlayer.RpcSendChat(PrivatePrefix + " " + WithoutPrefix(text)[1..]);
            field.Clear();
            return false;
        }

        if (!StartsWithWord(text, PrivatePrefix)) field.textArea.SetText($"{PrivatePrefix} {text[1..]}", "");
        return true;
    }

    private static bool TryAnswer(PlayerControl player, string text)
    {
        if (TryParsePower(text, out var command, out var arguments))
        {
            // L'hôte n'envoie jamais ses commandes : les siennes restent privées.
            if (IsShouted(text) && !player.AmOwner)
            {
                ModMessage.SendPrivate(player, "Commande", $"Cette commande ne marche pas avec « ! » : toute la table la voit. Écris <b>/cmd {command}</b>.");
                return true;
            }

            MeetingCommandRole.Run(player, command, arguments);
            return true;
        }

        if (IsTaskCommand(text))
        {
            GhostTasks.Start(player);
            return true;
        }

        if (!TryParse(text, out var search)) return false;
        var (title, answer) = search == "" ? ("Rôles actifs", RoleGuide.Composition()) : RoleGuide.Describe(search, CustomRoles.Of(player.PlayerId));
        ModMessage.SendPrivate(player, title, answer);
        return true;
    }

    /// <summary>Reconnaît « /role », « /roles » et « /r », seuls ou suivis d'un nom de rôle.</summary>
    internal static bool TryParse(string? text, out string search)
    {
        search = "";
        text = WithoutPrefix(text);

        foreach (var command in new[] { "/role", "/roles", "/rôle", "/rôles", "/r" })
        {
            if (!StartsWithWord(text, command)) continue;
            search = text[command.Length..].Trim();
            return true;
        }

        return false;
    }

    // Seulement pour l'hôte : elle choisit son propre rôle.
    private static bool IsTestCommand(string? text) => GameState.AmHost && StartsWithWord(WithoutPrefix(text), TestCommand);

    // Seulement pour l'hôte : elle tire une autre composition Ranked.
    private static bool IsRollCommand(string? text) => GameState.AmHost && StartsWithWord(WithoutPrefix(text), RollCommand);

    private static bool IsTaskCommand(string? text)
    {
        text = WithoutPrefix(text);
        return Array.Exists(TaskCommands, command => StartsWithWord(text, command));
    }

    private static bool TryParsePower(string? text, out string command, out string arguments)
    {
        text = WithoutPrefix(text);
        foreach (var (name, words) in PowerCommands)
            foreach (var word in words)
            {
                if (!StartsWithWord(text, word)) continue;
                command = name;
                arguments = text[word.Length..].Trim();
                return true;
            }

        command = arguments = "";
        return false;
    }

    private static string WithoutPrefix(string? text)
    {
        text = text?.Trim().Normalize(NormalizationForm.FormC) ?? ""; // Certains claviers envoient l'accent à part.
        if (IsShouted(text)) text = "/" + text[1..];
        return StartsWithWord(text, PrivatePrefix) ? "/" + text[PrivatePrefix.Length..].TrimStart().TrimStart('/') : text;
    }

    private static bool IsShouted(string text) => text.TrimStart().StartsWith('!');

    private static bool StartsWithWord(string text, string word) =>
        text.StartsWith(word, StringComparison.OrdinalIgnoreCase) && (text.Length == word.Length || char.IsWhiteSpace(text[word.Length]));
}
