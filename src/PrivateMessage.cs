using System;
using System.Linq;
using System.Text.RegularExpressions;
using Hazel;
using InnerNet;

namespace EvenMoreRoles;

/// <summary>
/// Messages de l'hôte qu'un seul joueur voit, même sans le mod. Le jeu n'a pas de message système :
/// un joueur vivant prend le titre du message comme pseudo, le temps de l'envoi, et seulement pour le destinataire.
/// </summary>
internal static class PrivateMessage
{
    private const byte GameDataTo = 6;
    private const byte RpcFlag = 2;

    // Au-delà, les serveurs officiels peuvent refuser un message, qu'ils prennent pour un numéro de téléphone.
    private const int MaxDigits = 5;

    /// <summary>Pseudo sans couleur ni mise en forme.</summary>
    public static string PlainName(PlayerControl player) => Regex.Replace(player.Data.PlayerName ?? "", "<[^>]*>", "");

    public static void Send(PlayerControl receiver, string title, string text)
    {
        if (!GameState.AmHost) return;
        var sender = FindSender();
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
    }

    /// <summary>Change le pseudo d'un joueur, pour un seul autre joueur.</summary>
    public static void SendName(PlayerControl receiver, PlayerControl player, string name) =>
        SendTo(receiver, writer => WriteName(writer, player, name));

    // Les vivants ne voient pas les messages des morts : il faut un expéditeur vivant, l'hôte si possible.
    private static PlayerControl? FindSender()
    {
        var host = PlayerControl.LocalPlayer;
        if (host != null && host.Data != null && !host.Data.IsDead) return host;
        foreach (var player in PlayerControl.AllPlayerControls)
            if (player != null && player.Data != null && !player.Data.IsDead && !player.Data.Disconnected) return player;
        return null;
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
