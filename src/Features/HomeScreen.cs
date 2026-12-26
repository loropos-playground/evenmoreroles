using System;
using System.Collections.Generic;
using HarmonyLib;
using TMPro;
using UnityEngine;
using Object = UnityEngine.Object;

namespace EvenMoreRoles.Features;

/// <summary>
/// Remplace l'habillage du menu principal : un crewmate devant l'ombre d'un rôle, que des chevrons font défiler.
/// Chaque entrée déclenche le bouton d'origine du jeu, et les panneaux du jeu (compte, crédits, modes) sont conservés.
/// </summary>
[HarmonyPatch(typeof(MainMenuManager))]
internal static class HomeScreen
{
    private const float FadeSeconds = 0.45f;
    private const float HoverShift = 14f;
    private const float NarrowAspect = 16f / 9f;

    private static readonly Color MainText = new Color32(234, 255, 248, 255);
    private static readonly Color MinorText = new Color32(185, 216, 208, 255);
    private static readonly Color Dimmed = new(0.3f, 0.3f, 0.3f, 1f);

    private enum Side { Left, Right }

    private sealed class Item
    {
        public readonly Transform Transform;
        public readonly Side Side;
        public readonly Vector2 Position;
        public readonly SpriteRenderer? Renderer;
        public Color Color = Color.white;
        public bool Hovered;
        public bool Slides;
        public float Shift;

        public Item(Transform transform, Side side, Vector2 position, SpriteRenderer? renderer = null)
        {
            Transform = transform;
            Side = side;
            Position = position;
            Renderer = renderer;
        }
    }

    private static MainMenuManager? _menu;
    private static GameObject? _root;
    private static GameObject _main = null!, _play = null!, _minor = null!, _caption = null!;
    private static SpriteRenderer _scene = null!, _previousScene = null!, _roleName = null!;
    private static TextMeshPro? _description;
    private static Item _playItem = null!, _createItem = null!, _backItem = null!, _closeItem = null!;
    private static GameObject? _newItems;
    private static readonly List<Item> Items = new();
    private static readonly List<Item> MinorItems = new();
    private static readonly List<HiddenObject> Vanilla = new();
    private static HiddenObject? _rightPanel;
    private static Renderer? _wall;
    private static TextMeshPro? _version;

    private static int _role;
    private static bool _playOpen;
    private static bool _skipOnlineMenu;
    private static float _fade = 1f;

    /// <summary>
    /// Objet du jeu réduit à zéro au lieu d'être désactivé : ses scripts continuent de tourner, mais on ne le voit
    /// plus et on ne peut plus cliquer dessus.
    /// </summary>
    private sealed class HiddenObject
    {
        private readonly Transform _transform;
        private Vector3 _scale;

        public HiddenObject(Transform transform)
        {
            _transform = transform;
            _scale = transform.localScale;
        }

        public void Set(bool hidden)
        {
            if (_transform == null) return;
            if (_transform.localScale != Vector3.zero) _scale = _transform.localScale;
            _transform.localScale = hidden ? Vector3.zero : _scale;
        }
    }

    [HarmonyPostfix, HarmonyPatch(nameof(MainMenuManager.Start))]
    private static void Start(MainMenuManager __instance)
    {
        try { Build(__instance); }
        catch (Exception e)
        {
            Plugin.Logger.LogError($"Écran d'accueil : {e}");
            Restore();
        }
    }

    [HarmonyPostfix, HarmonyPatch(nameof(MainMenuManager.LateUpdate))]
    private static void LateUpdate(MainMenuManager __instance)
    {
        if (_root == null || _menu != __instance) return;
        try { Refresh(__instance); }
        catch (Exception e)
        {
            Plugin.Logger.LogError($"Écran d'accueil : {e}");
            Restore();
        }
    }

    /// <summary>En cas de problème, rend le menu d'origine plutôt que de laisser le joueur bloqué.</summary>
    private static void Restore()
    {
        foreach (var hidden in Vanilla) hidden.Set(false);
        _rightPanel?.Set(false);
        if (_wall != null) _wall.enabled = true;
        if (_root != null) Object.Destroy(_root);
        _root = null;
    }

