using System;
using System.Collections.Generic;
using System.Linq;
using AmongUs.GameOptions;
using EvenMoreRoles.Roles;
using HarmonyLib;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace EvenMoreRoles.Settings;

/// <summary>
/// Menu « Réglages des rôles » de l'hôte : une rangée de quatre catégories, puis les rôles au format du jeu
/// (nombre et chance). Le bouton « ... » d'un rôle ouvre ses réglages, et son onglet ramène à la liste.
/// On laisse le jeu construire son menu, puis on le range : les positions restent donc les siennes.
/// </summary>
[HarmonyPatch]
internal static class RoleMenu
{
    private const int Mask = 20;
    private const float TabWidth = 1.85f; // Par rapport à l'onglet « Tout ».
    private const float TabSpacing = 1.38f;
    private const float FirstTabShift = 0.31f;
    private const float RowHeight = 0.43f;
    private const float DefaultChance = 50f;

    private sealed class Page
    {
        public RoleCategory Category = null!;
        public GameObject Root = null!;
        public PassiveButton Tab = null!;
        public int Rows;
    }

    private static readonly List<Page> Pages = new();
    private static int _open;

    private static bool IsReady(RolesSettingsMenu menu) =>
        Pages.Count > 0 && Pages[0].Root != null && Pages[0].Root.transform.parent == menu.RoleChancesSettings.transform;

    [HarmonyPostfix, HarmonyPatch(typeof(RolesSettingsMenu), nameof(RolesSettingsMenu.SetQuotaTab))]
    private static void Build(RolesSettingsMenu __instance)
    {
        Pages.Clear();
        if (GameOptionsManager.Instance.CurrentGameOptions.GameMode != GameModes.Normal) return;

        var list = __instance.RoleChancesSettings.transform;
        var rows = new List<RoleOptionSetting>();
        foreach (var row in __instance.roleChances) rows.Add(row);
        var headers = list.GetComponentsInChildren<CategoryHeaderEditRole>(true).Where(h => h.gameObject.activeSelf)
            .OrderByDescending(h => h.transform.localPosition.y).ToList();
        if (headers.Count < 2 || rows.Count == 0)
        {
            Plugin.Logger.LogError($"Menu des rôles inattendu ({headers.Count} titres, {rows.Count} rôles) : il reste celui du jeu");
            return;
        }

        // Le jeu commence par les Coéquipiers.
        var headerPosition = headers[0].transform.localPosition;
        var rowPosition = rows[0].transform.localPosition;
        var crewmateRow = rows.First(r => r.Role.TeamType == RoleTeamTypes.Crewmate);
        var impostorRow = rows.First(r => r.Role.TeamType == RoleTeamTypes.Impostor);

        foreach (var tab in __instance.roleSettingsTabParent.GetComponentsInChildren<RoleSettingsTabButton>(true)) tab.gameObject.SetActive(false);
        __instance.roleTabs.Clear();

        for (var i = 0; i < RoleCategory.All.Length; i++)
        {
            var category = RoleCategory.All[i];
            var page = new Page { Category = category, Root = new GameObject($"EMR_{category.Title}") { layer = list.gameObject.layer } };
            page.Root.transform.SetParent(list, false);
            page.Tab = CreateTab(__instance, category, i);
            __instance.roleTabs.Add(page.Tab);

            var isImpostor = category.Team == Team.Impostor;
            var isVanilla = isImpostor || category.Team == Team.Crewmate;
            var header = isVanilla
                ? headers[isImpostor ? 1 : 0]
                : Object.Instantiate(headers[0], Vector3.zero, Quaternion.identity, page.Root.transform);
            header.transform.SetParent(page.Root.transform, false);
            header.transform.localPosition = headerPosition;
            if (!isVanilla) Paint(header, category);

            void Place(RoleOptionSetting row)
            {
                row.transform.SetParent(page.Root.transform, false);
                row.transform.localPosition = rowPosition + Vector3.down * (RowHeight * page.Rows++);
            }

            var model = isImpostor ? impostorRow : crewmateRow;
            foreach (var role in category.Roles) Place(CreateRow(__instance, model, category, role, page.Tab));
            if (isVanilla)
            {
                foreach (var row in rows.Where(r => VanillaRoles.IsKept(r.Role.Role) && (r.Role.TeamType == RoleTeamTypes.Impostor) == isImpostor))
                {
                    Place(row);
                    var role = row.Role;
                    AddDetailsButton(row, () => __instance.ChangeTab(role, page.Tab));
                }
            }

            if (page.Rows == 0) Place(CreateEmptyRow(__instance, model, category));
            Pages.Add(page);
            page.Root.SetActive(i == _open);
        }

        foreach (var row in rows)
            if (!VanillaRoles.IsKept(row.Role.Role)) row.gameObject.SetActive(false);
        __instance.AllButton.gameObject.SetActive(false);
        __instance.roleTabsScroller.enabled = false; // Les quatre onglets tiennent dans la largeur.
        Plugin.Logger.LogInfo("Menu des rôles : catégories créées");
    }

