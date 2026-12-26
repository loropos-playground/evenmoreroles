using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace EvenMoreRoles;

/// <summary>Exécute une action après un délai, sur le fil du jeu. Tout est oublié au changement de partie.</summary>
[HarmonyPatch]
internal static class Later
{
    private static readonly List<(float Time, Action Action)> Pending = new();

    public static void Run(float seconds, Action action) => Pending.Add((Time.time + seconds, action));

    [HarmonyPostfix, HarmonyPatch(typeof(HudManager), nameof(HudManager.Update))]
    private static void Update()
    {
        for (var i = Pending.Count - 1; i >= 0; i--)
        {
            var (time, action) = Pending[i];
            if (Time.time < time) continue;
            Pending.RemoveAt(i);
            try { action(); }
            catch (Exception e) { Plugin.Logger.LogError(e); }
        }
    }

    [HarmonyPostfix, HarmonyPatch(typeof(HudManager), nameof(HudManager.Start))]
    private static void Clear() => Pending.Clear();
}
