using System.Collections.Generic;
using AmongUs.GameOptions;
using HarmonyLib;
using UnityEngine;

namespace EvenMoreRoles.Settings;

/// <summary>
/// Ajoute les catégories du mod (réglages généraux, puis une par rôle) au-dessus des réglages du jeu,
/// dans le menu de l'hôte et dans le panneau du lobby. Les positions suivent celles du menu d'origine.
/// </summary>
[HarmonyPatch]
internal static class SettingsMenu
{
    private const string NamePrefix = "EMR_";
    private const int MenuMask = 20;
    private const int PaneMask = 61;
    private const float PaneRow = 0.85f;

    private static readonly Dictionary<string, BaseGameSetting> MenuData = new();

    private static bool IsNormalMode => GameOptionsManager.Instance.CurrentGameOptions.GameMode == GameModes.Normal;

    [HarmonyPostfix, HarmonyPatch(typeof(GameOptionsMenu), nameof(GameOptionsMenu.CreateSettings))]
    private static void AddToMenu(GameOptionsMenu __instance)
    {
        if (!IsNormalMode) return;

        // On prend la place de la première catégorie, sous le choix de la carte, et on descend les réglages du jeu.
        var height = 0.63f * GameSettings.Sections.Length + 0.45f * GameSettings.All.Length;
        var y = MoveDown(__instance, height);

        foreach (var (title, settings) in GameSettings.Sections)
        {
            var header = Object.Instantiate(__instance.categoryHeaderOrigin, Vector3.zero, Quaternion.identity, __instance.settingsContainer);
            header.SetHeader(StringNames.GameSettings, MenuMask);
            header.Title.SetText(title);
            header.transform.localScale = Vector3.one * 0.63f;
            header.transform.localPosition = new Vector3(-0.903f, y, -2f);
            y -= 0.63f;

            foreach (var setting in settings)
            {
                OptionBehaviour option;
                if (setting.IsToggle)
                {
                    var toggle = Object.Instantiate(__instance.checkboxOrigin, Vector3.zero, Quaternion.identity, __instance.settingsContainer);
                    SetUpOption(toggle, setting, __instance);
                    toggle.TitleText.SetText(setting.Title);
                    toggle.CheckMark.enabled = setting.Enabled;
                    option = toggle;
                }
                else
                {
                    var number = Object.Instantiate(__instance.numberOptionOrigin, Vector3.zero, Quaternion.identity, __instance.settingsContainer);
                    SetUpOption(number, setting, __instance);
                    number.TitleText.SetText(setting.Title);
                    number.Value = setting.Value;
                    number.AdjustButtonsActiveState();
                    option = number;
                }

                option.transform.localPosition = new Vector3(0.952f, y, -2f);
                __instance.Children.Add(option);
                foreach (var element in option.GetComponentsInChildren<UiElement>()) __instance.ControllerSelectable.Add(element);
                y -= 0.45f;
            }
        }

        __instance.scrollBar.SetYBoundsMax(__instance.scrollBar.ContentYBounds.max + height);
        Plugin.Logger.LogInfo($"Menu du lobby : {GameSettings.All.Length} réglages ajoutés");
    }

    /// <summary>Descend les catégories et les réglages du jeu. Renvoie la hauteur qu'avait la première catégorie.</summary>
    private static float MoveDown(GameOptionsMenu menu, float height)
    {
        var top = float.MinValue;
        for (var i = 0; i < menu.settingsContainer.childCount; i++)
        {
            var child = menu.settingsContainer.GetChild(i);
            var isHeader = child.GetComponent<CategoryHeaderMasked>() != null;
            if (!isHeader && child.GetComponent<OptionBehaviour>() == null) continue;
            if (child == menu.MapPicker.transform) continue;

            if (isHeader) top = Mathf.Max(top, child.localPosition.y);
            child.localPosition += Vector3.down * height;
        }

        return top > float.MinValue ? top : 0.713f;
    }

    private static void SetUpOption(OptionBehaviour option, Setting setting, GameOptionsMenu menu)
    {
        option.name = NamePrefix + setting.Key;
        option.SetClickMask(menu.ButtonClickMask);
        option.SetUpFromData(GetMenuData(setting), MenuMask);
    }

