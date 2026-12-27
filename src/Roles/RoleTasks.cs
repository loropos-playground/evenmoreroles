using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using Il2CppInterop.Runtime.InteropTypes.Arrays;

namespace EvenMoreRoles.Roles;

/// <summary>Tâches des rôles qui n'en ont pas de vraies, ou qui en ont plus que les autres. Elles ne comptent pas pour les Coéquipiers.</summary>
[HarmonyPatch]
internal static class RoleTasks
{
    // Anciens Neutres devenus Coéquipiers sans vraies tâches.
    private static readonly HashSet<byte> Ignored = new();

    private static bool _giving;

    public static void OnGameStart() => Ignored.Clear();

    public static void Ignore(byte playerId) => Ignored.Add(playerId);

    /// <summary>Remplace les tâches d'un joueur pendant la partie, sans que son rôle les change.</summary>
    public static void Give(PlayerControl player, IEnumerable<byte> tasks)
    {
        _giving = true;
        try { player.Data.RpcSetTasks(new Il2CppStructArray<byte>(tasks.ToArray())); }
        finally { _giving = false; }
    }

    public static bool Count(byte playerId) => !Ignored.Contains(playerId) && CustomRoles.Of(playerId) is not { HasTasks: false };

    [HarmonyPrefix, HarmonyPatch(typeof(NetworkedPlayerInfo), nameof(NetworkedPlayerInfo.RpcSetTasks))]
    private static void ChangeTasks(NetworkedPlayerInfo __instance, ref Il2CppStructArray<byte> taskTypeIds)
    {
        if (!GameState.AmHost || _giving || CustomRoles.Of(__instance.PlayerId) is not { } role) return;
        var before = taskTypeIds.ToArray();
        var after = role.ChooseTasks(before);
        if (after != before) taskTypeIds = new Il2CppStructArray<byte>(after);
    }

    /// <summary>Des tâches au hasard, différentes de celles déjà données.</summary>
    public static IEnumerable<byte> Pick(IEnumerable<NormalPlayerTask> pool, int count, IEnumerable<byte> given)
    {
        var used = given.ToHashSet();
        return pool.Select(task => (byte)task.Index).Where(id => !used.Contains(id)).Distinct().OrderBy(_ => UnityEngine.Random.value).Take(count).ToList();
    }

    /// <summary>Tâches courtes et communes de la carte.</summary>
    public static IEnumerable<NormalPlayerTask> FastTasks() => ShipStatus.Instance.ShortTasks.Concat(ShipStatus.Instance.CommonTasks);

    [HarmonyPostfix, HarmonyPatch(typeof(GameData), nameof(GameData.RecomputeTaskCounts))]
    private static void IgnoreTasks(GameData __instance)
    {
        if (!GameState.InGame || GameManager.Instance == null) return;
        var ignored = false;
        foreach (var data in __instance.AllPlayers)
        {
            if (data == null || data.Disconnected || data.Tasks == null || data.Role == null || !data.Role.TasksCountTowardProgress || Count(data.PlayerId)) continue;
            if (data.IsDead && !GameManager.Instance.LogicOptions.GetGhostsDoTasks()) continue;
            ignored = true;
            foreach (var task in data.Tasks)
            {
                __instance.TotalTasks--;
                if (task.Complete) __instance.CompletedTasks--;
            }
        }

        // Sans aucune vraie tâche, 0 sur 0 serait une victoire des Coéquipiers.
        if (ignored && __instance.TotalTasks <= 0) (__instance.TotalTasks, __instance.CompletedTasks) = (1, 0);
    }
}
