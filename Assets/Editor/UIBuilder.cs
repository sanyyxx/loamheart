using System.IO;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// Сборка интерфейса из Assets/Art/UI одной командой, со всеми ссылками между скриптами:
///   Tools → Корни → Интерфейс → Главное меню (в открытую сцену)
///   Tools → Корни → Интерфейс → HUD и пауза (префаб) → Assets/Prefabs/UI/HUD.prefab, положите в каждую комнату
/// Холст 1920×1080. Шрифт: первый TMP Font Asset из Assets/Fonts (например, Cormorant SC), иначе стандартный TMP
/// с капителью. Повторный запуск создаёт объект заново (старый удалите сами).
/// </summary>
public static class UIBuilder
{
    const string UIDir = "Assets/Art/UI";
    const string PrefabDir = "Assets/Prefabs/UI";
    const string HeroIdleDir = "Assets/Art/Anim/Hero/idle";

    static readonly Color Pale = new(0.87f, 0.96f, 0.95f);
    static readonly Color Muted = new(0.56f, 0.73f, 0.74f);
    static readonly Color Dim = new(0.24f, 0.35f, 0.38f, 0.8f);
    static readonly Color Cyan = new(0.21f, 0.94f, 1f);
    static readonly Color Ember = new(1f, 0.31f, 0.07f);
    static readonly Color EmberLag = new(1f, 0.85f, 0.7f, 0.9f);
    static readonly Color Ash = new(1f, 0.89f, 0.82f);