    private static void Build(MainMenuManager menu)
    {
        Items.Clear();
        MinorItems.Clear();
        Vanilla.Clear();
        _rightPanel = null;
        _wall = null;
        _version = null;
        _description = null;
        _newItems = null;
        _menu = menu;
        _playOpen = false;
        _skipOnlineMenu = false;
        _fade = 1f;

        var leftPanel = GameObject.Find("LeftPanel");
        var rightPanel = GameObject.Find("RightPanel");
        if (leftPanel == null || rightPanel == null || !menu.playButton.transform.IsChildOf(leftPanel.transform))
        {
            Plugin.Logger.LogWarning("Écran d'accueil : le menu du jeu a changé, je garde celui d'origine.");
            return;
        }

        var z = menu.playButton.transform.position.z;
        var wall = GameObject.Find("BackgroundTexture");
        var layer = menu.playButton.gameObject.layer;

        _root = new GameObject("EMR_Home") { layer = layer };
        _root.transform.position = new Vector3(0f, 0f, z);

        _scene = Sprite("Scene", _root.transform, HomeScreenArt.Scene(HomeScreenArt.Roles[_role]));
        _previousScene = Sprite("PreviousScene", _root.transform, null);
        _wall = wall != null ? wall.GetComponent<Renderer>() : null;
        var sceneZ = wall != null ? Mathf.Max(wall.transform.position.z, z + 1f) : z + 5f;
        PlaceScene(_scene, sceneZ);
        PlaceScene(_previousScene, sceneZ - 0.01f);

        Text("title", _root.transform, Side.Left, 110f, 196f, Color.white);

        _main = Group("Main");
        _playItem = Button("play", _main.transform, 392f, HomeScreenArt.Roles[_role].Accent, OpenPlay);
        Button("inventory", _main.transform, 596f, MainText, () => Click(menu.inventoryButton));
        var shop = Button("shop", _main.transform, 706f, MainText, () => Click(menu.shopButton));
        _newItems = Dot(shop);
        _closeItem = Button("back", _main.transform, 840f, MinorText, menu.ResetScreen);

        _play = Group("Play");
        _createItem = Button("create", _play.transform, 392f, HomeScreenArt.Roles[_role].Accent, () => OpenDirectly(() => Click(menu.createGameButton)));
        Button("join", _play.transform, 528f, MainText, () => OpenDirectly(Join));
        Button("local", _play.transform, 632f, MainText, () => Click(menu.playLocalButton));
        Button("modes", _play.transform, 736f, MainText, OpenModes);
        _backItem = Button("back", _play.transform, 840f, MinorText, ClosePlay);

        _minor = Group("Minor");
        var x = 110f;
        foreach (var (name, target) in new[]
                 {
                     ("news", menu.newsButton), ("account", menu.myAccountButton), ("settings", menu.settingsButton),
                     ("credits", menu.creditsButton), ("quit", menu.quitButton),
                 })
        {
            var item = Button(name, _minor.transform, 984f, MinorText, () => Click(target), x);
            item.Slides = false;
            MinorItems.Add(item);
            x += item.Renderer!.sprite.bounds.size.x * HomeScreenArt.PixelsPerUnit - 2f * HomeScreenArt.Margin + 42f;
        }

        _caption = Group("Caption");
        var nameItem = Text("name-" + HomeScreenArt.Roles[_role].Key, _caption.transform, Side.Right, 248f, 938f, Color.white);
        _roleName = nameItem.Renderer!;
        Chevron("previous", 164f, -1);
        Chevron("next", 80f, 1);
        if (Object.FindObjectOfType<VersionShower>() is { } shower && shower != null)
        {
            var font = shower.text.font;
            SmallText(font, _root.transform, Side.Left, 110f, 294f, MinorText, "Mod pour Among Us");
            _description = SmallText(font, _caption.transform, Side.Right, 248f, 1016f, Color.white, HomeScreenArt.Roles[_role].Description);
        }

        foreach (var hidden in new[] { leftPanel.transform, menu.ejectMenu.transform }) Vanilla.Add(new HiddenObject(hidden));
        _rightPanel = new HiddenObject(rightPanel.transform);

        var version = Object.FindObjectOfType<VersionShower>();
        if (version != null)
        {
            _version = version.text;
            if (_version.transform.IsChildOf(leftPanel.transform)) _version.transform.SetParent(_root.transform, true);
        }

        Refresh(menu);
        Plugin.Logger.LogInfo($"Écran d'accueil prêt (menu z={z}, décor z={sceneZ}, mur d'origine {(wall != null ? "trouvé" : "absent")})");
    }

