using System.Collections.Generic;
using System.Linq;
using AmongUs.GameOptions;
using EvenMoreRoles.Settings;
using HarmonyLib;

namespace EvenMoreRoles.Features;

/// <summary>
/// Les tâches communes rejoignent les autres : les fils chez les longues, le reste chez les courtes.
/// Chaque joueur tire ses tâches au hasard et garde le même nombre total de tâches.
/// L'hôte distribue les tâches : cela marche aussi pour les joueurs sans mod.
/// </summary>
[HarmonyPatch(typeof(ShipStatus), nameof(ShipStatus.Begin))]
internal static class MixCommonTasks
{
    [HarmonyPrefix]
    private static bool Distribute(ShipStatus __instance)
    {
        if (!GameState.AmHost || !GameSettings.MixCommonTasks.Enabled) return true;
        var options = GameOptionsManager.Instance.CurrentGameOptions;
        if (options.GameMode != GameModes.Normal) return true;

        // Les numéros de tâche sont ceux du jeu d'origine : c'est ce que les autres joueurs reçoivent.
        __instance.numScans = 0;
        __instance.AssignTaskIndexes();

        var longPool = __instance.LongTasks.ToList();
        var shortPool = __instance.ShortTasks.ToList();
        foreach (var task in __instance.CommonTasks)
            (task.TaskType == TaskTypes.FixWiring ? longPool : shortPool).Add(task);

        var longCount = options.GetInt(Int32OptionNames.NumLongTasks);
        var shortCount = options.GetInt(Int32OptionNames.NumShortTasks) + options.GetInt(Int32OptionNames.NumCommonTasks);
        if (longCount + shortCount == 0) shortCount = 1;

        foreach (var data in GameData.Instance.AllPlayers)
        {
            if (data == null || data.Object == null) continue;
            var dummy = data.Object.GetComponent<DummyBehaviour>();
            if (dummy != null && dummy.enabled) continue;

            var picked = new List<byte>();
            var usedTypes = new HashSet<TaskTypes>();
            Pick(longPool, longCount, picked, usedTypes);
            // S'il n'y a pas assez de tâches longues différentes, on complète avec des courtes.
            Pick(shortPool, longCount + shortCount - picked.Count, picked, usedTypes);
            // Si la carte n'a plus de tâche différente à donner, la même peut revenir à un autre endroit, comme dans le jeu.
            usedTypes.Clear();
            Pick(shortPool, longCount + shortCount - picked.Count, picked, usedTypes);
            data.RpcSetTasks(picked.ToArray());
        }

        PlayerControl.LocalPlayer.cosmetics.SetAsLocalPlayer();
        return false;
    }

    private static void Pick(List<NormalPlayerTask> pool, int count, List<byte> picked, HashSet<TaskTypes> usedTypes)
    {
        foreach (var task in pool.OrderBy(_ => UnityEngine.Random.value).ToList())
        {
            if (count <= 0) return;
            if (picked.Contains((byte)task.Index)) continue;
            if (!usedTypes.Add(task.TaskType)) continue;
            picked.Add((byte)task.Index);
            count--;
        }
    }
}