    // ------------------------------------------------------------------ главное меню
    [MenuItem("Tools/Корни/Интерфейс/Главное меню (в открытую сцену)")]
    static void BuildMainMenu()
    {
        if (!CheckArt()) return;
        var canvas = MakeCanvas("Main Menu", 0);
        var root = canvas.transform;
        var menu = canvas.gameObject.AddComponent<MainMenu>();
        var parallax = canvas.gameObject.AddComponent<UIParallax>();
        var cursor = canvas.gameObject.AddComponent<UIMenuCursor>();

        // фон: картина 16:9 накрывает экран любого формата, с запасом 10 % на параллакс
        var bg = Make("Background", root); Stretch(bg);
        var backdrop = Img("Backdrop", bg, null);
        backdrop.color = new Color(0.01f, 0.03f, 0.05f);
        Stretch(backdrop.rectTransform);
        var scene = Make("Scene", bg, typeof(AspectRatioFitter));
        var fit = scene.GetComponent<AspectRatioFitter>();
        fit.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent; fit.aspectRatio = 16f / 9f;
        scene.localScale = Vector3.one * 1.1f;

        var far = Layer("Far", scene, "menu_far");
        var mid = Layer("Mid", scene, "menu_mid");
        // свечение Сердца Корней: в картинке 1760×990 семя в точке (1100, 473)
        var glow = Img("Heart Glow", mid, S("glow"));
        glow.color = new Color(0.55f, 1f, 1f, 0.8f);
        AnchorAt(glow.rectTransform, new Vector2(1100f / 1760, 1 - 473f / 990), new Vector2(0.5f, 0.5f), new Vector2(700, 700));
        glow.gameObject.AddComponent<UIPulse>();
        var motes = Make("Spores", scene, typeof(UIMotes)); Stretch(motes);
        SetField(motes.GetComponent<UIMotes>(), "sprite", S("glow"));
        var fg = Layer("Foreground", scene, "menu_fg");
        // герой стоит на уступе справа и смотрит на Сердце
        var idle = Frames(HeroIdleDir);
        if (idle.Length > 0)
        {
            var hero = Img("Hero", fg, idle[0]);
            var sp = idle[0];
            var size = new Vector2(320, 320 * sp.rect.height / sp.rect.width);
            AnchorAt(hero.rectTransform, new Vector2(1530f / 1760, 1 - 750f / 990), sp.pivot / sp.rect.size, size);
            hero.rectTransform.localScale = new Vector3(-1, 1, 1);
            hero.color = new Color(0.62f, 0.62f, 0.62f);
            var anim = hero.gameObject.AddComponent<UIImageFrames>();
            anim.frames = idle; anim.fps = 12;
        }
        var vig = Img("Vignette", scene, S("vignette")); Stretch(vig.rectTransform);
        SetField(parallax, "layers", new[]
        {
            new UIParallax.Layer { rect = far, strength = 14 },
            new UIParallax.Layer { rect = mid, strength = 30 },
            new UIParallax.Layer { rect = motes, strength = 46 },
            new UIParallax.Layer { rect = fg, strength = 68 },
        });

        // логотип и пункты (в превью: 700 px на 1600 → здесь ×1.2)
        var logoGroup = Make("Logo", root, typeof(CanvasGroup));
        AnchorAt(logoGroup, new Vector2(0, 1), new Vector2(0, 1), new Vector2(900, 315), new Vector2(110, -70));
        var logo = Img("Image", logoGroup, S("logo")); Stretch(logo.rectTransform); logo.preserveAspect = true;

        var items = Make("Items", root, typeof(CanvasGroup));
        AnchorAt(items, new Vector2(0, 1), new Vector2(0.5f, 1), new Vector2(720, 420), new Vector2(115 + 420, -470));
        Column(items, 4);
        var start = MenuButton(items, "Начать", 56, menu.NewGame);
        var cont = MenuButton(items, "Продолжить", 56, menu.Continue);
        MenuButton(items, "Настройки", 56, menu.OpenSettings);
        MenuButton(items, "Об игре", 56, menu.OpenAbout);
        MenuButton(items, "Выход", 56, menu.Quit);

        var hint = Text("Hint", root, "↑ ↓ — выбор · Enter — подтвердить · Esc — назад", 26, new Color(0.43f, 0.6f, 0.64f));
        AnchorAt(hint.rectTransform, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(1200, 40), new Vector2(0, 26));

        // панели
        var settings = Panel("Settings", root, "Настройки", null);
        var shake = SettingButton(settings, "Тряска экрана", SettingToggle.Setting.ScreenShake);
        SettingButton(settings, "Частицы", SettingToggle.Setting.Particles);
        VolumeRow(settings, "Громкость", VolumeChannel.Master);
        VolumeRow(settings, "Музыка", VolumeChannel.Music);
        VolumeRow(settings, "Эффекты", VolumeChannel.Effects);
        MenuButton(settings, "Назад", 48, menu.ClosePanel);

        var about = Panel("About", root,
            "Об игре",
            "<i>Loamheart</i> — сердце в перегное. Под лесом спит Сердце Корней. Маленький росток-хранитель спускается к нему через пещеры, где корни срослись со скалой.\n\n" +
            "<b>← →</b>  идти     <b>Пробел / Z</b>  прыжок, в воздухе — ещё раз     <b>Shift / C</b>  рывок\n" +
            "<b>X / J</b>  удар (два подряд — связка), с ↑ или ↓ — вверх и вниз\n" +
            "<b>H / F</b>  держать — лечение     <b>↑ у скамейки</b>  отдых и сохранение     <b>Esc</b>  пауза\n\n" +
            // CC-BY требует указать автора — строка для титров из SOUNDS.md
            "<size=70%>Музыка: Эрик Сати — «Гимнопедия № 1», «Гносьенна № 1» (общественное достояние). " +
            "'Anabasis II' by Scott Buckley — released under CC-BY 4.0. www.scottbuckley.com.au\n" +
            "Звуки (CC0): Kenney, artisticdude, rubberduck, trazzz123, Darsycho, JaggedStone, Paul Wortmann.</size>");
        var back = MenuButton(about, "Назад", 48, menu.ClosePanel);

        var (left, right) = Cursors(root);
        SetField(cursor, "left", left); SetField(cursor, "right", right);

        SetField(menu, "continueButton", cont);
        SetField(menu, "firstSelected", start.gameObject);
        SetField(menu, "settingsPanel", PanelRoot(settings));
        SetField(menu, "settingsFirst", shake.gameObject);
        SetField(menu, "aboutPanel", PanelRoot(about));
        SetField(menu, "aboutFirst", back.gameObject);
        SetField(menu, "logoGroup", logoGroup.GetComponent<CanvasGroup>());
        SetField(menu, "itemsGroup", items.GetComponent<CanvasGroup>());
        PanelRoot(settings).SetActive(false);
        PanelRoot(about).SetActive(false);

        EnsureEventSystem();
        Undo.RegisterCreatedObjectUndo(canvas.gameObject, "Главное меню");
        EditorSceneManager.MarkSceneDirty(canvas.gameObject.scene);
        Selection.activeGameObject = canvas.gameObject;
        Debug.Log("Главное меню собрано. В компоненте MainMenu укажите First Scene и музыку; сцена меню должна быть первой в Build Profiles → Scene List.");
    }