    private static void Refresh(MainMenuManager menu)
    {
        var visible = menu.mainMenuUI.activeInHierarchy;
        if (_root!.activeSelf != visible) _root.SetActive(visible);
        if (!visible) return;

        var fullScreen = menu.createGameScreen.gameObject.activeInHierarchy || menu.fullScreenSprite.gameObject.activeInHierarchy;
        var returning = SkipOnlineMenu(menu, fullScreen);
        var panel = !returning && PanelIsOpen(menu);

        foreach (var hidden in Vanilla) hidden.Set(true);
        _rightPanel!.Set(!panel && !fullScreen);

        _main.SetActive(!fullScreen && !_playOpen);
        _play.SetActive(!fullScreen && _playOpen);
        _minor.SetActive(!fullScreen);
        _caption.SetActive(!fullScreen && !panel);
        _closeItem.Transform.gameObject.SetActive(panel);
        if (_newItems != null) _newItems.SetActive(menu.NewStoreItemsIcon.activeSelf);

        // Le jeu écrit son numéro de version après nous : on le complète dès qu'il est là.
        if (_version != null && !string.IsNullOrEmpty(_version.text) && !_version.text.Contains(Plugin.Name))
            _version.text += $", {Plugin.Name} {Plugin.Version}";

        Fade(panel);
        Layout(panel);
    }

    private static bool PanelIsOpen(MainMenuManager menu) =>
        menu.gameModeButtons.activeSelf || menu.accountButtons.activeSelf || menu.onlineButtons.activeSelf
        || menu.enterCodeButtons.activeSelf || menu.creditsScreen.activeSelf || menu.redeemCodeContainer.gameObject.activeSelf
        || menu.adsMenu.activeSelf;

    // ---- Actions

    /// <summary>Rejoue le bouton d'origine, sauf si le jeu l'a désactivé.</summary>
    private static void Click(PassiveButton button)
    {
        if (button.enabled) button.OnClick.Invoke();
    }

    /// <summary>
    /// Ouvre un écran que le jeu range dans son menu « En ligne ». Son bouton Retour mène à ce menu, que notre
    /// liste remplace : on le saute alors (voir <see cref="SkipOnlineMenu"/>).
    /// </summary>
    private static void OpenDirectly(Action open)
    {
        _menu!.ResetScreen();
        _skipOnlineMenu = true;
        open();
    }

    /// <summary>Le menu « En ligne » reste accessible par ici : c'est le seul chemin vers « Trouver une partie ».</summary>
    private static void OpenModes()
    {
        _skipOnlineMenu = false;
        Click(_menu!.playButton);
    }

    /// <summary>Vrai pendant le retour vers notre liste. Le menu du jeu est fermé une fois son animation finie.</summary>
    private static bool SkipOnlineMenu(MainMenuManager menu, bool fullScreen)
    {
        if (!_skipOnlineMenu || fullScreen || !menu.onlineButtons.activeSelf) return false;
        if (menu.animating) return true;
        if (menu.enterCodeButtons.activeSelf) return false;

        menu.ResetScreen();
        _skipOnlineMenu = false;
        _playOpen = true;
        return true;
    }

    private static void OpenPlay()
    {
        _menu!.ResetScreen();
        _skipOnlineMenu = false;
        _playOpen = true;
    }

    private static void ClosePlay()
    {
        _menu!.ResetScreen();
        _skipOnlineMenu = false;
        _playOpen = false;
    }

    private static void Join()
    {
        // Sans compte autorisé à jouer en ligne, le bouton d'origine affiche l'explication du jeu.
        if (AccountManager.Instance.CanPlayOnline()) _menu!.OpenEnterCodeMenu(false);
        else Click(_menu!.createGameButton);
    }

