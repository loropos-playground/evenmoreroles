using EvenMoreRoles.Settings;
using HarmonyLib;

namespace EvenMoreRoles.Features;

/// <summary>
/// Le jeu tire les panneaux de fils au hasard, puis les trie : l'ordre est toujours le même.
/// On les mélange à nouveau. Chaque joueur calcule son propre ordre, il lui faut donc le mod.
/// </summary>
[HarmonyPatch(typeof(NormalPlayerTask), nameof(NormalPlayerTask.Initialize))]
internal static class ShuffleWires
{
    [HarmonyPostfix]
    private static void Shuffle(NormalPlayerTask __instance)
    {
        if (__instance.TaskType != TaskTypes.FixWiring || !GameSettings.ShuffleWires.Enabled) return;
        var panels = __instance.Data;
        if (panels == null || panels.Length < 2) return;

        for (var i = panels.Length - 1; i > 0; i--)
        {
            var j = UnityEngine.Random.Range(0, i + 1);
            (panels[i], panels[j]) = (panels[j], panels[i]);
        }

        foreach (var console in ShipStatus.Instance.AllConsoles)
        {
            if (console.ConsoleId != panels[0] || !console.TaskTypes.Contains(TaskTypes.FixWiring)) continue;
            __instance.StartAt = console.Room;
            break;
        }
    }
}