    // ------------------------------------------------------------------ HUD и пауза
    [MenuItem("Tools/Корни/Интерфейс/HUD и пауза (префаб)")]
    static void BuildHud()
    {
        if (!CheckArt()) return;
        Directory.CreateDirectory(PrefabDir);

        // одно сердце здоровья — отдельный префаб, HealthUI размножает его
        var heartGo = new GameObject("Heart", typeof(RectTransform), typeof(Image), typeof(LayoutElement));
        var heartImg = heartGo.GetComponent<Image>();
        heartImg.sprite = S("heart_full"); heartImg.raycastTarget = false; heartImg.preserveAspect = true;
        var le = heartGo.GetComponent<LayoutElement>(); le.preferredWidth = 72; le.preferredHeight = 78;
        var heartPrefab = PrefabUtility.SaveAsPrefabAsset(heartGo, $"{PrefabDir}/Heart.prefab").GetComponent<Image>();
        Object.DestroyImmediate(heartGo);

        var canvas = MakeCanvas("HUD", 10);
        var root = canvas.transform;

        // здоровье и душа — левый верхний угол
        var health = Make("Health", root, typeof(HealthUI));
        AnchorAt(health, new Vector2(0, 1), new Vector2(0, 1), new Vector2(700, 220), new Vector2(36, -22));
        var vessel = Make("Vessel", health);
        AnchorAt(vessel, new Vector2(0, 1), new Vector2(0, 1), new Vector2(206, 206), Vector2.zero);
        Stretch(Img("Back", vessel, S("vessel_back")).rectTransform);
        var fill = Img("Soul", vessel, S("vessel_fill"));
        Stretch(fill.rectTransform);
        fill.type = Image.Type.Filled; fill.fillMethod = Image.FillMethod.Vertical; fill.fillOrigin = (int)Image.OriginVertical.Bottom; fill.fillAmount = 0.4f;
        var ready = Img("Ready Glow", vessel, S("glow"));
        ready.color = new Color(0.55f, 1f, 1f, 0f);
        AnchorAt(ready.rectTransform, new Vector2(0.5f, 1 - 160f / 300), new Vector2(0.5f, 0.5f), new Vector2(210, 210));
        Stretch(Img("Frame", vessel, S("vessel_frame")).rectTransform);
        var hearts = Make("Hearts", health, typeof(HorizontalLayoutGroup));
        AnchorAt(hearts, new Vector2(0, 1), new Vector2(0, 1), new Vector2(560, 82), new Vector2(208, -58));
        var row = hearts.GetComponent<HorizontalLayoutGroup>();
        row.spacing = 0; row.childAlignment = TextAnchor.MiddleLeft; row.childControlWidth = row.childControlHeight = true;
        row.childForceExpandWidth = row.childForceExpandHeight = false;
        var hui = health.GetComponent<HealthUI>();
        SetField(hui, "maskPrefab", heartPrefab);
        SetField(hui, "masksParent", hearts);
        SetField(hui, "fullSprite", S("heart_full"));
        SetField(hui, "emptySprite", S("heart_empty"));
        SetField(hui, "energyFill", fill);
        SetField(hui, "readyGlow", ready);

        // название зоны
        var zone = Make("Zone Title", root, typeof(CanvasGroup), typeof(ZoneTitleUI), typeof(VerticalLayoutGroup));
        AnchorAt(zone, new Vector2(0.5f, 0.62f), new Vector2(0.5f, 0.5f), new Vector2(1400, 300), Vector2.zero);
        var zl = zone.GetComponent<VerticalLayoutGroup>();
        zl.childAlignment = TextAnchor.MiddleCenter; zl.childControlWidth = zl.childControlHeight = true; zl.childForceExpandWidth = zl.childForceExpandHeight = false; zl.spacing = -8;
        var zt = Text("Title", zone, "Тихие Корни", 110, new Color(0.95f, 0.98f, 1f));
        var zdiv = Img("Divider", zone, S("divider")); zdiv.preserveAspect = true;
        var zle = zdiv.gameObject.AddComponent<LayoutElement>(); zle.preferredWidth = 620; zle.preferredHeight = 98;
        var zs = Text("Subtitle", zone, "Первая зона", 38, new Color(0.65f, 0.78f, 0.83f));
        zs.characterSpacing = 8;
        SetField(zone.GetComponent<ZoneTitleUI>(), "title", zt);
        SetField(zone.GetComponent<ZoneTitleUI>(), "subtitle", zs);

        // полоса босса: рамка bossbar.png 1120×120, дорожка внутри x 90…1030, y 56…74
        var bossHolder = Make("Boss Bar", root, typeof(BossHealthBar)); Stretch(bossHolder);
        var bar = Make("Bar", bossHolder);
        AnchorAt(bar, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(1200, 129), new Vector2(0, 30));
        var frame = Img("Frame", bar, S("bossbar")); Stretch(frame.rectTransform);
        var lag = BarFill("Lag", bar, EmberLag);
        var bfill = BarFill("Fill", bar, Ember);
        var bname = Text("Name", bar, "Хранитель Корней", 46, Ash);
        AnchorAt(bname.rectTransform, new Vector2(0.5f, 1), new Vector2(0.5f, 0), new Vector2(1000, 60), new Vector2(0, -22));
        var bh = bossHolder.GetComponent<BossHealthBar>();
        SetField(bh, "root", bar.gameObject);
        SetField(bh, "nameLabel", bname);
        SetField(bh, "fill", bfill);
        SetField(bh, "lagFill", lag);

        // пауза
        var pauseGo = Make("Pause", root, typeof(PauseMenu)); Stretch(pauseGo);
        var pm = pauseGo.GetComponent<PauseMenu>();
        var panel = Panel("Panel", pauseGo, "Пауза", null);
        var resume = MenuButton(panel, "Продолжить", 52, pm.Resume);
        MenuButton(panel, "Настройки", 52, pm.OpenSettings);
        MenuButton(panel, "В главное меню", 52, pm.QuitToMenu);
        var settings = Panel("Settings", pauseGo, "Настройки", null);
        var shake = SettingButton(settings, "Тряска экрана", SettingToggle.Setting.ScreenShake);
        SettingButton(settings, "Частицы", SettingToggle.Setting.Particles);
        VolumeRow(settings, "Громкость", VolumeChannel.Master);
        VolumeRow(settings, "Музыка", VolumeChannel.Music);
        VolumeRow(settings, "Эффекты", VolumeChannel.Effects);
        MenuButton(settings, "Назад", 48, pm.CloseSettings);
        SetField(pm, "panel", PanelRoot(panel));
        SetField(pm, "firstSelected", resume.gameObject);
        SetField(pm, "settingsPanel", PanelRoot(settings));
        SetField(pm, "settingsFirst", shake.gameObject);

        var cursor = canvas.gameObject.AddComponent<UIMenuCursor>();
        var (left, right) = Cursors(root);
        SetField(cursor, "left", left); SetField(cursor, "right", right);

        string path = $"{PrefabDir}/HUD.prefab";
        PrefabUtility.SaveAsPrefabAsset(canvas.gameObject, path);
        Object.DestroyImmediate(canvas.gameObject);
        AssetDatabase.SaveAssets();
        Selection.activeObject = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        EditorGUIUtility.PingObject(Selection.activeObject);
        Debug.Log($"HUD собран: {path}. Перетащите его в каждую комнату (или в сцену, которая живёт всю игру). EventSystem PauseMenu создаст сам, если его нет.");
    }