    private static void ChangeRole(int step)
    {
        var count = HomeScreenArt.Roles.Length;
        _role = (_role + step + count) % count;
        var role = HomeScreenArt.Roles[_role];

        _previousScene.sprite = _scene.sprite;
        _scene.sprite = HomeScreenArt.Scene(role);
        _fade = 0f;
        _roleName.sprite = HomeScreenArt.Text("name-" + role.Key, new Vector2(1f, 1f));
        if (_description != null) _description.text = role.Description;
        _playItem.Color = _createItem.Color = role.Accent;
    }

    // ---- Affichage

    private static void Fade(bool panel)
    {
        _fade = Mathf.Min(1f, _fade + Time.deltaTime / FadeSeconds);
        var tint = panel ? Dimmed : Color.white;
        _scene.color = tint;
        // L'ancien décor est devant et s'efface.
        _previousScene.enabled = _fade < 1f;
        _previousScene.color = new Color(tint.r, tint.g, tint.b, 1f - _fade);
    }

    private static void Layout(bool panel)
    {
        var camera = Camera.main;
        if (camera == null) return;

        var halfHeight = camera.orthographicSize;
        var halfWidth = halfHeight * camera.aspect;
        var center = (Vector2)camera.transform.position;

        // Le décor couvre tout l'écran, posé sur le bas pour garder le sol visible sur un écran très large.
        var cover = Mathf.Max(halfHeight / 3f, halfWidth / (3f * NarrowAspect));
        foreach (var renderer in new[] { _scene, _previousScene })
        {
            renderer.transform.localScale = Vector3.one * cover;
            var position = renderer.transform.position;
            renderer.transform.position = new Vector3(center.x, center.y - halfHeight + 3f * cover, position.z);
        }

        // Sur un écran plus étroit que le 16:9, tout rétrécit pour que rien ne se chevauche.
        var scale = halfHeight / 3f * Mathf.Min(1f, camera.aspect / NarrowAspect);
        var unit = scale / HomeScreenArt.PixelsPerUnit;

        // Un panneau du jeu occupe la droite : la ligne du bas se resserre pour rester à sa gauche.
        var minorScale = panel ? 0.72f : 1f;

        foreach (var item in Items)
        {
            // Un bouton masqué pendant le survol ne reçoit pas toujours la sortie de la souris.
            if (!item.Transform.gameObject.activeInHierarchy) item.Hovered = false;
            var target = item.Hovered && item.Slides ? HoverShift : 0f;
            item.Shift = Mathf.MoveTowards(item.Shift, target, HoverShift * Time.deltaTime / 0.15f);

            var minor = MinorItems.Contains(item);
            var x = minor ? 110f + (item.Position.x - 110f) * minorScale : item.Position.x + item.Shift;
            var left = item.Side == Side.Left;
            // Les lignes du bas partent du bas de l'écran, les autres du haut.
            var fromBottom = item.Position.y > 900f;
            var y = fromBottom ? center.y - halfHeight + (1080f - item.Position.y) * unit : center.y + halfHeight - item.Position.y * unit;
            item.Transform.position = new Vector3(
                left ? center.x - halfWidth + x * unit : center.x + halfWidth - x * unit, y, item.Transform.position.z);
            item.Transform.localScale = Vector3.one * (scale * (minor ? minorScale : 1f));
            if (item.Renderer != null) item.Renderer.color = item.Hovered ? Color.white : item.Color;
        }
    }

    // ---- Construction

    private static GameObject Group(string name)
    {
        var group = new GameObject(name) { layer = _root!.layer };
        group.transform.SetParent(_root.transform, false);
        return group;
    }

    private static SpriteRenderer Sprite(string name, Transform parent, Sprite? sprite)
    {
        var go = new GameObject(name) { layer = _root!.layer };
        go.transform.SetParent(parent, false);
        var renderer = go.AddComponent<SpriteRenderer>();
        renderer.sprite = sprite;
        return renderer;
    }

