using EvenMoreRoles.Settings;
using HarmonyLib;

namespace EvenMoreRoles.Features;

/// <summary>Durée du sabotage des réacteurs sur Polus. L'hôte tient le compte à rebours pour tout le lobby.</summary>
[HarmonyPatch(typeof(ReactorSystemType), nameof(ReactorSystemType.UpdateSystem))]
internal static class PolusReactor
{
    [HarmonyPrefix]
    private static void Before(ReactorSystemType __instance, out bool __state) => __state = __instance.IsActive;

    [HarmonyPostfix]
    private static void After(ReactorSystemType __instance, bool __state)
    {
        var justStarted = !__state && __instance.IsActive;
        if (!justStarted || !GameState.AmHost || ShipStatus.Instance.Type != ShipStatus.MapType.Pb) return;
        __instance.Countdown = GameSettings.PolusReactor.Value;
        __instance.IsDirty = true;
    }
}
