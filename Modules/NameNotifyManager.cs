using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using EHR.Modules;
using Hazel;
using UnityEngine;

namespace EHR;

public static class NameNotifyManager
{
    public static readonly Dictionary<byte, Dictionary<string, long>> Notifies = [];

    // Role reminders are shown under the role name, only while no notification is active
    private static readonly Dictionary<byte, (string Text, long ExpireTS)> Reminders = [];

    private static readonly StringBuilder Sb = new();
    private const int MaxCharsPerLine = 55;
    private static readonly Regex SizeTagRegex = new("</?size[^>]*>", RegexOptions.Compiled);
    private static readonly Regex LineBreakAfterColonRegex = new(@":\s*\n\s*", RegexOptions.Compiled);
    private static readonly Regex LineBreakRegex = new(@"\s*\n\s*", RegexOptions.Compiled);

    public static void Reset()
    {
        Notifies.Clear();
        Reminders.Clear();
    }

    /// <summary>
    ///     Stores a notification and makes it the most recent one of the player.
    /// </summary>
    /// <returns>Whether that same notification was already the one being displayed.</returns>
    public static bool AddNotify(byte playerId, string text, long expireTS, bool overrideAll)
    {
        Dictionary<string, long> updated = [];
        string last = null;

        if (!overrideAll && Notifies.TryGetValue(playerId, out Dictionary<string, long> current))
        {
            foreach ((string key, long value) in current)
            {
                last = key;
                if (key != text) updated[key] = value;
            }
        }

        // The dictionary is rebuilt each time so that its order is always from oldest to newest
        updated[text] = expireTS;
        Notifies[playerId] = updated;
        return last == text;
    }

    /// <summary>
    ///     Shows the player's short role description and remaining uses for a few seconds.
    /// </summary>
    public static void ShowRoleReminder(this PlayerControl pc, float time = 10f)
    {
        if (!Options.ChangeNameToRoleInfo.GetBool()) return;
        if (!pc) return;

        ShowReminder(pc, pc.GetRoleInfo() + Utils.GetAbilityStatusText(pc.PlayerId), time);
    }

    /// <summary>
    ///     Shows the role reminder to every living player, updating all names at once.
    /// </summary>
    public static void ShowRoleReminderToEveryone()
    {
        if (!AmongUsClient.Instance.AmHost || !Options.ChangeNameToRoleInfo.GetBool()) return;

        foreach (PlayerControl pc in Main.EnumerateAlivePlayerControls())
        {
            try { ShowReminder(pc, pc.GetRoleInfo() + Utils.GetAbilityStatusText(pc.PlayerId), 10f, false); }
            catch (Exception e) { Utils.ThrowException(e); }
        }

        Utils.NotifyRoles();
    }

    public static void ShowAbilityUsesReminder(this PlayerControl pc)
    {
        if (!pc || pc.IsModdedClient() || Reminders.ContainsKey(pc.PlayerId)) return;

        string status = Utils.GetAbilityStatusText(pc.PlayerId).Trim();
        if (status.Length > 0) ShowReminder(pc, $"{Translator.GetString("AbilityUsesReminder")} {status}", 4f);
    }

    private static void ShowReminder(PlayerControl pc, string text, float time, bool updateName = true)
    {
        if (!AmongUsClient.Instance.AmHost || Options.CurrentGameMode != CustomGameMode.Standard || !GameStates.IsInTask) return;
        if (!pc.IsAlive() || pc.IsNonHostModdedClient()) return;

        // Notifications hide the reminder, so its duration only starts once they are over
        long startTS = Utils.TimeStamp;

        if (Notifies.TryGetValue(pc.PlayerId, out Dictionary<string, long> notifies))
        {
            foreach (long expireTS in notifies.Values)
                startTS = Math.Max(startTS, expireTS);
        }

        Reminders[pc.PlayerId] = (text, startTS + (long)time);
        if (updateName) Utils.NotifyRoles(SpecifySeer: pc, SpecifyTarget: pc);
    }

    /// <summary>
    ///     Puts a text on a single small line, wrapping only if it is too long to be readable.
    /// </summary>
    private static string ToCompactLine(string text)
    {
        text = SizeTagRegex.Replace(text, string.Empty).Trim();
        text = LineBreakAfterColonRegex.Replace(text, ": ");
        text = LineBreakRegex.Replace(text, " · ");

        Sb.Clear().Append("<size=1.6><#ffffff>");
        int lineLength = 0;
        int lastSpace = -1;
        int lengthAtLastSpace = 0;
        bool inTag = false;

        foreach (char c in text)
        {
            if (c == '<') inTag = true;

            if (!inTag)
            {
                if (c == ' ')
                {
                    lastSpace = Sb.Length;
                    lengthAtLastSpace = lineLength;
                }

                lineLength++;
            }

            Sb.Append(c);
            if (c == '>') inTag = false;

            if (lineLength > MaxCharsPerLine && lastSpace != -1)
            {
                Sb[lastSpace] = '\n';
                lineLength -= lengthAtLastSpace + 1;
                lastSpace = -1;
            }
        }

        return Sb.Append("</color></size>").ToString();
    }