    private static BaseGameSetting GetMenuData(Setting setting)
    {
        if (MenuData.TryGetValue(setting.Key, out var data) && data != null) return data;

        if (setting.IsToggle)
        {
            var toggle = ScriptableObject.CreateInstance<CheckboxGameSetting>();
            toggle.Type = OptionTypes.Checkbox;
            toggle.OptionName = BoolOptionNames.Invalid;
            data = toggle;
        }
        else
        {
            var number = ScriptableObject.CreateInstance<FloatGameSetting>();
            number.Type = OptionTypes.Float;
            number.OptionName = FloatOptionNames.Invalid;
            number.Value = setting.Value;
            number.Increment = setting.Step;
            number.ValidRange = new FloatRange(setting.Min, setting.Max);
            number.FormatString = setting.Format;
            number.SuffixType = NumberSuffixes.None;
            data = number;
        }

        data.name = NamePrefix + setting.Key;
        data.Title = StringNames.None;
        data.hideFlags = HideFlags.HideAndDontSave;
        return MenuData[setting.Key] = data;
    }

    private static Setting? Find(OptionBehaviour option)
    {
        var name = option.name;
        if (!name.StartsWith(NamePrefix)) return null;
        foreach (var setting in GameSettings.All)
            if (name == NamePrefix + setting.Key) return setting;
        return null;
    }

    // Le jeu chercherait nos réglages parmi les siens : on l'en empêche et on enregistre nous-mêmes.

    [HarmonyPrefix, HarmonyPatch(typeof(ToggleOption), nameof(ToggleOption.Initialize))]
    private static bool InitializeToggle(ToggleOption __instance) => Find(__instance) == null;

    [HarmonyPrefix, HarmonyPatch(typeof(NumberOption), nameof(NumberOption.Initialize))]
    private static bool InitializeNumber(NumberOption __instance) => Find(__instance) == null;

    [HarmonyPrefix, HarmonyPatch(typeof(ToggleOption), nameof(ToggleOption.UpdateValue))]
    private static bool UpdateToggle(ToggleOption __instance) => Find(__instance) == null;

    [HarmonyPrefix, HarmonyPatch(typeof(NumberOption), nameof(NumberOption.UpdateValue))]
    private static bool UpdateNumber(NumberOption __instance) => Find(__instance) == null;

    [HarmonyPrefix, HarmonyPatch(typeof(GameOptionsMenu), nameof(GameOptionsMenu.ValueChanged))]
    private static bool ValueChanged(OptionBehaviour option)
    {
        var setting = Find(option);
        if (setting == null) return true;
        setting.Save(setting.IsToggle ? option.GetBool() ? 1f : 0f : option.GetFloat());
        GameSettings.Send();
        return false;
    }

    [HarmonyPostfix, HarmonyPatch(typeof(LobbyViewSettingsPane), nameof(LobbyViewSettingsPane.DrawNormalTab))]
    private static void AddToPane(LobbyViewSettingsPane __instance)
    {
        if (!IsNormalMode) return;

        // Même ordre que dans le menu : nos réglages d'abord, ceux du jeu en dessous.
        var y = 1.44f;
        var height = 0f;
        foreach (var (_, settings) in GameSettings.Sections) height += 1.05f + PaneRow * ((settings.Count + 1) / 2);
        foreach (var item in __instance.settingsInfo) item.transform.localPosition += Vector3.down * height;

        foreach (var (title, settings) in GameSettings.Sections)
        {
            var header = Object.Instantiate(__instance.categoryHeaderOrigin, __instance.settingsContainer);
            header.SetHeader(StringNames.GameSettings, PaneMask);
            header.Title.SetText(title);
            header.transform.localScale = Vector3.one;
            header.transform.localPosition = new Vector3(-9.77f, y, -2f);
            __instance.settingsInfo.Add(header.gameObject);
            y -= 1.05f;

            for (var i = 0; i < settings.Count; i++)
            {
                var setting = settings[i];
                var panel = Object.Instantiate(__instance.infoPanelOrigin, __instance.settingsContainer);
                panel.transform.localScale = Vector3.one;
                panel.transform.localPosition = new Vector3(i % 2 == 0 ? -8.95f : -3f, y - PaneRow * (i / 2), -2f);
                if (setting.IsToggle) panel.SetInfoCheckbox(StringNames.GameSettings, PaneMask, setting.Enabled);
                else panel.SetInfo(StringNames.GameSettings, setting.ValueText, PaneMask);
                panel.titleText.SetText(setting.Title);
                __instance.settingsInfo.Add(panel.gameObject);
            }

            y -= PaneRow * ((settings.Count + 1) / 2);
        }

        __instance.scrollBar.CalculateAndSetYBounds(__instance.settingsInfo.Count + 10, 2f, 6f, PaneRow);
    }
}
