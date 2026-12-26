using EvenMoreRoles.Settings;
using HarmonyLib;

namespace EvenMoreRoles.Features;

/// <summary>À la mort d'un joueur, l'hôte retire son pet pour tout le monde. Il revient au lobby.</summary>
[HarmonyPatch(typeof(PlayerControl), nameof(PlayerControl.Die))]
internal static class HideDeadPets
{
    [HarmonyPostfix]
    private static void OnDeath(PlayerControl __instance)
    {
        if (!GameState.AmHost || !GameState.InGame || !GameSettings.HideDeadPets.Enabled) return;
        Later.Run(0.5f, () =>
        {
            if (__instance == null || __instance.Data == null || !__instance.Data.IsDead || __instance.Data.Disconnected) return;
            __instance.RpcSetPet(PetData.EmptyId);
        });
    }
}
