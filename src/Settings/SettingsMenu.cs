using System.Collections.Generic;
using System.Linq;
using AmongUs.GameOptions;
using EvenMoreRoles.Chat;
using EvenMoreRoles.Roles;
using HarmonyLib;
using UnityEngine;

namespace EvenMoreRoles.Settings;

/// <summary>
/// Ajoute la catégorie « Even More Roles » au-dessus des réglages du jeu, dans le menu de l'hôte et dans le panneau
/// du lobby, et remplace la liste des rôles de ce panneau. Le menu des rôles est dans RoleMenu. Les positions suivent celles du menu d'origine.
/// </summary>
[HarmonyPatch]
internal static class SettingsMenu
{
    private const string Header = "Even More Roles";
    private const string NamePrefix = "EMR_";
    private const int MenuMask = 20;
    private const int PaneMask = 61;
    private const float PaneTop = 1.44f;
    private const float PaneHeader = 1.05f;
    private const float PaneRow = 0.85f;

    private static readonly Dictionary<string, BaseGameSetting> MenuData = new();

    private static bool IsNormalMode => GameOptionsManager.Instance.CurrentGameOptions.GameMode == GameModes.Normal;

    [HarmonyPostfix, HarmonyPatch(typeof(GameOptionsMenu), nameof(GameOptionsMenu.CreateSettings))]
    private static void AddToMenu(GameOptionsMenu __instance)
    {
        if (!IsNormalMode) return;

        // On prend la place de la première catégorie, sous le choix de la carte, et on descend les réglages du jeu.
        var height = 0.63f + 0.45f * GameSettings.General.Length;
        var y = MoveDown(__instance, height);

        var header = Object.Instantiate(__instance.categoryHeaderOrigin, Vector3.zero, Quaternion.identity, __instance.settingsContainer);
        header.SetHeader(StringNames.GameSettings, MenuMask);
        header.Title.SetText(Header);
        header.transform.localScale = Vector3.one * 0.63f;
        header.transform.localPosition = new Vector3(-0.903f, y, -2f);
        y -= 0.63f;

        foreach (var setting in GameSettings.General)
        {
            var option = CreateOption(setting, __instance.settingsContainer, __instance.ButtonClickMask,
                __instance.checkboxOrigin, __instance.numberOptionOrigin);
            option.transform.localPosition = new Vector3(0.952f, y, -2f);
            __instance.Children.Add(option);
            if (setting == GameSettings.Ranked) RankedMode.Watch(option.Cast<ToggleOption>());
            foreach (var element in option.GetComponentsInChildren<UiElement>()) __instance.ControllerSelectable.Add(element);
            y -= 0.45f;
        }

        __instance.scrollBar.SetYBoundsMax(__instance.scrollBar.ContentYBounds.max + height);
        Plugin.Logger.LogInfo($"Menu du lobby : {GameSettings.General.Length} réglages ajoutés");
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

    /// <summary>Crée la ligne d'un réglage à partir des modèles du menu ouvert.</summary>
    public static OptionBehaviour CreateOption(Setting setting, Transform parent, Collider2D clickMask,
        ToggleOption toggleModel, NumberOption numberModel)
    {
        if (setting.IsToggle)
        {
            var toggle = Object.Instantiate(toggleModel, Vector3.zero, Quaternion.identity, parent);
            SetUpOption(toggle, setting, clickMask);
            toggle.TitleText.SetText(setting.Title);
            toggle.CheckMark.enabled = setting.Enabled;
            return toggle;
        }

        var number = Object.Instantiate(numberModel, Vector3.zero, Quaternion.identity, parent);
        SetUpOption(number, setting, clickMask);
        number.TitleText.SetText(setting.Title);
        number.Value = setting.Value;
        number.AdjustButtonsActiveState();
        return number;
    }

    private static void SetUpOption(OptionBehaviour option, Setting setting, Collider2D clickMask)
    {
        option.name = NamePrefix + setting.Key;
        option.SetClickMask(clickMask);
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
            number.ZeroIsInfinity = setting.ZeroIsInfinity;
            number.SuffixType = NumberSuffixes.None;
            data = number;
        }

        data.name = NamePrefix + setting.Key;
        data.Title = StringNames.None;
        data.hideFlags = HideFlags.HideAndDontSave;
        return MenuData[setting.Key] = data;
    }