    public static void Notify(this PlayerControl pc, string text, float time = 6f, bool overrideAll = false, bool log = true, SendOption sendOption = SendOption.Reliable)
    {
        if (!AmongUsClient.Instance.AmHost || !pc) return;
        if (!GameStates.IsInTask) return;

        text = text.Trim();
        if (!text.Contains('#') && !text.Contains("<color=")) text = Utils.ColorString(Color.white, text);
        if (!text.Contains("<size=")) text = "<size=1.9>" + text + "</size>";

        long expireTS = Utils.TimeStamp + (long)time;
        byte pcId = pc.PlayerId;
        bool alreadyContainsKey = AddNotify(pcId, text, expireTS, overrideAll);

        if (pc.IsNonHostModdedClient()) SendRPC(pcId, text, expireTS, overrideAll, sendOption);

        if (alreadyContainsKey)
        {
            if (log) Logger.Info($"Extended name notify for {pc.GetNameWithRole()}: {text} ({time}s)", "Name Notify");
            return;
        }

        Utils.NotifyRoles(SpecifySeer: pc, SpecifyTarget: pc, SendOption: sendOption);
        if (log) Logger.Info($"New name notify for {pc.GetNameWithRole()}: {text} ({time}s)", "Name Notify");
    }

    public static void OnFixedUpdate()
    {
        if (!GameStates.IsInTask)
        {
            Reset();
            return;
        }
        
        if (!PerSecondUpdateScheduler.ShouldRunUpdate()) return;
        long now = Utils.TimeStamp;

        if (Reminders.Count > 0)
        {
            List<byte> expired = null;

            foreach ((byte id, (string _, long expireTS)) in Reminders)
            {
                if (expireTS > now) continue;
                expired ??= [];
                expired.Add(id);
            }

            if (expired != null)
            {
                foreach (byte id in expired) Reminders.Remove(id);

                PlayerControl single = expired.Count == 1 ? Utils.GetPlayerById(expired[0]) : null;

                if (single) Utils.NotifyRoles(SpecifySeer: single, SpecifyTarget: single);
                else Utils.NotifyRoles();
            }
        }

        if (Notifies.Count == 0) return;

        var notifyEnumerator = Notifies.GetEnumerator();
        while (notifyEnumerator.MoveNext())
        {
            (byte id, Dictionary<string, long> dict) = notifyEnumerator.Current;

            List<string> toRemove = null;
            var innerEnumerator = dict.GetEnumerator();

            while (innerEnumerator.MoveNext())
            {
                var innerCurrent = innerEnumerator.Current;
                if (innerCurrent.Value <= now)
                {
                    toRemove ??= [];
                    toRemove.Add(innerCurrent.Key);
                }
            }

            if (toRemove != null)
            {
                for (int index = 0; index < toRemove.Count; index++)
                    dict.Remove(toRemove[index]);
                
                if (!AmongUsClient.Instance.AmHost) continue;

                PlayerControl pc = Utils.GetPlayerById(id);
                Utils.NotifyRoles(SpecifySeer: pc, SpecifyTarget: pc);
            }
        }
    }

    public static bool GetNameNotify(PlayerControl player, out string name)
    {
        name = string.Empty;

        if (Notifies.TryGetValue(player.PlayerId, out var notifies) && notifies.Count > 0)
        {
            foreach (string text in notifies.Keys) name = text; // Only the most recent one is displayed
        }
        else if (player.IsAlive() && Reminders.TryGetValue(player.PlayerId, out var reminder)) name = reminder.Text;

        if (string.IsNullOrWhiteSpace(name)) return false;

        name = ToCompactLine(name);
        return true;
    }

    private static void SendRPC(byte playerId, string text, long expireTS, bool overrideAll, SendOption sendOption) // Only sent when adding a new notification
    {
        if (!AmongUsClient.Instance.AmHost) return;

        MessageWriter writer = AmongUsClient.Instance.StartRpcImmediately(PlayerControl.LocalPlayer.NetId, (byte)CustomRPC.SyncNameNotify, sendOption);
        writer.Write(playerId);
        writer.Write(text);
        writer.Write(expireTS.ToString());
        writer.Write(overrideAll);
        AmongUsClient.Instance.FinishRpcImmediately(writer);
    }

    public static void SendRPC(CustomRpcSender sender, PlayerControl player, string text, long expireTS, bool overrideAll)
    {
        if (!AmongUsClient.Instance.AmHost || player.OwnerId < 0) return;

        sender.AutoStartRpc(PlayerControl.LocalPlayer.NetId, (byte)CustomRPC.SyncNameNotify, sender.packed || sender.currentRpcTarget >= 0 ? player.OwnerId : -1);
        sender.Write(player.PlayerId);
        sender.Write(text);
        sender.Write(expireTS.ToString());
        sender.Write(overrideAll);
        sender.EndRpc();
    }

    public static void ReceiveRPC(MessageReader reader)
    {
        if (AmongUsClient.Instance.AmHost) return;

        byte playerId = reader.ReadByte();
        string text = reader.ReadString();
        long expireTS = long.Parse(reader.ReadString());
        bool overrideAll = reader.ReadBoolean();

        AddNotify(playerId, text, expireTS, overrideAll);

        Logger.Info($"New name notify for {Main.AllPlayerNames[playerId]}: {text} ({expireTS - Utils.TimeStamp}s)", "Name Notify");
    }
}