    // ------------------------------------------------------------------ детали
    static Canvas MakeCanvas(string name, int order)
    {
        var go = new GameObject(name, typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        go.layer = LayerMask.NameToLayer("UI");
        var c = go.GetComponent<Canvas>();
        c.renderMode = RenderMode.ScreenSpaceOverlay; c.sortingOrder = order;
        var sc = go.GetComponent<CanvasScaler>();
        sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        sc.referenceResolution = new Vector2(1920, 1080);
        sc.matchWidthOrHeight = 0.5f;
        return c;
    }

    static RectTransform Make(string name, Transform parent, params System.Type[] comps)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.layer = LayerMask.NameToLayer("UI");
        go.transform.SetParent(parent, false);
        foreach (var t in comps) go.AddComponent(t);
        return (RectTransform)go.transform;
    }

    static void Stretch(RectTransform rt)
    {
        rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
        rt.offsetMin = rt.offsetMax = Vector2.zero;
    }

    static void AnchorAt(RectTransform rt, Vector2 anchor, Vector2 pivot, Vector2 size, Vector2 pos = default)
    {
        rt.anchorMin = rt.anchorMax = anchor;
        rt.pivot = pivot;
        rt.sizeDelta = size;
        rt.anchoredPosition = pos;
    }

    static Image Img(string name, Transform parent, Sprite sprite)
    {
        var img = Make(name, parent, typeof(Image)).GetComponent<Image>();
        img.sprite = sprite;
        img.raycastTarget = false;
        return img;
    }

