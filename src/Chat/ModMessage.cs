using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Hazel;
using InnerNet;

namespace EvenMoreRoles.Chat;

/// <summary>
/// Messages du mod dans le chat, écrits par l'hôte et lisibles aussi sans le mod. Il y en a deux types :
/// privé, pour un seul joueur (réponse à une commande, pouvoir), et public, pour toute la table, si la fiche du rôle le dit.
/// Le jeu n'a pas de message système :
/// un joueur vivant prend le titre du message comme pseudo, le temps de l'envoi, et seulement pour le destinataire.
/// </summary>
internal static class ModMessage
{
    private const byte GameDataToAll = 5;
    private const byte GameDataTo = 6;
    private const byte DataFlag = 1;
    private const byte RpcFlag = 2;

    // Au-delà, les serveurs officiels peuvent refuser un message, qu'ils prennent pour un numéro de téléphone.
    private const int MaxDigits = 5;

    // Assez long pour que le premier envoi soit arrivé et lu.
    private const float NameCheckDelay = 1.5f;

    // Joueurs dont le pseudo a servi de titre chez un autre. Si son jeu n'a pas lu la fin de l'envoi, par exemple pendant un chargement,
    // il garde le titre à la place du pseudo : ces pseudos sont donc renvoyés plus tard, même s'ils semblent justes.
    private static readonly HashSet<(int Receiver, int Sender)> UsedNames = new();

    /// <summary>Vrai si ce joueur a pu garder le titre d'un message à la place du pseudo de l'autre.</summary>
    public static bool MayShowTitle(PlayerControl receiver, PlayerControl sender) => UsedNames.Contains((receiver.OwnerId, sender.OwnerId));

    /// <summary>Pseudo sans couleur ni mise en forme.</summary>
    public static string PlainName(PlayerControl player) => Regex.Replace(player.Data.PlayerName ?? "", "<[^>]*>", "");

    /// <summary>Message public, lu par tous les joueurs.</summary>
    public static void SendPublic(string title, string text)
    {
        // Un envoi par joueur : chacun doit retrouver ensuite le pseudo qu'il voyait avant.
        // Ils sont étalés, pour ne pas tout envoyer d'un coup dans une partie pleine.
        var sent = 0;
        foreach (var player in PlayerControl.AllPlayerControls)
        {
            Later.Run(0.1f * sent++, () =>
            {
                if (player != null && player.Data != null && !player.Data.Disconnected) SendPrivate(player, title, text);
            });
        }
    }

    /// <summary>Message privé, lu par un seul joueur.</summary>
    public static void SendPrivate(PlayerControl receiver, string title, string text)
    {
        if (!GameState.AmHost) return;
        var sender = FindSender(receiver);
        if (sender == null) return;
        text = LimitDigits(text);

        if (receiver.AmOwner)
        {
            ShowHere(sender, title, text);
            return;
        }

        // Un seul envoi pour les trois étapes : séparées, elles pourraient arriver dans le désordre.
        SendTo(receiver, writer =>
        {
            WriteName(writer, sender, $"<b>{title}</b>");
            WriteRpc(writer, sender, RpcCalls.SendChat, () => writer.Write(text));
            WriteName(writer, sender, Roles.RoleDisplay.NameSeenBy(sender, receiver));
        });
        Plugin.Logger.LogInfo($"Message : {Regex.Replace(title, "<[^>]*>", "")}, pour {receiver.PlayerId}, écrit par {sender.PlayerId}");
        UsedNames.Add((receiver.OwnerId, sender.OwnerId));
        Later.Run(NameCheckDelay, () =>
        {
            if (IsHere(receiver) && IsHere(sender)) SendName(receiver, sender, Roles.RoleDisplay.NameSeenBy(sender, receiver));
        });
    }

    private static bool IsHere(PlayerControl? player) => player != null && player.Data != null && !player.Data.Disconnected;

    /// <summary>Change le pseudo d'un joueur, pour un seul autre joueur.</summary>
    public static void SendName(PlayerControl receiver, PlayerControl player, string name) =>
        SendTo(receiver, writer => WriteName(writer, player, name));

    /// <summary>Change plusieurs pseudos, pour un seul joueur. Un paquet trop gros serait refusé : ils partent par petits groupes.</summary>
    public static void SendNames(PlayerControl receiver, System.Collections.Generic.List<(PlayerControl Player, string Name)> names)
    {
        foreach (var group in names.Chunk(6))
            SendTo(receiver, writer =>
            {
                foreach (var (player, name) in group) WriteName(writer, player, name);
            });
    }

    /// <summary>Envoie tout de suite à tous les fiches de joueurs qui attendent leur tour. Elles contiennent le vrai pseudo.</summary>
    public static void SendPendingData()
    {
        foreach (var data in GameData.Instance.AllPlayers)
        {
            if (data == null || !data.IsDirty) continue;
            var writer = MessageWriter.Get(SendOption.Reliable);
            writer.StartMessage(GameDataToAll);
            writer.Write(AmongUsClient.Instance.GameId);
            writer.StartMessage(DataFlag);
            writer.WritePacked(data.NetId);
            data.Serialize(writer, false);
            writer.EndMessage();
            writer.EndMessage();
            AmongUsClient.Instance.SendOrDisconnect(writer);
            writer.Recycle();
            data.ClearDirtyBits();
        }
    }

    // Les vivants ne voient pas les messages des morts : il faut un expéditeur vivant, l'hôte si possible.
    // Jamais le destinataire si possible : son jeu ne le prévient pas d'un message qu'il croit avoir écrit.
    private static PlayerControl? FindSender(PlayerControl receiver)
    {
        var host = PlayerControl.LocalPlayer;
        if (host != null && host.Data != null && !host.Data.IsDead) return host;
        PlayerControl? last = null;
        foreach (var player in PlayerControl.AllPlayerControls)
        {
            if (player == null || player.Data == null || player.Data.IsDead || player.Data.Disconnected) continue;
            if (player.PlayerId != receiver.PlayerId) return player;
            last = player;
        }

        return last;
    }

    private static void ShowHere(PlayerControl sender, string title, string text)
    {
        var outfit = sender.Data.DefaultOutfit;
        var name = outfit.PlayerName;
        try
        {
            outfit.PlayerName = $"<b>{title}</b>";
            HudManager.Instance.Chat.AddChat(sender, text, false);
        }
        finally
        {
            outfit.PlayerName = name;
        }
    }

    private static void SendTo(PlayerControl receiver, Action<MessageWriter> write)
    {
        var writer = MessageWriter.Get(SendOption.Reliable);
        writer.StartMessage(GameDataTo);
        writer.Write(AmongUsClient.Instance.GameId);
        writer.WritePacked(receiver.OwnerId);
        write(writer);
        writer.EndMessage();
        AmongUsClient.Instance.SendOrDisconnect(writer);
        writer.Recycle();
    }

    private static void WriteName(MessageWriter writer, PlayerControl player, string name) =>
        WriteRpc(writer, player, RpcCalls.SetName, () =>
        {
            writer.Write(player.Data.NetId);
            writer.Write(name);
        });

    private static void WriteRpc(MessageWriter writer, InnerNetObject from, RpcCalls call, Action writeContent)
    {
        writer.StartMessage(RpcFlag);
        writer.WritePacked(from.NetId);
        writer.Write((byte)call);
        writeContent();
        writer.EndMessage();
    }

    private static string LimitDigits(string text) => text.Count(c => c is >= '0' and <= '9') <= MaxDigits
        ? text
        : string.Concat(text.Select(c => c is >= '0' and <= '9' ? (char)('０' + (c - '0')) : c));
}
