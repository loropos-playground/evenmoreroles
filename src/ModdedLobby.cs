using HarmonyLib;

namespace EvenMoreRoles;

/// <summary>
/// Déclare la partie comme moddée, comme le demandent les règles d'Innersloth :
/// numéro de version décalé de 25 en ligne, et tampon « mod » affiché en jeu.
/// </summary>
[HarmonyPatch]
internal static class ModdedLobby
{
    private const int ModdedRevisionOffset = 25;

    [HarmonyPostfix, HarmonyPatch(typeof(Constants), nameof(Constants.GetBroadcastVersion))]
    private static void MarkBroadcastVersion(ref int __result)
    {
        if (AmongUsClient.Instance == null || AmongUsClient.Instance.NetworkMode != NetworkModes.OnlineGame) return;
        if (__result % 50 < ModdedRevisionOffset) __result += ModdedRevisionOffset;
    }

    [HarmonyPrefix, HarmonyPatch(typeof(Constants), nameof(Constants.IsVersionModded))]
    private static bool MarkAsModded(ref bool __result)
    {
        __result = true;
        return false;
    }

    [HarmonyPostfix, HarmonyPatch(typeof(ModManager), nameof(ModManager.LateUpdate))]
    private static void ShowStamp(ModManager __instance) => __instance.ShowModStamp();
}
