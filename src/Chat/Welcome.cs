using System.Collections.Generic;
using System.Text.RegularExpressions;
using HarmonyLib;
using InnerNet;
using UnityEngine;

namespace EvenMoreRoles.Chat;

/// <summary>
/// Accueil en trois messages privés, une fois par joueur et par lobby : le lobby est moddé, les rôles actifs, les commandes.
/// Au retour dans le lobby, chacun lit le résumé de la partie, puis la composition. Elle revient aussi 10 s après le dernier changement de l'hôte, ou au lancement.
/// L'hôte les reçoit aussi, pour voir ce que voient les autres.
/// </summary>
[HarmonyPatch]
internal static class Welcome
{
    // Le nouveau venu doit d'abord avoir créé les personnages du lobby, sinon les messages se perdent.
    private const float LoadingTime = 3f;
    private const float TimeBetweenMessages = 1.5f;

    // L'hôte change souvent plusieurs rôles de suite : on attend qu'il ait fini.
    private const float QuietTime = 10f;

    private const string Hello = "<b>Bienvenue !</b> Ce lobby est <b>moddé</b> : il ajoute des rôles à la partie. " +
        "Tu n'as <b>rien à installer</b> pour jouer.";

    private static string Commands => "Écris dans le chat :\n" +
        "<b>/role</b> : voir les rôles actifs\n" +
        "<b>/role Conseillère</b> ou <b>/r conseillere</b> : voir la description d'un rôle\n" +
        "En réunion, écris plutôt <b>/cmd role Conseillère</b> : les autres joueurs ne verront pas ta question." +
        (Settings.GameSettings.TaskCommand.Enabled ? "\n<b>/task</b> : une fois mort, valider tes tâches de Coéquipier sans les faire" : "") +
        $"\nSi un autre mod bloque « / », écris <b>!role</b>{(Settings.GameSettings.TaskCommand.Enabled ? " ou <b>!task</b>" : "")}.";

    // Par numéro de joueur dans le jeu. Un joueur qui part et revient en a un nouveau.
    private static readonly HashSet<int> Greeted = new();
    private static readonly Dictionary<int, float> ReadyAt = new();
    private static readonly Dictionary<int, string> KnownRoles = new(); // Rôles choisis au dernier envoi de la composition.
    private static string _chosen = "";
    private static float _changedAt;
    private static int _gameId;
    private static bool _inLobby;
    private static float _nextCheck;

    [HarmonyPostfix, HarmonyPatch(typeof(HudManager), nameof(HudManager.Update))]
    private static void Update()
    {
        if (Time.time < _nextCheck && _nextCheck - Time.time < 1f) return;
        _nextCheck = Time.time + 0.5f;

        var wasInLobby = _inLobby;
        _inLobby = GameState.AmHost && LobbyBehaviour.Instance != null;
        if (!_inLobby) return;
        if (!wasInLobby)
        {
            Roles.Loner.SetShownImpostors(System.Array.Empty<string>());
            Later.Run(LoadingTime, Settings.GameSettings.Send);
            ReadyAt.Clear();
            KnownRoles.Clear();
        }

        if (_gameId != AmongUsClient.Instance.GameId)
        {
            _gameId = AmongUsClient.Instance.GameId;
            ReadyAt.Clear();
            KnownRoles.Clear();
            Greeted.Clear();
        }

        var chosen = RoleGuide.ChosenRoles();
        if (chosen != _chosen)
        {
            _chosen = chosen;
            _changedAt = Time.time;
        }

        // Un joueur à la fois, pour ne pas tout envoyer d'un coup dans un lobby plein.
        foreach (var client in AmongUsClient.Instance.allClients)
        {
            if (client == null || !IsReady(client.Character)) continue;
            if (KnownRoles.TryGetValue(client.Id, out var known))
            {
                if (known == chosen || Time.time < _changedAt + QuietTime) continue;
                KnownRoles[client.Id] = chosen;
                SendComposition(client.Character);
                return;
            }

            if (!ReadyAt.TryGetValue(client.Id, out var time)) ReadyAt[client.Id] = Time.time + LoadingTime;
            else if (Time.time >= time)
            {
                KnownRoles[client.Id] = chosen;
                if (Greeted.Add(client.Id)) Greet(client.Character);
                else // De retour après une partie.
                {
                    var player = client.Character;
                    var delay = 0f;
                    foreach (var (title, text) in Stats.GameRecap.Messages)
                    {
                        Later.Run(delay, () => { if (IsReady(player)) ModMessage.SendPrivate(player, title, text); });
                        delay += TimeBetweenMessages;
                    }

                    Later.Run(delay, () => SendComposition(player));
                }

                return;
            }
        }
    }

    // L'hôte a pu changer la composition juste avant de lancer : chacun doit connaître celle de la partie qui commence.
    [HarmonyPostfix, HarmonyPatch(typeof(GameStartManager), nameof(GameStartManager.ReallyBegin))]
    private static void OnCountdown()
    {
        if (!_inLobby) return;
        var chosen = RoleGuide.ChosenRoles();
        var sent = 0;
        foreach (var client in AmongUsClient.Instance.allClients)
        {
            if (client == null || !KnownRoles.TryGetValue(client.Id, out var known) || known == chosen) continue;
            KnownRoles[client.Id] = chosen;
            var player = client.Character;
            Later.Run(0.2f * sent++, () => SendComposition(player));
        }
    }

    private static void Greet(PlayerControl player)
    {
        ModMessage.SendPrivate(player, Plugin.Name, Hello);
        Later.Run(TimeBetweenMessages, () => SendComposition(player));
        Later.Run(TimeBetweenMessages * 2f, () =>
        {
            if (IsReady(player)) ModMessage.SendPrivate(player, "Commandes", Commands);
        });
    }

    /// <summary>L'hôte lit tout de suite la composition qu'il vient de tirer. Elle ne lui est pas renvoyée avec celle des autres joueurs.</summary>
    public static void ShowToHost()
    {
        // Pas encore accueilli, ou de retour de partie : ses autres messages doivent encore partir.
        var host = AmongUsClient.Instance.ClientId;
        if (KnownRoles.ContainsKey(host)) KnownRoles[host] = RoleGuide.ChosenRoles();
        SendComposition(PlayerControl.LocalPlayer);
    }

    private static void SendComposition(PlayerControl player)
    {
        if (!IsReady(player)) return;
        var text = RoleGuide.Composition();
        ModMessage.SendPrivate(player, "Rôles actifs", text);
        // Une fois par annonce : le journal dit ce que les joueurs ont lu, et avec combien de joueurs présents.
        if (player.AmOwner) Plugin.Logger.LogInfo($"Composition annoncée à {Roles.CustomRoles.CountPlayers()} joueur(s) : {Regex.Replace(text, "<[^>]*>", "").Replace("\n", " / ")}");
    }

    private static bool IsReady(PlayerControl? player) =>
        player != null && player.Data != null && !player.Data.Disconnected && !string.IsNullOrEmpty(player.Data.PlayerName);
}
