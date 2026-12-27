using System.Collections.Generic;
using HarmonyLib;
using InnerNet;
using UnityEngine;

namespace EvenMoreRoles.Chat;

/// <summary>
/// Accueil en trois messages privés, une fois par joueur et par lobby : le lobby est moddé, les rôles actifs, les commandes.
/// L'hôte les reçoit aussi, pour voir ce que voient les autres.
/// </summary>
[HarmonyPatch]
internal static class Welcome
{
    // Le nouveau venu doit d'abord avoir créé les personnages du lobby, sinon les messages se perdent.
    private const float LoadingTime = 3f;
    private const float TimeBetweenMessages = 1.5f;

    private const string Hello = "<b>Bienvenue !</b> Ce lobby est <b>moddé</b> : il ajoute des rôles à la partie. " +
        "Tu n'as <b>rien à installer</b> pour jouer.";

    private const string Commands = "Écris dans le chat :\n" +
        "<b>/role</b> : voir les rôles et add-ons actifs\n" +
        "<b>/role Conseillère</b> ou <b>/r conseillere</b> : voir la description d'un rôle\n" +
        "En réunion, écris plutôt <b>/cmd role Conseillère</b> : les autres joueurs ne verront pas ta question.";

    // Joueurs déjà vus dans ce lobby, et l'heure de leur accueil. Un joueur qui revient a un nouveau numéro.
    private static readonly Dictionary<int, float> GreetAt = new();
    private static readonly HashSet<int> Greeted = new();
    private static int _gameId;
    private static float _nextCheck;

    [HarmonyPostfix, HarmonyPatch(typeof(HudManager), nameof(HudManager.Update))]
    private static void Update()
    {
        if (Time.time < _nextCheck && _nextCheck - Time.time < 1f) return;
        _nextCheck = Time.time + 0.5f;
        if (!GameState.AmHost || LobbyBehaviour.Instance == null) return;

        if (_gameId != AmongUsClient.Instance.GameId)
        {
            _gameId = AmongUsClient.Instance.GameId;
            GreetAt.Clear();
            Greeted.Clear();
        }

        foreach (var client in AmongUsClient.Instance.allClients)
        {
            if (client == null || Greeted.Contains(client.Id) || !IsReady(client.Character)) continue;
            if (!GreetAt.TryGetValue(client.Id, out var time)) GreetAt[client.Id] = Time.time + LoadingTime;
            else if (Time.time >= time)
            {
                Greeted.Add(client.Id);
                Greet(client.Character);
            }
        }
    }

    private static void Greet(PlayerControl player)
    {
        ModMessage.SendPrivate(player, Plugin.Name, Hello);
        Later.Run(TimeBetweenMessages, () => SendIfHere(player, "Rôles actifs", RoleGuide.Composition()));
        Later.Run(TimeBetweenMessages * 2f, () => SendIfHere(player, "Commandes", Commands));
    }

    private static void SendIfHere(PlayerControl player, string title, string text)
    {
        if (IsReady(player)) ModMessage.SendPrivate(player, title, text);
    }

    private static bool IsReady(PlayerControl? player) =>
        player != null && player.Data != null && !player.Data.Disconnected && !string.IsNullOrEmpty(player.Data.PlayerName);
}