    static RectTransform Layer(string name, Transform parent, string sprite)
    {
        var img = Img(name, parent, S(sprite));
        Stretch(img.rectTransform);
        return img.rectTransform;
    }

    static Image BarFill(string name, RectTransform bar, Color color)
    {
        var img = Img(name, bar, S("bar"));
        img.color = color;
        img.type = Image.Type.Filled; img.fillMethod = Image.FillMethod.Horizontal; img.fillOrigin = (int)Image.OriginHorizontal.Left;
        var rt = img.rectTransform;
        rt.anchorMin = new Vector2(90f / 1120, 1 - 74f / 120);
        rt.anchorMax = new Vector2(1030f / 1120, 1 - 56f / 120);
        rt.offsetMin = rt.offsetMax = Vector2.zero;
        return img;
    }

    static TextMeshProUGUI Text(string name, Transform parent, string text, float size, Color color)
    {
        var t = Make(name, parent, typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
        var f = Font();
        if (f) t.font = f;
        else t.fontStyle = FontStyles.SmallCaps; // без своего шрифта хотя бы капитель, как в превью
        t.text = text;
        t.fontSize = size;
        t.color = color;
        t.alignment = TextAlignmentOptions.Center;
        t.raycastTarget = false;
        t.textWrappingMode = TextWrappingModes.NoWrap;
        return t;
    }

    static void Column(RectTransform rt, float spacing)
    {
        if (!rt.TryGetComponent(out VerticalLayoutGroup v)) v = rt.gameObject.AddComponent<VerticalLayoutGroup>();
        v.childAlignment = TextAnchor.UpperCenter;
        v.childControlWidth = v.childControlHeight = true;
        v.childForceExpandWidth = v.childForceExpandHeight = false;
        v.spacing = spacing;
    }

    /// <summary>Пункт меню: текст-кнопка. Цвет — Color Tint по тексту (выбран — белый, нет — приглушённый).</summary>
    static Button MenuButton(Transform parent, string label, float size, UnityAction action)
    {
        var rt = Make(label, parent, typeof(Image), typeof(Button), typeof(HorizontalLayoutGroup), typeof(UIMenuItem), typeof(UISound));
        rt.GetComponent<Image>().color = new Color(0, 0, 0, 0); // прозрачная зона клика
        var h = rt.GetComponent<HorizontalLayoutGroup>();
        h.padding = new RectOffset(36, 36, 2, 2); h.spacing = 18; h.childAlignment = TextAnchor.MiddleCenter;
        h.childControlWidth = h.childControlHeight = true; h.childForceExpandWidth = h.childForceExpandHeight = false;
        var t = Text("Label", rt, label, size, Color.white);
        var b = rt.GetComponent<Button>();
        b.targetGraphic = t;
        var cb = b.colors;
        cb.normalColor = Muted; cb.highlightedColor = Color.white; cb.selectedColor = Color.white;
        cb.pressedColor = Cyan; cb.disabledColor = Dim; cb.colorMultiplier = 1; cb.fadeDuration = 0.12f;
        b.colors = cb;
        if (action != null) UnityEventTools.AddPersistentListener(b.onClick, action);
        return b;
    }

    static Button SettingButton(Transform parent, string label, SettingToggle.Setting setting)
    {
        var b = MenuButton(parent, label, 48, null);
        var val = Text("Value", b.transform, "вкл", 48, Cyan);
        var st = b.gameObject.AddComponent<SettingToggle>();
        SetField(st, "setting", setting);
        SetField(st, "valueLabel", val);
        return b;
    }

    static void VolumeRow(Transform parent, string label, VolumeChannel channel)
    {
        var row = Make(label, parent, typeof(HorizontalLayoutGroup));
        var h = row.GetComponent<HorizontalLayoutGroup>();
        h.padding = new RectOffset(36, 36, 6, 6); h.spacing = 26; h.childAlignment = TextAnchor.MiddleCenter;
        h.childControlWidth = h.childControlHeight = true; h.childForceExpandWidth = h.childForceExpandHeight = false;
        var text = Text("Label", row, label, 42, Muted);
        text.gameObject.AddComponent<LayoutElement>().preferredWidth = 230;
        text.alignment = TextAlignmentOptions.Right;

        var go = DefaultControls.CreateSlider(new DefaultControls.Resources());
        go.name = "Slider";
        go.transform.SetParent(row, false);
        SetLayerRecursive(go, LayerMask.NameToLayer("UI"));
        var sle = go.AddComponent<LayoutElement>(); sle.preferredWidth = 340; sle.preferredHeight = 26;
        foreach (var img in go.GetComponentsInChildren<Image>(true))
        {
            img.sprite = S("bar");
            img.type = Image.Type.Simple;
            img.color = img.name switch
            {
                "Background" => new Color(0.02f, 0.07f, 0.1f),
                "Fill" => Cyan,
                _ => Pale, // ручка
            };
            if (img.name == "Handle") { img.sprite = S("seed_full"); img.preserveAspect = true; img.color = Color.white; }
        }
        var handle = go.transform.Find("Handle Slide Area/Handle") as RectTransform;
        if (handle) handle.sizeDelta = new Vector2(30, 18);
        go.AddComponent<VolumeSlider>();
        SetField(go.GetComponent<VolumeSlider>(), "channel", channel);
        go.AddComponent<UISound>();
        go.AddComponent<UIMenuItem>().cursorAnchor = row;
    }

    /// <summary>Панель в рамке из корней (9-slice) поверх затемнения. Возвращает контейнер для пунктов.</summary>
    static RectTransform Panel(string name, Transform parent, string title, string body)
    {
        var holder = Make(name, parent, typeof(Image));
        Stretch(holder);
        var dim = holder.GetComponent<Image>();
        dim.color = new Color(0, 0, 0, 0.72f); // затемнение и заодно ловит клики мимо панели

        var box = Make("Frame", holder, typeof(Image), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
        AnchorAt(box, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(840, 600));
        var fr = box.GetComponent<Image>();
        fr.sprite = S("frame"); fr.type = Image.Type.Sliced; fr.pixelsPerUnitMultiplier = 1.4f; fr.raycastTarget = false;
        var v = box.GetComponent<VerticalLayoutGroup>();
        v.padding = new RectOffset(130, 130, 100, 110); v.spacing = 6;
        v.childAlignment = TextAnchor.UpperCenter; v.childControlWidth = v.childControlHeight = true;
        v.childForceExpandWidth = v.childForceExpandHeight = false;
        var csf = box.GetComponent<ContentSizeFitter>();
        csf.horizontalFit = csf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        Text("Title", box, title, 66, new Color(0.95f, 0.98f, 1f));
        var div = Img("Divider", box, S("divider")); div.preserveAspect = true;
        var dle = div.gameObject.AddComponent<LayoutElement>(); dle.preferredWidth = 500; dle.preferredHeight = 80;
        if (!string.IsNullOrEmpty(body))
        {
            var t = Text("Body", box, body, 30, new Color(0.65f, 0.78f, 0.83f));
            t.textWrappingMode = TextWrappingModes.Normal;
            t.fontStyle = FontStyles.Normal;
            t.lineSpacing = 12;
            t.gameObject.AddComponent<LayoutElement>().preferredWidth = 880;
        }
        var items = Make("Items", box);
        Column(items, 2);
        return items;
    }

    /// <summary>Panel() возвращает список пунктов; сама панель (затемнение с рамкой) — на два уровня выше.</summary>
    static GameObject PanelRoot(RectTransform items) => items.parent.parent.gameObject;

    static (RectTransform, RectTransform) Cursors(Transform root)
    {
        var frames = Frames($"{UIDir}/cursor");
        RectTransform One(string name)
        {
            var img = Img(name, root, frames.Length > 0 ? frames[^1] : null);
            img.rectTransform.sizeDelta = new Vector2(122, 65);
            var a = img.gameObject.AddComponent<UIImageFrames>();
            a.frames = frames; a.fps = 28; a.loop = false;
            img.gameObject.SetActive(false);
            return img.rectTransform;
        }
        return (One("Cursor Left"), One("Cursor Right"));
    }

    static void EnsureEventSystem()
    {
        if (Object.FindAnyObjectByType<EventSystem>()) return;
        var es = new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));
        Undo.RegisterCreatedObjectUndo(es, "EventSystem");
    }

