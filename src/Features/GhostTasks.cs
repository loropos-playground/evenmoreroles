using System.Collections.Generic;
using System.Linq;
using EvenMoreRoles.Chat;
using EvenMoreRoles.Roles;
using EvenMoreRoles.Settings;
using HarmonyLib;
using Hazel;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using UnityEngine;

namespace EvenMoreRoles.Features;

/// <summary>
/// Commande /task : les tâches d'un Coéquipier mort se valident toutes seules, une toutes les 10 secondes, sauf pendant une réunion.
/// L'hôte les valide à sa place : cela marche aussi sans le mod.
/// </summary>
[HarmonyPatch]
internal static class GhostTasks
{
    private const float TimeBetweenTasks = 10f;
    private const string Title = "Tâches";
    private const float ClearDelay = 1f; // Le temps que sa dernière tâche soit cochée chez lui.

    private static readonly Dictionary<byte, float> Left = new(); // Temps restant avant la prochaine tâche de chaque joueur.

    [HarmonyPostfix, HarmonyPatch(typeof(ShipStatus), nameof(ShipStatus.Start))]
    private static void OnGameStart() => Left.Clear();

    /// <summary>Un joueur a écrit la commande. L'hôte lui répond en privé.</summary>
    public static void Start(PlayerControl player) => ModMessage.SendPrivate(player, Title, Answer(player));

    private static string Answer(PlayerControl player)
    {
        if (!GameSettings.TaskCommand.Enabled) return "Cette commande est désactivée dans ce lobby.";
        if (!GameState.InGame) return "Cette commande sert pendant la partie, une fois mort.";
        if (!player.Data.IsDead) return "Tu dois être mort pour utiliser cette commande.";
        if (!HasTasks(player)) return "Tu n'as pas de tâches à valider.";

        var (done, total) = TaskCount.Of(player.Data);
        if (done >= total) return "Toutes tes tâches sont déjà validées.";
        if (Left.TryAdd(player.PlayerId, TimeBetweenTasks)) Plugin.Logger.LogInfo($"Tâches : {player.PlayerId} utilise /task, {done}/{total}");
        return $"Tes tâches se valident toutes seules, une toutes les {TimeBetweenTasks:0} secondes hors réunion. Tu en es à {done}/{total}.";
    }

    private static bool HasTasks(PlayerControl player) => CustomRoles.TeamOf(player.Data) == Team.Crewmate && TaskCount.Of(player.Data).Total > 0;

    [HarmonyPostfix, HarmonyPatch(typeof(HudManager), nameof(HudManager.Update))]
    private static void Update()
    {
        if (Left.Count == 0 || !GameState.AmHost || !GameState.InGame || MeetingHud.Instance != null || StatusLine.IsPaused) return;
        foreach (var id in Left.Keys.ToList())
        {
            Left[id] -= Time.deltaTime;
            if (Left[id] > 0f) continue;
            Left[id] = TimeBetweenTasks;
            if (!CompleteOne(id)) Left.Remove(id);
        }
    }

    /// <summary>Valide une tâche. Faux s'il n'en reste plus après elle.</summary>
    private static bool CompleteOne(byte id)
    {
        var data = GameData.Instance.GetPlayerById(id);
        if (data == null || data.Disconnected || data.Object == null || !data.IsDead || data.Tasks == null) return false;

        NetworkedPlayerInfo.TaskInfo? next = null;
        foreach (var task in data.Tasks)
        {
            if (task.Complete) continue;
            next = task;
            break;
        }

        if (next == null) return false; // Il a fini les dernières lui-même.
        data.Object.RpcCompleteTask(next.Id);
        if (!next.Complete)
        {
            Plugin.Logger.LogError($"Tâches : la tâche {next.Id} de {id} n'a pas été validée");
            return false;
        }

        var (done, total) = TaskCount.Of(data);
        Plugin.Logger.LogInfo($"Tâches : {id} en est à {done}/{total}");
        if (done < total) return true;
        ModMessage.SendPrivate(data.Object, Title, "Toutes tes tâches sont validées.");
        if (!data.Object.AmOwner) Later.Run(ClearDelay, () => { if (data != null && !data.Disconnected && data.Object != null && GameState.InGame) EmptyList(data); });
        return false;
    }

    // Sans le mod, un point de tâche peut rester sur sa carte. Lui seul reçoit une liste vide : chez l'hôte, ses tâches restent validées et comptées.
    private static void EmptyList(NetworkedPlayerInfo data)
    {
        var writer = AmongUsClient.Instance.StartRpcImmediately(data.NetId, (byte)RpcCalls.SetTasks, SendOption.Reliable, data.Object.OwnerId);
        writer.WriteBytesAndSize(new Il2CppStructArray<byte>(0));
        AmongUsClient.Instance.FinishRpcImmediately(writer);
    }

    // Avec le mod, l'hôte compris : la carte d'un mort qui a tout fini ne montre plus aucune tâche.
    [HarmonyPostfix, HarmonyPatch(typeof(HudManager), nameof(HudManager.Update))]
    private static void HideDoneTasks()
    {
        var map = MapBehaviour.Instance;
        if (map == null || !map.IsOpen || !GameState.InGame || !GameState.LocalPlayerIsDead || Sabotages.IsAnyActive()) return;
        if (map.taskOverlay == null || !map.taskOverlay.gameObject.activeSelf) return;
        var (done, total) = TaskCount.All(PlayerControl.LocalPlayer.Data);
        if (total > 0 && done >= total) map.taskOverlay.Hide();
    }
}