    private static void PlaceScene(SpriteRenderer renderer, float z)
    {
        renderer.transform.position = new Vector3(0f, 0f, z);
        if (_wall == null) return;
        renderer.sortingLayerID = _wall.sortingLayerID;
        renderer.sortingOrder = _wall.sortingOrder;
        _wall.enabled = false;
    }

    /// <summary>Place un texte dont on donne le coin haut gauche (ou haut droit), en pixels depuis ce bord.</summary>
    private static Item Text(string name, Transform parent, Side side, float x, float y, Color color)
    {
        var renderer = Sprite(name, parent, HomeScreenArt.Text(name, new Vector2(side == Side.Left ? 0f : 1f, 1f)));
        var position = new Vector2(x - HomeScreenArt.Margin, y - HomeScreenArt.Margin);
        var item = new Item(renderer.transform, side, position, renderer) { Color = color };
        Items.Add(item);
        return item;
    }

    private static Item Button(string name, Transform parent, float y, Color color, Action action, float x = 110f)
    {
        var item = Text(name, parent, Side.Left, x, y, color);
        item.Slides = true;
        MakeClickable(item, action);
        return item;
    }

    private static void Chevron(string name, float right, int step)
    {
        var item = Text(name, _caption.transform, Side.Right, right, 956f, new Color(1f, 1f, 1f, 0.85f));
        MakeClickable(item, () => ChangeRole(step));
    }

    private static void MakeClickable(Item item, Action action)
    {
        var go = item.Transform.gameObject;
        var bounds = item.Renderer!.sprite.bounds;
        var collider = go.AddComponent<BoxCollider2D>();
        collider.offset = bounds.center;
        // La marge transparente n'est pas cliquable, pour que deux lignes voisines ne se chevauchent pas.
        var margin = 2f * HomeScreenArt.Margin / HomeScreenArt.PixelsPerUnit;
        collider.size = new Vector2(bounds.size.x - margin, bounds.size.y - margin);

        var template = _menu!.playButton;
        var button = go.AddComponent<PassiveButton>();
        button.ClickSound = template.ClickSound;
        button.HoverSound = template.HoverSound;
        button.OnClick = new UnityEngine.UI.Button.ButtonClickedEvent();
        button.OnClick.AddListener(action);
        button.OnMouseOver = new UnityEngine.Events.UnityEvent();
        button.OnMouseOver.AddListener((Action)(() => item.Hovered = true));
        button.OnMouseOut = new UnityEngine.Events.UnityEvent();
        button.OnMouseOut.AddListener((Action)(() => item.Hovered = false));
    }

    /// <summary>Pastille à côté de « Boutique » quand le jeu signale des nouveautés.</summary>
    private static GameObject? Dot(Item shop)
    {
        var source = _menu!.NewStoreItemsIcon.GetComponentInChildren<SpriteRenderer>(true);
        if (source == null || source.sprite == null) return null;
        var dot = Sprite("NewItems", shop.Transform, source.sprite);
        dot.color = source.color;
        var size = source.sprite.bounds.size;
        dot.transform.localScale = Vector3.one * (0.22f / Mathf.Max(size.x, size.y));
        dot.transform.localPosition = new Vector3(shop.Renderer!.sprite.bounds.size.x + 0.08f, -0.3f, 0f);
        return dot.gameObject;
    }

    /// <summary>Petit texte écrit avec une police du jeu, celle du numéro de version.</summary>
    private static TextMeshPro SmallText(TMP_FontAsset font, Transform parent, Side side, float x, float y, Color color, string content)
    {
        var go = new GameObject("SmallText") { layer = _root!.layer };
        go.transform.SetParent(parent, false);
        var text = go.AddComponent<TextMeshPro>();
        text.font = font;
        text.fontSize = 1.33f;
        text.color = color;
        text.alignment = side == Side.Left ? TextAlignmentOptions.TopLeft : TextAlignmentOptions.TopRight;
        text.enableWordWrapping = false;
        text.rectTransform.pivot = new Vector2(side == Side.Left ? 0f : 1f, 1f);
        text.rectTransform.sizeDelta = new Vector2(4.2f, 0.3f);
        text.text = content;
        Items.Add(new Item(go.transform, side, new Vector2(x, y)));
        return text;
    }
}
