using HarmonyLib;
using UnityEngine;

namespace EvenMoreRoles.Features;

/// <summary>
/// Une fois mort, la molette dézoome la caméra pour voir une plus grande partie de la carte.
/// Le zoom normal revient pendant les réunions, puis le zoom choisi est rétabli.
/// </summary>
[HarmonyPatch(typeof(HudManager), nameof(HudManager.Update))]
internal static class DeadZoom
{
    private const float NormalSize = 3f;
    private const float MaxSize = 12f;
    private const float Step = 1f;

    private static float _chosenSize = NormalSize;
    private static bool _applied;

    [HarmonyPostfix]
    private static void Update(HudManager __instance)
    {
        if (!GameState.InGame || !GameState.LocalPlayerIsDead)
        {
            _chosenSize = NormalSize;
            Restore(__instance);
            return;
        }

        if (MeetingHud.Instance != null || ExileController.Instance != null)
        {
            Restore(__instance);
            return;
        }

        if (CanUseWheel(__instance))
        {
            var wheel = Input.mouseScrollDelta.y;
            if (wheel != 0f) _chosenSize = Mathf.Clamp(_chosenSize - Mathf.Sign(wheel) * Step, NormalSize, MaxSize);
        }

        if (_chosenSize > NormalSize) Apply(__instance, _chosenSize);
        else Restore(__instance);
    }

    private static bool CanUseWheel(HudManager hud) =>
        Minigame.Instance == null
        && (MapBehaviour.Instance == null || !MapBehaviour.Instance.IsOpen)
        && !hud.Chat.IsOpenOrOpening;

    private static void Restore(HudManager hud)
    {
        if (!_applied) return;
        Apply(hud, NormalSize);
        _applied = false;
    }

    private static void Apply(HudManager hud, float size)
    {
        var camera = Camera.main;
        if (camera == null) return;
        _applied = true;
        if (Mathf.Approximately(camera.orthographicSize, size) && Mathf.Approximately(hud.UICamera.orthographicSize, size)) return;

        camera.orthographicSize = size;
        hud.UICamera.orthographicSize = size;
        // Replace les boutons sur les bords de l'écran après le changement de taille.
        ResolutionManager.ResolutionChanged.Invoke((float)Screen.width / Screen.height, Screen.width, Screen.height, Screen.fullScreen);
    }
}