    // Appelé par le jeu à l'ouverture du menu, et par nos onglets.
    [HarmonyPostfix, HarmonyPatch(typeof(RolesSettingsMenu), nameof(RolesSettingsMenu.OpenChancesTab))]
    private static void ShowCategory(RolesSettingsMenu __instance)
    {
        if (!IsReady(__instance)) return;

        for (var i = 0; i < Pages.Count; i++)
        {
            Pages[i].Root.SetActive(i == _open);
            Pages[i].Tab.SelectButton(i == _open);
        }

        var page = Pages[_open];
        __instance.selectedRoleTab = _open;
        __instance.currentTabButton = page.Tab;
        __instance.scrollBar.CalculateAndSetYBounds(page.Rows + 5, 1f, 6f, RowHeight);
        __instance.scrollBar.ScrollToTop();

        __instance.ControllerSelectable.Clear();
        foreach (var element in page.Root.GetComponentsInChildren<UiElement>()) __instance.ControllerSelectable.Add(element);
    }

    // ---------------------------------------------------------------- onglets

    private static PassiveButton CreateTab(RolesSettingsMenu menu, RoleCategory category, int index)
    {
        var tab = Object.Instantiate(menu.AllButton, menu.AllButton.transform.parent);
        tab.name = $"EMR_Tab_{category.Title}";
        tab.gameObject.SetActive(true);
        tab.transform.localPosition = menu.AllButton.transform.localPosition + Vector3.right * (FirstTabShift + TabSpacing * index);
        var scale = tab.transform.localScale;
        tab.transform.localScale = new Vector3(scale.x * TabWidth, scale.y, scale.z);

        Tint(tab.inactiveSprites, Color.Lerp(category.Color, Color.black, 0.35f));
        Tint(tab.activeSprites, category.Color);
        Tint(tab.selectedSprites, Color.Lerp(category.Color, Color.white, 0.35f));
        tab.inactiveTextColor = tab.selectedTextColor = tab.selectedInactiveTextColor = Color.white; // Noir sinon, illisible sur ces couleurs.

        // On élargit l'onglet, pas ses lettres.
        var text = tab.GetComponentInChildren<TextMeshPro>(true);
        StopTranslation(text);
        text.color = Color.white;
        var textScale = text.transform.localScale;
        text.transform.localScale = new Vector3(textScale.x / TabWidth, textScale.y, textScale.z);
        var size = text.rectTransform.sizeDelta;
        text.rectTransform.sizeDelta = new Vector2(size.x * TabWidth, size.y);
        text.enableWordWrapping = false;
        text.fontSizeMax = text.fontSize;
        text.fontSizeMin = 0.5f;
        text.enableAutoSizing = true;
        text.SetText(category.Title.ToUpperInvariant());

        OnClick(tab, () =>
        {
            _open = index;
            menu.OpenChancesTab(ActiveInputManager.currentControlType == ActiveInputManager.InputType.Joystick);
        });
        return tab;
    }

    private static void Tint(GameObject? state, Color color)
    {
        var sprite = state == null ? null : state.GetComponent<SpriteRenderer>();
        if (sprite != null) sprite.color = color;
    }

    private static void Paint(CategoryHeaderEditRole header, RoleCategory category)
    {
        StopTranslation(header.Title);
        header.Title.SetText($"Rôles {category.Title.ToLowerInvariant()}");
        if (category.Team == null) header.Title.SetText(category.Title);
        header.Title.color = Color.white;
        header.Background.color = category.Color;
        header.blankLabel.color = Color.Lerp(category.Color, Color.black, 0.7f);
        header.countLabel.color = header.chanceLabel.color = Color.Lerp(category.Color, Color.black, 0.45f);
    }

    // ---------------------------------------------------------------- lignes

    private static RoleOptionSetting CreateRow(RolesSettingsMenu menu, RoleOptionSetting model, RoleCategory category, CustomRole role, PassiveButton tab)
    {
        var row = CopyRow(menu, model, category, $"EMR_{role.Id}", role.Name);

        void Refresh()
        {
            var enabled = role.Enabled.Enabled;
            var chance = enabled ? role.Chance.Value : 0f;
            row.countText.SetText(enabled ? "1" : "0");
            row.chanceText.SetText($"{chance:0}");
            row.CountPlusBtn.SetInteractable(!enabled);
            row.CountMinusBtn.SetInteractable(enabled);
            row.ChancePlusBtn.SetInteractable(chance < 100f);
            row.ChanceMinusBtn.SetInteractable(chance > 0f);
        }

        // Comme dans le jeu, un rôle à 0 % est retiré de la partie, et il revient dès que sa chance remonte.
        void Set(bool enabled, float chance)
        {
            role.Enabled.Save(enabled && chance > 0f ? 1f : 0f);
            role.Chance.Save(chance);
            GameSettings.Send();
            Refresh();
        }

        float Shown() => role.Enabled.Enabled ? role.Chance.Value : 0f;
        OnClick(row.CountPlusBtn, () => Set(true, role.Chance.Value > 0f ? role.Chance.Value : DefaultChance));
        OnClick(row.CountMinusBtn, () => Set(false, role.Chance.Value));
        OnClick(row.ChancePlusBtn, () => Set(true, Shown() + role.Chance.Step));
        OnClick(row.ChanceMinusBtn, () => Set(true, Mathf.Max(0f, Shown() - role.Chance.Step)));
        AddDetailsButton(row, () => ShowDetails(menu, model.Role, role, tab));
        Refresh();
        return row;
    }

