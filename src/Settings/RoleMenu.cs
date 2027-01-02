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
/// (nombre et chance, toujours 100 % pour un rôle choisi). La loupe d'un rôle ouvre ses réglages, et son onglet ramène à la liste.
/// Les rôles de la V2 sont grisés, avec un tag « V2 » : leurs réglages s'enregistrent, mais ils ne peuvent pas être activés.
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
    private const float OptionHeight = 0.45f;
    private const float IconPixels = 256f;
    private static readonly Color PlannedLabel = new Color32(72, 76, 82, 255);
    private static readonly Color PlannedText = new Color32(176, 180, 186, 255);

    private sealed class Page
    {
        public RoleCategory Category = null!;
        public GameObject Root = null!;
        public PassiveButton Tab = null!;
        public int Rows;

        /// <summary>Recalcule le nombre de joueurs sans rôle spécial.</summary>
        public Action RefreshBase = () => { };

        /// <summary>Remontre les choix de l'hôte, ou la composition Ranked qui les remplace.</summary>
        public Action RefreshRoles = () => { };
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
            if (category.Base != null) Place(CreateBaseRow(__instance, model, category, category.Base, page));
            foreach (var role in category.Roles) Place(CreateRow(__instance, model, category, role, page));
            if (isVanilla)
            {
                foreach (var row in rows.Where(r => VanillaRoles.IsKept(r.Role.Role) && (r.Role.TeamType == RoleTeamTypes.Impostor) == isImpostor))
                {
                    Place(row);
                    LockKeptRow(row);
                    page.RefreshRoles += () => ShowKeptRow(row);
                    var role = row.Role;
                    AddDetailsButton(row, () => ShowVanillaDetails(__instance, role, page.Tab));
                }
            }

            foreach (var role in category.Planned) Place(CreatePlannedRow(__instance, model, category, role, page.Tab));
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

        foreach (var shown in Pages) shown.RefreshRoles();
        RefreshBaseRows();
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

    private static RoleOptionSetting CreateRow(RolesSettingsMenu menu, RoleOptionSetting model, RoleCategory category, ILobbyRole role, Page page)
    {
        var row = CopyRow(menu, model, category, $"EMR_{role.Id}", role.Name);

        void Refresh()
        {
            var enabled = role.IsActive;
            row.countText.SetText(enabled ? "1" : "0");
            var isFree = RankedMode.Current == null;
            row.CountPlusBtn.SetInteractable(isFree && !enabled);
            row.CountMinusBtn.SetInteractable(isFree && enabled);
            LockChance(row, enabled);
        }

        void Set(bool enabled)
        {
            if (RankedMode.Current != null) return; // La composition décide.
            role.Enabled.Save(enabled ? 1f : 0f);
            GameSettings.Send();
            Refresh();
            RefreshBaseRows();
        }

        OnClick(row.CountPlusBtn, () => Set(true));
        OnClick(row.CountMinusBtn, () => Set(false));
        OnClick(row.ChancePlusBtn, () => { });
        OnClick(row.ChanceMinusBtn, () => { });
        AddDetailsButton(row, () => ShowDetails(menu, model.Role, page.Tab, role.Id, role.Name, role.Description, role.Options));
        page.RefreshRoles += Refresh;
        Refresh();
        return row;
    }

    // Les compositions sont préréglées : un rôle choisi est toujours dans la partie.
    private static void LockChance(RoleOptionSetting row, bool chosen)
    {
        row.chanceText.SetText(chosen ? "100" : "0");
        row.ChancePlusBtn.SetInteractable(false);
        row.ChanceMinusBtn.SetInteractable(false);
    }

    /// <summary>Ligne d'un rôle du jeu : le jeu gère son nombre, et sa chance suit.</summary>
    private static void LockKeptRow(RoleOptionSetting row)
    {
        void Change(Action change)
        {
            if (RankedMode.Current != null) return;
            row.roleChance = 100; // Enregistré par le jeu avec le nombre, pour que les joueurs sans mod voient aussi 100 %.
            change();
            LockChance(row, row.RoleMaxCount > 0);
            RefreshBaseRows();
        }

        OnClick(row.CountPlusBtn, () => Change(row.IncreaseCount));
        OnClick(row.CountMinusBtn, () => Change(row.DecreaseCount));
        OnClick(row.ChancePlusBtn, () => { });
        OnClick(row.ChanceMinusBtn, () => { });
        ShowKeptRow(row);
    }

    private static void ShowKeptRow(RoleOptionSetting row)
    {
        var isRanked = RankedMode.Current != null;
        var count = isRanked ? VanillaRoles.CountOf(row.Role) : row.RoleMaxCount;
        row.countText.SetText($"{count}");
        row.CountPlusBtn.SetInteractable(!isRanked && count < row.Role.MaxCount);
        row.CountMinusBtn.SetInteractable(!isRanked && count > 0);
        LockChance(row, count > 0);
    }

    // Le jeu réécrit la ligne quand l'hôte change de préréglage.
    [HarmonyPostfix, HarmonyPatch(typeof(RoleOptionSetting), nameof(RoleOptionSetting.UpdateValuesAndText))]
    private static void OnRowUpdated(RoleOptionSetting __instance)
    {
        if (Pages.Count > 0 && __instance.Role != null && VanillaRoles.IsKept(__instance.Role.Role) && !__instance.name.StartsWith("EMR_"))
            ShowKeptRow(__instance);
    }

    /// <summary>Ligne du Coéquipier ou de l'Imposteur sans pouvoir : son nombre se calcule, il ne se règle pas.</summary>
    private static RoleOptionSetting CreateBaseRow(RolesSettingsMenu menu, RoleOptionSetting model, RoleCategory category, BaseRole role, Page page)
    {
        var row = CopyRow(menu, model, category, $"EMR_{role.Id}", role.Name);
        LockAll(row);
        page.RefreshBase = () =>
        {
            var count = role.ExpectedCount();
            row.countText.SetText($"{count}");
            row.chanceText.SetText(count > 0 ? "100" : "0");
        };
        page.RefreshBase();
        AddDetailsButton(row, () => ShowDetails(menu, model.Role, page.Tab, role.Id, role.Name,
            $"{role.Description} <b>Tous les joueurs du camp sans rôle spécial l'ont automatiquement.</b>", Array.Empty<Setting>()));
        return row;
    }

    private static void RefreshBaseRows()
    {
        foreach (var page in Pages) page.RefreshBase();
    }

    private static void LockAll(RoleOptionSetting row)
    {
        foreach (var button in new[] { row.CountPlusBtn, row.CountMinusBtn, row.ChancePlusBtn, row.ChanceMinusBtn })
        {
            button.SetInteractable(false);
            OnClick(button, () => { });
        }
    }

    private static RoleOptionSetting CreatePlannedRow(RolesSettingsMenu menu, RoleOptionSetting model, RoleCategory category, PlannedRole role, PassiveButton tab)
    {
        var row = CopyRow(menu, model, category, $"EMR_{role.Id}", $"{role.Name} <size=65%><b>V{role.Version}</b></size>");
        row.labelSprite.color = PlannedLabel;
        row.titleText.color = PlannedText;
        if (!row.titleText.enableAutoSizing) // Le tag allonge le nom, qui doit rester sur une ligne.
        {
            row.titleText.enableWordWrapping = false;
            row.titleText.fontSizeMax = row.titleText.fontSize;
            row.titleText.fontSizeMin = row.titleText.fontSize * 0.6f;
            row.titleText.enableAutoSizing = true;
        }

        row.countText.SetText("0");
        row.chanceText.SetText("0");
        LockAll(row);
        AddDetailsButton(row, () => ShowDetails(menu, model.Role, tab, role.Id, role.Name,
            $"<b>Bientôt jouable (V{role.Version}).</b> {role.Description}", role.Options));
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
        foreach (var text in button.GetComponentsInChildren<TextMeshPro>(true)) text.gameObject.SetActive(false);

        // La loupe reprend le matériau du bouton, sinon elle dépasserait de la liste en défilant.
        var square = button.buttonSprite;
        var bounds = square.localBounds;
        var icon = new GameObject("EMR_Magnifier") { layer = square.gameObject.layer }.AddComponent<SpriteRenderer>();
        icon.transform.SetParent(square.transform, false);
        icon.transform.localPosition = new Vector3(bounds.center.x, bounds.center.y, -0.1f);
        icon.sprite = EmbeddedImages.Load("menu/magnifier.png", new Vector2(0.5f, 0.5f), IconPixels / (bounds.size.y * 0.7f));
        icon.material = square.material;
        icon.maskInteraction = square.maskInteraction;
        icon.sortingLayerID = square.sortingLayerID;
        icon.sortingOrder = square.sortingOrder + 1;
        icon.color = Color.black;

        OnClick(button, open);
    }

    // ---------------------------------------------------------------- réglages d'un rôle

    /// <summary>Page d'origine du Juge, suivie des réglages que le mod lui ajoute.</summary>
    private static void ShowVanillaDetails(RolesSettingsMenu menu, RoleBehaviour role, PassiveButton tab)
    {
        menu.ChangeTab(role, tab);
        if (role.Role != RoleTypes.Judge) return;

        menu.roleScreenshot.sprite = RoleImage(JudgePower.Id, menu.roleScreenshot.sprite) ?? menu.roleScreenshot.sprite;
        var (first, showLabel) = ReadLayout(menu);
        AddOptions(menu, JudgePower.Options, first + Vector3.down * (OptionHeight * menu.advancedSettingChildren.Count), showLabel);
    }

    /// <summary>Ouvre la page d'un rôle du jeu du même camp, puis y met le texte, l'image et les réglages du nôtre.</summary>
    private static void ShowDetails(RolesSettingsMenu menu, RoleBehaviour model, PassiveButton tab, string id, string name,
        string description, IReadOnlyList<Setting> options)
    {
        menu.ChangeTab(model, tab);
        var (first, showLabel) = ReadLayout(menu);

        foreach (var option in menu.advancedSettingChildren) Object.Destroy(option.gameObject);
        menu.advancedSettingChildren.Clear();
        menu.ControllerSelectable.Clear();

        menu.roleTitleText.SetText(name);
        menu.roleHeaderText.SetText(name);
        ShrinkToFit(menu.roleDescriptionText);
        menu.roleDescriptionText.SetText(description);

        menu.roleScreenshot.sprite = RoleImage(id, menu.roleScreenshot.sprite);

        AddOptions(menu, options, first, showLabel);
    }

    /// <summary>Illustration du rôle, à la taille de l'image d'origine. Le cadre reste vide si elle n'existe pas encore.</summary>
    private static Sprite? RoleImage(string id, Sprite? original)
    {
        var path = $"roles/{id}.jpg";
        if (original == null || !EmbeddedImages.Exists(path)) return null;
        return EmbeddedImages.LoadToFit(path, original.bounds);
    }

    /// <summary>Place du premier réglage de la page ouverte, et s'il a un fond.</summary>
    private static (Vector3 First, bool ShowLabel) ReadLayout(RolesSettingsMenu menu)
    {
        if (menu.advancedSettingChildren.Count == 0) return (new Vector3(2.17f, -0.872f, -2f), false);
        var option = menu.advancedSettingChildren[0];
        return (option.transform.localPosition, option.LabelBackground != null && option.LabelBackground.enabled);
    }

    private static void AddOptions(RolesSettingsMenu menu, IReadOnlyList<Setting> options, Vector3 first, bool showLabel)
    {
        for (var i = 0; i < options.Count; i++)
        {
            var option = SettingsMenu.CreateOption(options[i], menu.AdvancedRolesSettings.transform, menu.ButtonClickMask,
                menu.checkboxOrigin, menu.numberOptionOrigin);
            option.transform.localPosition = first + Vector3.down * (OptionHeight * i);
            if (option.LabelBackground != null) option.LabelBackground.enabled = showLabel;

            var title = options[i].IsToggle ? option.Cast<ToggleOption>().TitleText : option.Cast<NumberOption>().TitleText;
            ShrinkToFit(title);
            title.SetText(options[i].Title);

            option.OnValueChanged = (Action<OptionBehaviour>)SettingsMenu.Save;
            menu.advancedSettingChildren.Add(option);
            foreach (var element in option.GetComponentsInChildren<UiElement>()) menu.ControllerSelectable.Add(element);
        }

        menu.scrollBar.CalculateAndSetYBounds(menu.advancedSettingChildren.Count + 3, 1f, 6f, OptionHeight);
        menu.scrollBar.ScrollToTop();
    }

    // ---------------------------------------------------------------- outils

    private static void OnClick(PassiveButton button, Action action)
    {
        button.OnClick = new Button.ButtonClickedEvent();
        button.OnClick.AddListener(action);
    }

    // Nos textes peuvent être plus longs que ceux du jeu : ils passent à la ligne, puis rétrécissent.
    private static void ShrinkToFit(TextMeshPro text)
    {
        if (text.enableAutoSizing) return;
        text.enableWordWrapping = true;
        text.fontSizeMax = text.fontSize;
        text.fontSizeMin = text.fontSize * 0.5f;
        text.enableAutoSizing = true;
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
