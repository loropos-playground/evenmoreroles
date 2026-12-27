using System.Collections;
using BepInEx.Unity.IL2CPP.Utils.Collections;
using HarmonyLib;
using UnityEngine;

namespace EvenMoreRoles.Features;

/// <summary>
/// Une fois mort, la molette dézoome la caméra pour voir une plus grande partie de la carte.
/// Le zoom normal revient pendant les réunions, puis le zoom choisi est rétabli.
/// </summary>
[HarmonyPatch]
internal static class DeadZoom
{
    private const float NormalSize = 3f;
    private const float MaxSize = 12f;
    private const float Step = 1f;

    private static float _chosenSize = NormalSize;
    private static bool _restoring;

    /// <summary>Taille à afficher maintenant.</summary>
    private static float Size { get; set; } = NormalSize;

    private static bool IsZoomed => Size > NormalSize;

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
    // Ne pas viser ArrowBehaviour.Update : trop courte, elle partage son adresse avec UploadHandler.get_data, et la patcher
    // vide le corps des requêtes du jeu, donc bloque la connexion au compte.
    [HarmonyPrefix, HarmonyPatch(typeof(ArrowBehaviour), nameof(ArrowBehaviour.UpdatePosition))]
    private static void BeforeArrow()
    {
        if (IsZoomed) SetCamera(Size);
    }

    [HarmonyPostfix, HarmonyPatch(typeof(ArrowBehaviour), nameof(ArrowBehaviour.UpdatePosition))]
    private static void AfterArrow()
    {
        if (IsZoomed) SetCamera(NormalSize);
    }

    private static void SetCamera(float size)
    {
        var camera = Camera.main;
        if (camera != null) camera.orthographicSize = size;
    }

    private static bool CanUseWheel(HudManager hud) =>
        Minigame.Instance == null
        && (MapBehaviour.Instance == null || !MapBehaviour.Instance.IsOpen)
        && !hud.Chat.IsOpenOrOpening;

    // Le dézoom n'existe que pendant le dessin de l'image, et seulement pour la caméra de la carte. Le jeu place l'interface
    // et lit les clics avec la taille de cette caméra : comme il la voit toujours normale, les boutons gardent leur taille.
    [HarmonyPostfix, HarmonyPatch(typeof(ModManager), nameof(ModManager.LateUpdate))]
    private static void BeforeDrawing(ModManager __instance)
    {
        if (!IsZoomed)
        {
            _restoring = false; // Un changement de scène a pu arrêter la remise à la normale.
            return;
        }

        SetCamera(Size);
        if (_restoring) return;
        _restoring = true;
        __instance.StartCoroutine(RestoreAfterDrawing().WrapToIl2Cpp());
    }

    private static IEnumerator RestoreAfterDrawing()
    {
        var endOfFrame = new WaitForEndOfFrame();
        do
        {
            yield return endOfFrame;
            SetCamera(NormalSize);
        } while (IsZoomed);

        _restoring = false;
    }
}
