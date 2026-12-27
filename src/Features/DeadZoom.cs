using System;
using System.Collections;
using BepInEx.Unity.IL2CPP.Utils;
using HarmonyLib;
using Il2CppInterop.Runtime.Attributes;
using UnityEngine;

namespace EvenMoreRoles.Features;

/// <summary>
/// Une fois mort, la molette dézoome la caméra pour voir une plus grande partie de la carte.
/// Le zoom normal revient pendant les réunions, puis le zoom choisi est rétabli.
/// </summary>
[HarmonyPatch]
internal static class DeadZoom
{
    public const float NormalSize = 3f;
    private const float MaxSize = 12f;
    private const float Step = 1f;

    private static float _chosenSize = NormalSize;

    /// <summary>Taille à afficher maintenant.</summary>
    public static float Size { get; private set; } = NormalSize;

    public static bool IsZoomed => Size > NormalSize;

    [HarmonyPostfix, HarmonyPatch(typeof(HudManager), nameof(HudManager.Update))]
    private static void Update(HudManager __instance)
    {
        if (!GameState.InGame || !GameState.LocalPlayerIsDead)
        {
            Size = _chosenSize = NormalSize;
            return;
        }

        if (MeetingHud.Instance != null || ExileController.Instance != null)
        {
            Size = NormalSize;
            return;
        }

        if (CanUseWheel(__instance))
        {
            var wheel = Input.mouseScrollDelta.y;
            if (wheel != 0f) _chosenSize = Mathf.Clamp(_chosenSize - Mathf.Sign(wheel) * Step, NormalSize, MaxSize);
        }

        Size = _chosenSize;
    }

    // Les flèches doivent rester au bord de ce que le joueur voit vraiment.
    [HarmonyPrefix, HarmonyPatch(typeof(ArrowBehaviour), nameof(ArrowBehaviour.Update))]
    private static void BeforeArrow()
    {
        if (IsZoomed) SetCamera(Size);
    }

    [HarmonyPostfix, HarmonyPatch(typeof(ArrowBehaviour), nameof(ArrowBehaviour.Update))]
    private static void AfterArrow()
    {
        if (IsZoomed) SetCamera(NormalSize);
    }

    public static void SetCamera(float size)
    {
        var camera = Camera.main;
        if (camera != null) camera.orthographicSize = size;
    }

    private static bool CanUseWheel(HudManager hud) =>
        Minigame.Instance == null
        && (MapBehaviour.Instance == null || !MapBehaviour.Instance.IsOpen)
        && !hud.Chat.IsOpenOrOpening;
}

/// <summary>
/// Applique le dézoom seulement pendant le dessin de l'image, et seulement à la caméra de la carte. Le jeu place l'interface
/// et lit les clics avec la taille de cette caméra : comme il la voit toujours normale, les boutons gardent leur taille.
/// </summary>
internal sealed class DeadZoomCamera : MonoBehaviour
{
    private bool _running;

    public DeadZoomCamera(IntPtr pointer) : base(pointer) { }

    private void LateUpdate()
    {
        if (!DeadZoom.IsZoomed) return;
        DeadZoom.SetCamera(DeadZoom.Size);
        if (_running) return;
        _running = true;
        this.StartCoroutine(RestoreAfterDrawing());
    }

    [HideFromIl2Cpp]
    private IEnumerator RestoreAfterDrawing()
    {
        var endOfFrame = new WaitForEndOfFrame();
        do
        {
            yield return endOfFrame;
            DeadZoom.SetCamera(DeadZoom.NormalSize);
        } while (DeadZoom.IsZoomed);

        _running = false;
    }
}
