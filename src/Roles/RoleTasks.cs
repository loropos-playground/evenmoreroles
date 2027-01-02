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

    private const float IntroMargin = 6f; // Les joueurs les plus lents finissent l'écran de début après l'hôte.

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

    /// <summary>Faux si ses tâches ne valent rien pour lui dans le camp des Coéquipiers : points, stats, /task.</summary>
    public static bool Count(byte playerId) => !Ignored.Contains(playerId) && !CustomRoles.IsConverted(playerId) && !Couple.HasLeftCamp(playerId) && CustomRoles.Of(playerId) is not { HasTasks: false };

    // Deux Coéquipiers en couple gardent leurs points de tâches, mais n'aident pas leur camp à gagner.
    private static bool HelpsCrew(byte playerId) => Count(playerId) && !Couple.Includes(playerId);

    /// <summary>
    /// Une seule tâche, courte si possible, pour un rôle qui n'en a pas de vraies : avec une liste vide, le jeu sans mod
    /// reste sur un écran noir au début de la partie.
    /// </summary>
    public static byte[] KeepOne(byte[] tasks)
    {
        if (tasks.Length <= 1) return tasks;
        var fast = tasks.Where(id => ShipStatus.Instance.GetTaskById(id) is { Length: NormalPlayerTask.TaskLength.Short }).ToList();
        return new[] { fast.Count > 0 ? fast[0] : tasks[0] };
    }

    // L'écran de début est passé chez tout le monde : la tâche qui l'empêchait de se bloquer peut partir.
    [HarmonyPostfix, HarmonyPatch(typeof(HudManager), nameof(HudManager.OnGameStart))]
    private static void OnIntroEnded()
    {
        if (!GameState.AmHost || !GameState.InGame) return;
        Later.Run(IntroMargin, () =>
        {
            foreach (var player in CustomRoles.Neutrals())
                if (CustomRoles.Of(player.PlayerId) is NeutralRole and not Taskito) Give(player, new byte[0]);
        });
    }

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

    /// <summary>Tâches courtes et communes de la carte, les courtes en premier.</summary>
    public static IEnumerable<NormalPlayerTask> FastTasks() => ShipStatus.Instance.ShortTasks.Concat(ShipStatus.Instance.CommonTasks);

    [HarmonyPostfix, HarmonyPatch(typeof(GameData), nameof(GameData.RecomputeTaskCounts))]
    private static void IgnoreTasks(GameData __instance)
    {
        if (!GameState.InGame || GameManager.Instance == null) return;
        var ignored = false;
        foreach (var data in __instance.AllPlayers)
        {
            if (data == null || data.Disconnected || data.Tasks == null || data.Role == null || !data.Role.TasksCountTowardProgress || HelpsCrew(data.PlayerId)) continue;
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