    // ------------------------------------------------------------------ ассеты
    static Sprite S(string name) => AssetDatabase.LoadAssetAtPath<Sprite>($"{UIDir}/{name}.png");

    static Sprite[] Frames(string dir)
    {
        if (!AssetDatabase.IsValidFolder(dir)) return new Sprite[0];
        return AssetDatabase.FindAssets("t:Texture2D", new[] { dir })
            .Select(g => AssetDatabase.GUIDToAssetPath(g)).Distinct().OrderBy(p => p)
            .Select(p => AssetDatabase.LoadAssetAtPath<Sprite>(p)).Where(s => s).ToArray();
    }

    static TMP_FontAsset font;
    static bool fontSearched;

    static TMP_FontAsset Font()
    {
        if (fontSearched) return font;
        fontSearched = true;
        if (!AssetDatabase.IsValidFolder("Assets/Fonts")) return null;
        var guid = AssetDatabase.FindAssets("t:TMP_FontAsset", new[] { "Assets/Fonts" }).FirstOrDefault();
        if (guid != null) font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(AssetDatabase.GUIDToAssetPath(guid));
        return font;
    }

    static bool CheckArt()
    {
        fontSearched = false;
        if (S("frame") && S("logo")) return true;
        EditorUtility.DisplayDialog("Нет арта интерфейса",
            "Не найдены спрайты в Assets/Art/UI. Запустите python3 Tools/gen_ui.py и дождитесь импорта.", "OK");
        return false;
    }

    static void SetLayerRecursive(GameObject go, int layer)
    {
        go.layer = layer;
        foreach (Transform c in go.transform) SetLayerRecursive(c.gameObject, layer);
    }

    /// <summary>Заполнить приватное [SerializeField]-поле через SerializedObject (как перетаскивание в инспекторе).</summary>
    static void SetField(Object target, string field, object value)
    {
        var so = new SerializedObject(target);
        var p = so.FindProperty(field);
        if (p == null) { Debug.LogWarning($"{target.GetType().Name}: нет поля {field}"); return; }
        switch (value)
        {
            case Object o: p.objectReferenceValue = o; break;
            case System.Enum e: p.enumValueIndex = System.Convert.ToInt32(e); break;
            case UIParallax.Layer[] layers:
                p.arraySize = layers.Length;
                for (int i = 0; i < layers.Length; i++)
                {
                    var el = p.GetArrayElementAtIndex(i);
                    el.FindPropertyRelative("rect").objectReferenceValue = layers[i].rect;
                    el.FindPropertyRelative("strength").floatValue = layers[i].strength;
                }
                break;
        }
        so.ApplyModifiedPropertiesWithoutUndo();
    }
}