    /// <summary>Remontre les vraies valeurs dans le menu ouvert, quand Ranked vient d'imposer ou de rendre les réglages.</summary>
    public static void Refresh()
    {
        var tab = GameSettingMenu.Instance == null ? null : GameSettingMenu.Instance.GameSettingsTab;
        if (tab == null || tab.Children == null) return;
        foreach (var option in tab.Children)
        {
            if (option == null || option.TryCast<GameOptionsMapPicker>() != null) continue;
            if (Find(option) is not { } setting) option.Initialize();
            else if (option.TryCast<ToggleOption>() is { } toggle) toggle.CheckMark.enabled = toggle.oldValue = setting.Enabled;
            else if (option.TryCast<NumberOption>() is { } number)
            {
                number.Value = setting.Value;
                number.AdjustButtonsActiveState();
            }
        }

        if (tab.MapPicker != null && tab.MapPicker.isActiveAndEnabled) tab.MapPicker.SelectMap((int)GameOptionsManager.Instance.CurrentGameOptions.MapId);
    }

    public static Setting? Find(OptionBehaviour option)
    {
        var name = option.name;
        if (!name.StartsWith(NamePrefix)) return null;
        foreach (var setting in GameSettings.Saved)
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
        if (Find(option) == null) return true;
        Save(option);
        return false;
    }

    /// <summary>Enregistre la valeur affichée par une de nos lignes et l'envoie aux joueurs qui ont le mod.</summary>
    public static void Save(OptionBehaviour option)
    {
        var setting = Find(option);
        if (setting == null) return;
        if (setting.IsImposed && RankedMode.Current != null) return; // La valeur affichée n'est pas celle de l'hôte.
        setting.Save(setting.IsToggle ? option.GetBool() ? 1f : 0f : option.GetFloat());
        if (setting == GameSettings.Ranked) RankedMode.OnChanged();
        GameSettings.Send();
    }

    // ---------------------------------------------------------------- panneau du lobby

    [HarmonyPostfix, HarmonyPatch(typeof(LobbyViewSettingsPane), nameof(LobbyViewSettingsPane.DrawNormalTab))]
    private static void AddToPane(LobbyViewSettingsPane __instance)
    {
        if (!IsNormalMode) return;

        // Même ordre que dans le menu : nos réglages d'abord, ceux du jeu en dessous.
        var height = SectionHeight(GameSettings.General.Length);
        foreach (var item in __instance.settingsInfo) item.transform.localPosition += Vector3.down * height;
        DrawSection(__instance, PaneTop, Header, GameSettings.General.Select(ToPaneItem).ToList());
        FitPane(__instance);
    }

    [HarmonyPrefix, HarmonyPatch(typeof(LobbyViewSettingsPane), nameof(LobbyViewSettingsPane.DrawRolesTab))]
    private static bool DrawRoles(LobbyViewSettingsPane __instance)
    {
        if (!IsNormalMode) return true;

        var y = PaneTop;
        foreach (var category in RoleCategory.All)
        {
            // Comme dans le chat : seulement la composition, sans les réglages et sans trahir le Solitaire.
            var items = RoleGuide.Announced(category, withBaseRoles: true)
                .Select(role => (role.Name, role.Count > 1 ? $"× {role.Count}" : null, true)).ToList();
            if (items.Count == 0) continue;
            DrawSection(__instance, y, RoleGuide.TitleOf(category), items);
            y -= SectionHeight(items.Count);
        }

        FitPane(__instance);
        return false;
    }

    private static (string Title, string? Value, bool Checked) ToPaneItem(Setting setting) =>
        (setting.Title, setting.IsToggle ? null : setting.ValueText, setting.Enabled);

    private static float SectionHeight(int items) => PaneHeader + PaneRow * ((items + 1) / 2);

    /// <summary>Une ligne sans valeur est une case, cochée ou non.</summary>
    private static void DrawSection(LobbyViewSettingsPane pane, float y, string title, List<(string Title, string? Value, bool Checked)> items)
    {
        var header = Object.Instantiate(pane.categoryHeaderOrigin, pane.settingsContainer);
        header.SetHeader(StringNames.GameSettings, PaneMask);
        header.Title.SetText(title);
        header.transform.localScale = Vector3.one;
        header.transform.localPosition = new Vector3(-9.77f, y, -2f);
        pane.settingsInfo.Add(header.gameObject);
        y -= PaneHeader;

        for (var i = 0; i < items.Count; i++)
        {
            var (name, value, isChecked) = items[i];
            var panel = Object.Instantiate(pane.infoPanelOrigin, pane.settingsContainer);
            panel.transform.localScale = Vector3.one;
            panel.transform.localPosition = new Vector3(i % 2 == 0 ? -8.95f : -3f, y - PaneRow * (i / 2), -2f);
            if (value == null) panel.SetInfoCheckbox(StringNames.GameSettings, PaneMask, isChecked);
            else panel.SetInfo(StringNames.GameSettings, value, PaneMask);
            panel.titleText.SetText(name);
            pane.settingsInfo.Add(panel.gameObject);
        }
    }

    private static void FitPane(LobbyViewSettingsPane pane) =>
        pane.scrollBar.CalculateAndSetYBounds(pane.settingsInfo.Count + 10, 2f, 6f, PaneRow);
}
