using System;
using HarmonyLib;
using Hazel;

namespace EvenMoreRoles;

/// <summary>
/// Messages de l'hôte vers les joueurs qui ont aussi le mod. Le jeu normal les ignore.
/// </summary>
[HarmonyPatch(typeof(PlayerControl), nameof(PlayerControl.HandleRpc))]
internal static class ModRpc
{
    private const byte CallId = 221;
    private const uint Signature = 0x454D5231; // « EMR1 » : évite de lire le message d'un autre mod.

    public enum Kind : byte
    {
        Settings,
        Vote,
        Roles,
        Note,
        MapPoint,
        Status,
        KillLabel,
        Follow,
        AddOns,
        MeetingPower,
        PetKill,
        PowerWait,
        Lovers,
        MarkButton
    }

    /// <param name="targetClientId">-1 pour tout le monde.</param>
    public static void SendFromHost(Kind kind, Action<MessageWriter> write, int targetClientId = -1)
    {
        var host = PlayerControl.LocalPlayer;
        if (host == null || !GameState.AmHost) return;
        var writer = AmongUsClient.Instance.StartRpcImmediately(host.NetId, CallId, SendOption.Reliable, targetClientId);
        writer.Write(Signature);
        writer.Write((byte)kind);
        write(writer);
        AmongUsClient.Instance.FinishRpcImmediately(writer);
    }

    [HarmonyPrefix]
    private static bool Receive(PlayerControl __instance, byte callId, MessageReader reader)
    {
        if (callId != CallId) return true;

        try
        {
            if (__instance.OwnerId != AmongUsClient.Instance.HostId || reader.ReadUInt32() != Signature) return false;
            switch ((Kind)reader.ReadByte())
            {
                case Kind.Settings:
                    Settings.GameSettings.Read(reader);
                    break;
                case Kind.Vote:
                    Features.LiveVotes.Add(reader.ReadByte(), reader.ReadByte());
                    break;
                case Kind.Roles:
                    Roles.CustomRoles.Read(reader);
                    break;
                case Kind.AddOns:
                    Roles.AddOns.Read(reader);
                    break;
                case Kind.Lovers:
                    Roles.Couple.Read(reader);
                    break;
                case Kind.MeetingPower:
                    Roles.MeetingButtons.Read(reader);
                    break;
                case Kind.PetKill:
                    Roles.PetKill.Read(reader);
                    break;
                case Kind.MarkButton:
                    Roles.MarkButton.Read(reader);
                    break;
                case Kind.PowerWait:
                    Roles.PowerWait.Show(reader.ReadBoolean());
                    break;
                case Kind.Note:
                    Roles.MeetingNotes.Add(reader.ReadByte(), reader.ReadString());
                    break;
                case Kind.Status:
                    Roles.StatusLine.Show(reader.ReadString());
                    break;
                case Kind.KillLabel:
                    Roles.KillPower.ShowLabel(reader.ReadString());
                    break;
                case Kind.Follow:
                    Roles.Penguin.Follow(reader.ReadByte());
                    break;
                case Kind.MapPoint:
                    Roles.MapPoints.Set(reader.ReadByte(), new UnityEngine.Vector2(reader.ReadSingle(), reader.ReadSingle()));
                    break;
            }
        }
        catch (Exception e)
        {
            Plugin.Logger.LogError(e);
        }

        return false;
    }
}
