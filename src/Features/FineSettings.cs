using AmongUs.GameOptions;
using EvenMoreRoles.Settings;
using HarmonyLib;
using UnityEngine;

namespace EvenMoreRoles.Features;

/// <summary>
/// Réglages de base du jeu plus précis : vision et vitesse par 0,1, cooldown de kill par 0,5 s,
/// durées de réunion par 1 s, jusqu'à 8 tâches courtes. Maj + clic avance dix fois plus vite.
/// </summary>
[HarmonyPatch]
internal static class FineSettings
{
    private const int FastMultiplier = 10;
    private const int MaxShortTasks = 8;

    [HarmonyPrefix, HarmonyPatch(typeof(GameOptionsMenu), nameof(GameOptionsMenu.CreateSettings))]
    private static void RefineSteps()
    {
        foreach (var category in GameManager.Instance.GameSettingsList.AllCategories)
        foreach (var setting in category.AllGameSettings)
        {
            if (setting.Type == OptionTypes.Float) RefineFloat(setting.Cast<FloatGameSetting>());
            else if (setting.Type == OptionTypes.Int) RefineInt(setting.Cast<IntGameSetting>());
        }
    }

    private static void RefineFloat(FloatGameSetting setting)
    {
        switch (setting.OptionName)
        {
            case FloatOptionNames.CrewLightMod:
            case FloatOptionNames.ImpostorLightMod:
            case FloatOptionNames.PlayerSpeedMod:
                setting.Increment = 0.1f;
                setting.ValidRange = new FloatRange(0.1f, setting.ValidRange.max);
                break;
            case FloatOptionNames.KillCooldown:
                setting.Increment = 0.5f;
                break;
        }
    }

    private static void RefineInt(IntGameSetting setting)
    {
        switch (setting.OptionName)
        {
            case Int32OptionNames.EmergencyCooldown:
            case Int32OptionNames.DiscussionTime:
            case Int32OptionNames.VotingTime:
                setting.Increment = 1;
                break;
            case Int32OptionNames.NumShortTasks:
                setting.ValidRange = new IntRange(setting.ValidRange.min, MaxShortTasks);
                break;
        }
    }

    [HarmonyPrefix, HarmonyPatch(typeof(NumberOption), nameof(NumberOption.Increase))]
    private static bool Increase(NumberOption __instance) => Step(__instance, 1);

    [HarmonyPrefix, HarmonyPatch(typeof(NumberOption), nameof(NumberOption.Decrease))]
    private static bool Decrease(NumberOption __instance) => Step(__instance, -1);

    private static bool Step(NumberOption option, int direction)
    {
        if (RankedSettings.Locks(option)) return false;
        var step = option.Increment;
        if (step <= 0f) return true;

        var fast = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
        var target = option.Value + direction * step * (fast ? FastMultiplier : 1);

        // Recale sur un multiple du pas, sinon 0,1 + 0,1 + ... finit par afficher 0,70000005.
        target = Mathf.Round(target / step) * step;
        target = option.ValidRange.Clamp((float)System.Math.Round(target, 2));
        if (Mathf.Approximately(target, option.Value)) return false;

        option.Value = target;
        option.UpdateValue();
        option.OnValueChanged?.Invoke(option);
        option.AdjustButtonsActiveState();
        return false;
    }
}