    private static RoleOptionSetting CreateEmptyRow(RolesSettingsMenu menu, RoleOptionSetting model, RoleCategory category)
    {
        var row = CopyRow(menu, model, category, "EMR_Empty", "Bientôt");
        foreach (var button in new[] { row.CountPlusBtn, row.CountMinusBtn, row.ChancePlusBtn, row.ChanceMinusBtn }) button.gameObject.SetActive(false);
        row.countText.SetText("-");
        row.chanceText.SetText("-");
        return row;
    }

    private static RoleOptionSetting CopyRow(RolesSettingsMenu menu, RoleOptionSetting model, RoleCategory category, string name, string title)
    {
        var row = Object.Instantiate(menu.roleOptionSettingOrigin, Vector3.zero, Quaternion.identity, menu.RoleChancesSettings.transform);
        row.name = name;
        row.gameObject.SetActive(true);
        row.SetRole(GameOptionsManager.Instance.CurrentGameOptions.RoleOptions, model.Role, Mask);
        row.SetClickMask(menu.ButtonClickMask);
        StopTranslation(row.titleText);
        row.titleText.SetText(title);
        if (category.Team is null or Team.Neutral) row.labelSprite.color = category.Color;
        return row;
    }

    private static void AddDetailsButton(RoleOptionSetting row, Action open)
    {
        var button = Object.Instantiate(row.CountMinusBtn, row.CountMinusBtn.transform.parent);
        button.name = "EMR_Details";
        button.transform.localPosition = row.CountMinusBtn.transform.localPosition + Vector3.left * 2.4f;
        button.SetInteractable(true);
        var text = button.GetComponentInChildren<TextMeshPro>(true);
        if (text != null)
        {
            StopTranslation(text);
            text.SetText("...");
        }

        OnClick(button, open);
    }

    // ---------------------------------------------------------------- réglages d'un rôle

    /// <summary>Ouvre la page d'un rôle du jeu du même camp, puis y met le texte et les réglages du nôtre.</summary>
    private static void ShowDetails(RolesSettingsMenu menu, RoleBehaviour model, CustomRole role, PassiveButton tab)
    {
        menu.ChangeTab(model, tab);

        var first = new Vector3(2.17f, -0.872f, -2f);
        var showLabel = false;
        var old = menu.advancedSettingChildren;
        if (old.Count > 0)
        {
            first = old[0].transform.localPosition;
            showLabel = old[0].LabelBackground != null && old[0].LabelBackground.enabled;
        }

        foreach (var option in old) Object.Destroy(option.gameObject);
        old.Clear();
        menu.ControllerSelectable.Clear();

        menu.roleTitleText.SetText(role.Name);
        menu.roleHeaderText.SetText(role.Name);
        menu.roleDescriptionText.SetText(role.Description);
        menu.roleScreenshot.sprite = null;

        for (var i = 0; i < role.Options.Count; i++)
        {
            var option = SettingsMenu.CreateOption(role.Options[i], menu.AdvancedRolesSettings.transform, menu.ButtonClickMask,
                menu.checkboxOrigin, menu.numberOptionOrigin);
            option.transform.localPosition = first + Vector3.down * (0.45f * i);
            if (option.LabelBackground != null) option.LabelBackground.enabled = showLabel;
            option.OnValueChanged = (Action<OptionBehaviour>)SettingsMenu.Save;
            old.Add(option);
            foreach (var element in option.GetComponentsInChildren<UiElement>()) menu.ControllerSelectable.Add(element);
        }

        menu.scrollBar.CalculateAndSetYBounds(role.Options.Count + 3, 1f, 6f, 0.45f);
        menu.scrollBar.ScrollToTop();
    }

    // ---------------------------------------------------------------- outils

    private static void OnClick(PassiveButton button, Action action)
    {
        button.OnClick = new Button.ButtonClickedEvent();
        button.OnClick.AddListener(action);
    }

    // Le jeu réécrirait sinon le texte du modèle copié.
    private static void StopTranslation(TextMeshPro text)
    {
        var translator = text.GetComponent<TextTranslatorTMP>();
        if (translator == null) return;
        translator.enabled = false; // La suppression n'a lieu qu'à la fin de l'image.
        Object.Destroy(translator);
    }
}
