using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace EvenMoreRoles.Features;

/// <summary>
/// Pendant le compte à rebours, le bouton « Démarrer » de l'hôte devient « Annuler (5) », en rouge.
/// </summary>
[HarmonyPatch(typeof(GameStartManager))]
internal static class CancelStart
{
    private static readonly Color CancelColor = new(0.85f, 0.15f, 0.15f, 1f);

    private static readonly List<(SpriteRenderer Renderer, Color Color)> NormalColors = new();
    private static GameStartManager? _changed;
    private static string _normalText = "";
    private static Vector3 _counterScale;
    private static int _shownSeconds;

    [HarmonyPrefix, HarmonyPatch(nameof(GameStartManager.BeginGame))]
    private static bool OnClick(GameStartManager __instance)
    {
        if (!GameState.AmHost || __instance.startState != GameStartManager.StartingStates.Countdown) return true;
        SoundManager.Instance.StopSound(__instance.gameStartSound);
        __instance.ResetStartState();
        return false;
    }

    [HarmonyPostfix, HarmonyPatch(nameof(GameStartManager.Update))]
    private static void Refresh(GameStartManager __instance)
    {
        var countdown = GameState.AmHost && __instance.startState == GameStartManager.StartingStates.Countdown;
        if (countdown) ShowCancel(__instance);
        else if (_changed == __instance) ShowStart(__instance);
    }

    private static void ShowCancel(GameStartManager manager)
    {
        var button = manager.StartButton;
        if (_changed != manager)
        {
            _changed = manager;
            _normalText = button.buttonText.text;
            _shownSeconds = -1;

            // Le compte à rebours du jeu est au même endroit que le bouton. Le désactiver relancerait son bruitage.
            _counterScale = manager.GameStartTextParent.transform.localScale;
            manager.GameStartTextParent.transform.localScale = Vector3.zero;

            NormalColors.Clear();
            foreach (var sprites in new[] { button.activeSprites, button.inactiveSprites })
            {
                var renderer = sprites == null ? null : sprites.GetComponent<SpriteRenderer>();
                if (renderer == null) continue;
                NormalColors.Add((renderer, renderer.color));
                renderer.color = CancelColor;
            }
        }

        if (!button.gameObject.activeSelf) button.gameObject.SetActive(true);
        var seconds = Mathf.Max(0, Mathf.CeilToInt(manager.countDownTimer));
        if (seconds == _shownSeconds) return;
        _shownSeconds = seconds;
        button.ChangeButtonText($"Annuler ({seconds})");
    }

    private static void ShowStart(GameStartManager manager)
    {
        _changed = null;
        manager.GameStartTextParent.transform.localScale = _counterScale;
        manager.StartButton.ChangeButtonText(_normalText);
        foreach (var (renderer, color) in NormalColors)
            if (renderer != null) renderer.color = color;

        // La partie se lance : il n'y a plus rien à annuler.
        if (manager.startState == GameStartManager.StartingStates.Starting) manager.StartButton.gameObject.SetActive(false);
    }
}
