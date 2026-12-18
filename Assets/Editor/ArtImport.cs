using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

/// <summary>
/// 1) Автонастройка импорта PNG из Assets/Art: тип, опора и 9-slice — при первом импорте, разрешение и сжатие — всегда (ApplyQuality):
///    персонажи, кадры и рельеф — PPU 200, фоны и интерфейс — PPU 100; точка опоры кадров берётся из Assets/Art/Anim/clips.json.
/// 2) Tools → Корни → Собрать клипы анимаций — SpriteClip для героя, врагов и босса.
///    Интерфейс (Assets/Art/UI) — PPU 100, центр, у рамок frame/prompt/bossbar сразу заданы границы 9-slice.
/// 3) Tools → Корни → Построить уровень — собирает сцену из Assets/Art/Level/&lt;зона&gt;/level.json:
///    рельеф, фоны с параллаксом, коллайдеры (слой Ground), шипы (Hazard), границы камеры и метки врагов.
/// </summary>
public class ArtImport : AssetPostprocessor
{
    const string AnimRoot = "Assets/Art/Anim";
    const string ClipsDir = AnimRoot + "/Clips";
    const string LevelRoot = "Assets/Art/Level";
    const string UIRoot = "Assets/Art/UI";

    [System.Serializable] class ClipInfo { public string name; public string folder; public float fps; public bool loop; public float pivotX = 0.5f; public float pivotY; }
    [System.Serializable] class ClipList { public ClipInfo[] clips; }

    static ClipList cachedClips;

    static ClipList LoadClips()
    {
        string path = AnimRoot + "/clips.json";
        if (!File.Exists(path)) return null;
        return cachedClips ??= JsonUtility.FromJson<ClipList>(File.ReadAllText(path));
    }

    void OnPreprocessTexture()
    {
        if (!assetPath.StartsWith("Assets/Art/")) return;
        var ti = (TextureImporter)assetImporter;
        ApplyQuality(ti, assetPath); // разрешение и сжатие — всегда по правилам ниже
        if (!assetImporter.importSettingsMissing) return;
        string file = Path.GetFileNameWithoutExtension(assetPath);
        bool level = assetPath.StartsWith(LevelRoot);
        bool ui = assetPath.StartsWith(UIRoot);

        ti.textureType = TextureImporterType.Sprite;
        ti.spriteImportMode = SpriteImportMode.Single;
        ti.alphaIsTransparency = true;
        ti.maxTextureSize = 4096;

        var s = new TextureImporterSettings();
        ti.ReadTextureSettings(s);
        s.spriteMeshType = SpriteMeshType.FullRect;
        s.spriteAlignment = (int)SpriteAlignment.Custom;
        s.spritePivot = ui ? new Vector2(0.5f, 0.5f) : PivotFor(assetPath, file, level);
        if (ui) s.spriteBorder = UIBorder(file);
        ti.SetTextureSettings(s);
        ApplyQuality(ti, assetPath); // SetTextureSettings перезаписывает фильтр и мип-карты
    }

    /// <summary>
    /// Разрешение и сжатие. Кадры персонажей, спрайты и рельеф нарисованы вдвое крупнее (PPU 200) — на экране
    /// 2560–3024 px они не мылятся. Фоны, силуэты и интерфейс — PPU 100.
    /// Сжатие BC7 (CompressedHQ) — в 4 раза легче несжатых текстур почти без потерь для рисунка.
    /// Мип-карт нет намеренно: у картинок не степени двойки Unity с мип-картами молча оставляет текстуру несжатой
    /// (билд был 1,6 ГБ вместо ~0,4). Стороны, не кратные 4, тоже не сжимаются — такие картинки остаются RGBA32.
    /// </summary>
    public static bool ApplyQuality(TextureImporter ti, string path)
    {
        string file = Path.GetFileNameWithoutExtension(path);
        bool level = path.StartsWith(LevelRoot), ui = path.StartsWith(UIRoot);
        bool hiRes = !ui && (!level || file.StartsWith("terrain_"));
        float ppu = hiRes ? 200 : 100;
        const FilterMode filter = FilterMode.Bilinear;
        const TextureImporterCompression compression = TextureImporterCompression.CompressedHQ;
        if (Mathf.Approximately(ti.spritePixelsPerUnit, ppu) && !ti.mipmapEnabled && ti.filterMode == filter &&
            ti.textureCompression == compression && ti.maxTextureSize == 4096) return false;
        ti.spritePixelsPerUnit = ppu;
        ti.mipmapEnabled = false;
        ti.filterMode = filter;
        ti.textureCompression = compression;
        ti.maxTextureSize = 4096;
        return true;
    }

    /// <summary>Применить правила ApplyQuality ко всем картинкам Assets/Art (переимпорт только изменённых).</summary>
    [MenuItem("Tools/Корни/Обновить импорт текстур (сжатие, разрешение)")]
    public static int ReapplyTextureSettings()
    {
        var changed = AssetDatabase.FindAssets("t:Texture2D", new[] { "Assets/Art" })
            .Select(AssetDatabase.GUIDToAssetPath).Distinct()
            .Where(p => AssetImporter.GetAtPath(p) is TextureImporter ti && ApplyQuality(ti, p)).ToList();
        AssetDatabase.StartAssetEditing();
        try { foreach (var p in changed) AssetImporter.GetAtPath(p).SaveAndReimport(); }
        finally { AssetDatabase.StopAssetEditing(); }
        Debug.Log($"Импорт текстур обновлён: {changed.Count} файлов");
        return changed.Count;
    }

    /// <summary>9-slice рамок интерфейса (лево, низ, право, верх, в пикселях текстуры): углы не тянутся, тянутся только прямые края.</summary>
    static Vector4 UIBorder(string file) => file switch
    {
        "frame" => new Vector4(150, 150, 150, 150),
        "prompt" => new Vector4(70, 0, 70, 0),
        "bossbar" => new Vector4(110, 0, 110, 0),
        _ => Vector4.zero,
    };

    static Vector2 PivotFor(string path, string file, bool level)
    {
        if (level)
        {
            if (file.StartsWith("terrain_")) return new Vector2(0f, 1f);  // верхний левый угол куска
            if (file.StartsWith("fg_")) return new Vector2(0.5f, 0f);
            return new Vector2(0.5f, 0.5f);
        }
        if (path.StartsWith(AnimRoot))
        {
            string dir = Path.GetDirectoryName(path).Replace('\\', '/');
            var info = LoadClips()?.clips.FirstOrDefault(c => dir.EndsWith("/" + c.folder));
            if (info != null) return new Vector2(info.pivotX, info.pivotY);
        }
        if (file is "flyer" or "pickup" or "life_heart" or "projectile") return new Vector2(0.5f, 0.5f);
        return new Vector2(0.5f, 0f);
    }

    // ------------------------------------------------------------------ клипы
    [MenuItem("Tools/Корни/Собрать клипы анимаций")]
    public static void BuildClips()
    {
        cachedClips = null;
        var list = LoadClips();
        if (list == null) { Debug.LogError($"Нет {AnimRoot}/clips.json: запустите python3 Tools/gen_hero_anim.py"); return; }
        if (!AssetDatabase.IsValidFolder(ClipsDir)) AssetDatabase.CreateFolder(AnimRoot, "Clips");

        int made = 0;
        foreach (var c in list.clips)
        {
            string folder = $"{AnimRoot}/{c.folder}";
            if (!AssetDatabase.IsValidFolder(folder)) { Debug.LogWarning($"Нет папки {folder}"); continue; }
            var sprites = AssetDatabase.FindAssets("t:Sprite", new[] { folder })
                .Select(AssetDatabase.GUIDToAssetPath).Distinct().OrderBy(p => p)
                .Select(AssetDatabase.LoadAssetAtPath<Sprite>).Where(s => s).ToArray();
            if (sprites.Length == 0) { Debug.LogWarning($"Нет кадров в {folder}"); continue; }

            string assetPath = $"{ClipsDir}/{c.name}.asset";
            var clip = AssetDatabase.LoadAssetAtPath<SpriteClip>(assetPath);
            if (!clip) { clip = ScriptableObject.CreateInstance<SpriteClip>(); AssetDatabase.CreateAsset(clip, assetPath); }
            clip.frames = sprites;
            clip.fps = c.fps;
            clip.loop = c.loop;
            EditorUtility.SetDirty(clip);
            made++;
        }
        AssetDatabase.SaveAssets();
        Debug.Log($"Клипов собрано: {made} → {ClipsDir}");
    }

    // ------------------------------------------------------------------ уровень
    [System.Serializable] class Rect2 { public float x, y, w, h; public string kind; }
    [System.Serializable] class Chunk { public string file; public float x, w; }
    [System.Serializable] class Spawn { public string type; public float x, y, h; public int face = 1; public float[] patrol; public string side, to, kind; }
    [System.Serializable] class LevelData
    {
        public string zone, title, next; public float width, height, pixelsPerUnit = 100; public float[] spawn; public bool arena;
        public Chunk[] chunks; public Rect2[] solids, hazards; public Spawn[] enemies, props; public Rect2 arenaRect;
    }
    const string SpritesDir = "Assets/Art/Sprites";

    [MenuItem("Tools/Корни/Построить уровень/Тихие Корни")] static void BuildRoots() => BuildLevel("roots");
    [MenuItem("Tools/Корни/Построить уровень/Пепельные залы (арена)")] static void BuildAsh() => BuildLevel("ash");

    static void BuildLevel(string zone)
    {
        string dir = $"{LevelRoot}/{zone}";
        string json = $"{dir}/level.json";
        if (!File.Exists(json)) { Debug.LogError($"Нет {json}: запустите python3 Tools/gen_level.py"); return; }
        var d = JsonUtility.FromJson<LevelData>(File.ReadAllText(json));
        float ppu = d.pixelsPerUnit;
        Vector3 P(float x, float y) => new(x / ppu, -y / ppu, 0); // в JSON y растёт вниз
        Sprite S(string f) => AssetDatabase.LoadAssetAtPath<Sprite>($"{dir}/{f}");

        var root = new GameObject($"Level_{zone}");
        Undo.RegisterCreatedObjectUndo(root, "Построить уровень");
        int ground = LayerMask.NameToLayer("Ground");
        if (ground < 0) Debug.LogWarning("Нет слоя Ground — создайте его (README) и назначьте Solids.");

        // рельеф
        var art = new GameObject("Terrain");
        art.transform.SetParent(root.transform, false);
        foreach (var c in d.chunks)
        {
            var go = new GameObject(c.file);
            go.transform.SetParent(art.transform, false);
            go.transform.localPosition = P(c.x, 0);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = S(c.file);
            sr.sortingOrder = 0;
        }

        // фоны и передний план — та же математика, что в превью: слои привязаны к кадру камеры (16×9),
        // фон всегда закрывает кадр, силуэты переднего плана держатся у нижнего края экрана
        Vector3 mid = P(d.width / 2, d.height / 2);
        const float viewW = 16f, viewH = 9f;
        float W = d.width / ppu, H = d.height / ppu;
        var camTopLeft = new Vector3(viewW / 2, -viewH / 2, 0); // центр камеры, когда она в левом верхнем углу комнаты
        void Backdrop(string name, string file, float cap, int order)
        {
            var s = S(file);
            if (!s) return;
            float iw = s.rect.width / s.pixelsPerUnit, ih = s.rect.height / s.pixelsPerUnit;
            float rx = Mathf.Max(0, W - viewW), ry = Mathf.Max(0, H - viewH);
            float kx = rx > 0 ? Mathf.Min(cap, (iw - viewW) / rx) : 0, ky = ry > 0 ? Mathf.Min(cap, (ih - viewH) / ry) : 0;
            float ox = (iw - viewW - rx * kx) / 2, oy = (ih - viewH - ry * ky) / 2;
            // k — на сколько картинка сдвигается относительно экрана; слой идёт за камерой на 1 − k
            var center = new Vector3(-ox + iw / 2, oy - ih / 2, 0);
            AddLayer(root, name, s, camTopLeft, center - camTopLeft, 1 - kx, (1 - ky) / (1 - kx), order);
        }
        Backdrop("BG Far", "bg_far.png", 0.2f, -100);
        Backdrop("BG Mid", "bg_mid.png", 0.5f, -60);

        // передний план: относительно экрана силуэты едут в 1.3 раза быстрее по X и в 1.1 — по Y
        float camLow = -(H - viewH / 2);
        var fgRef = new Vector3(viewW / 2, camLow, 0); // камера в левом нижнем углу комнаты
        var fg = AddLayer(root, "Foreground", null, fgRef, Vector3.zero, -0.3f, 1f / 3f, 50);
        float layerYAtTop = camLow - 0.1f * (-viewH / 2 - camLow);
        string[] kinds = { "fg_grass.png", "fg_rock.png", "fg_roots.png" };
        float span = W * 1.3f + 4f;
        int k = 0;
        for (float x = 2.5f; x < span; x += 10.5f + (k * 337 % 500) / ppu, k++)
        {
            string f = kinds[k % 3];
            var sprite = S(f);
            if (!sprite) continue;
            float w = sprite.rect.width / sprite.pixelsPerUnit, h = sprite.rect.height / sprite.pixelsPerUnit;
            var go = new GameObject(f);
            go.transform.SetParent(fg.transform, false);
            bool top = f == "fg_roots.png"; // корни свисают с потолка и видны, когда камера наверху
            float y = top ? -0.7f * h - layerYAtTop : -viewH / 2 - 0.28f * h;
            go.transform.localPosition = new Vector3(x - viewW / 2 + w / 2, y, 0);
            go.AddComponent<SpriteRenderer>().sprite = sprite;
        }

        // коллайдеры
        var solids = new GameObject("Solids");
        solids.transform.SetParent(root.transform, false);
        if (ground >= 0) solids.layer = ground;
        foreach (var r in d.solids)
        {
            // rock — порода, root — корень-мост, shelf — гриб-полка (тонкие, 0.3 юнита)
            var go = new GameObject($"{r.kind} {r.x}:{r.y}");
            go.transform.SetParent(solids.transform, false);
            if (ground >= 0) go.layer = ground;
            go.transform.localPosition = P(r.x + r.w / 2, r.y + r.h / 2);
            go.AddComponent<BoxCollider2D>().size = new Vector2(r.w / ppu, r.h / ppu);
        }
        foreach (var r in d.hazards)
        {
            var go = new GameObject("Hazard (шипы)");
            go.transform.SetParent(root.transform, false);
            go.transform.localPosition = P(r.x + r.w / 2, r.y + r.h / 2);
            var bc = go.AddComponent<BoxCollider2D>();
            bc.size = new Vector2(r.w / ppu, r.h / ppu);
            bc.isTrigger = true;
            go.AddComponent<Hazard>();
        }

        // границы комнаты для камеры
        var bounds = new GameObject("RoomBounds");
        bounds.transform.SetParent(root.transform, false);
        bounds.transform.localPosition = mid;
        var rb = bounds.AddComponent<RoomBounds>();
        var so = new SerializedObject(rb);
        so.FindProperty("size").vector2Value = new Vector2(d.width / ppu, d.height / ppu);
        var arenaProp = so.FindProperty("isArena");
        if (arenaProp != null) arenaProp.boolValue = false;
        so.ApplyModifiedPropertiesWithoutUndo();

        // объекты уровня: корневые двери, печать, семена жизни, ворота и арена
        var objects = new GameObject("Objects");
        objects.transform.SetParent(root.transform, false);
        var gates = new System.Collections.Generic.List<GameObject>();
        GameObject Obj(string name, string sprite, float x, float y, float h = 0)
        {
            var go = new GameObject(name);
            go.transform.SetParent(objects.transform, false);
            go.transform.localPosition = P(x, y);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = AssetDatabase.LoadAssetAtPath<Sprite>($"{SpritesDir}/{sprite}.png");
            sr.sortingOrder = 5;
            if (h > 0 && sr.sprite) go.transform.localScale = new Vector3(1, (h + 30) / ppu / sr.sprite.bounds.size.y, 1);
            return go;
        }
        foreach (var p in d.props)
        {
            if (p.type == "door")
            {
                bool seal = p.side == "boss";
                var go = Obj(seal ? "Seal Door (печать Хранителя)" : "Root Door (ломается справа)", "door", p.x, p.y, p.h);
                if (ground >= 0) go.layer = ground;
                var bc = go.AddComponent<BoxCollider2D>();
                bc.size = new Vector2(0.5f / go.transform.localScale.x, p.h / ppu / go.transform.localScale.y);
                bc.offset = new Vector2(0, bc.size.y / 2);
                var w = new SerializedObject(go.AddComponent<BreakableWall>());
                w.FindProperty("breakableFrom").enumValueIndex = (int)(seal ? BreakableWall.Side.Sealed : BreakableWall.Side.Right);
                w.FindProperty("id").stringValue = $"{zone}:door:{p.x}";
                w.ApplyModifiedPropertiesWithoutUndo();
            }
            else if (p.type == "pickup")
            {
                var go = Obj("Life Seed (+1 сердце)", "life_heart", p.x, p.y - 110);
                go.AddComponent<CircleCollider2D>().isTrigger = true;
                var ls = new SerializedObject(go.AddComponent<LifeSeed>());
                ls.FindProperty("id").stringValue = $"{zone}:seed:{p.x}";
                ls.ApplyModifiedPropertiesWithoutUndo();
            }
            else if (p.type == "gate")
            {
                var go = Obj("Arena Gate", "gate", p.x, p.y, p.h);
                if (ground >= 0) go.layer = ground;
                var bc = go.AddComponent<BoxCollider2D>();
                bc.size = new Vector2(0.7f, p.h / ppu / go.transform.localScale.y);
                bc.offset = new Vector2(0, bc.size.y / 2);
                go.SetActive(false); // включает BossArena на время боя
                gates.Add(go);
            }
        }
        if (d.arenaRect != null && d.arenaRect.w > 0)
        {
            var a = d.arenaRect;
            var arena = new GameObject("Boss Arena");
            arena.transform.SetParent(root.transform, false);
            arena.transform.localPosition = P(a.x + a.w / 2, a.y + a.h / 2);
            var trig = arena.AddComponent<BoxCollider2D>();
            trig.isTrigger = true;
            // вход в бой — когда игрок прошёл ворота и сделал пару шагов
            trig.size = new Vector2((a.w - 400) / ppu, a.h / ppu);
            trig.offset = new Vector2(200 / ppu, 0);
            var cam = new GameObject("Arena Bounds");
            cam.transform.SetParent(arena.transform, false);
            var ab = cam.AddComponent<RoomBounds>();
            var abo = new SerializedObject(ab);
            abo.FindProperty("size").vector2Value = new Vector2(a.w / ppu, (a.h + 120) / ppu);
            abo.FindProperty("isArena").boolValue = true;
            abo.ApplyModifiedPropertiesWithoutUndo();
            cam.transform.localPosition = new Vector3(0, -60 / ppu, 0);
            var ba = new SerializedObject(arena.AddComponent<BossArena>());
            var gp = ba.FindProperty("gates");
            gp.arraySize = gates.Count;
            for (int i = 0; i < gates.Count; i++) gp.GetArrayElementAtIndex(i).objectReferenceValue = gates[i];
            ba.FindProperty("arenaBounds").objectReferenceValue = ab;
            ba.ApplyModifiedPropertiesWithoutUndo();
            Debug.Log("Арена: перетащите префаб Хранителя на метку boss и в поле Boss компонента BossArena. " +
                      "В поле Boss Id у Seal Door впишите id Хранителя — печать спадёт после победы.");
        }

        // метки: где поставить игрока, врагов и объекты (перетащите на них свои префабы)
        var marks = new GameObject("Spawns");
        marks.transform.SetParent(root.transform, false);
        void Mark(string label, float x, float y)
        {
            var go = new GameObject(label);
            go.transform.SetParent(marks.transform, false);
            go.transform.localPosition = P(x, y);
            EditorGUIUtility.SetIconForObject(go, EditorGUIUtility.IconContent("sv_label_1").image as Texture2D);
        }
        if (d.spawn is { Length: 2 }) Mark("Player Start", d.spawn[0], d.spawn[1]);
        foreach (var e in d.enemies)
            Mark(e.patrol is { Length: 2 } ? $"{e.type} (патруль {e.patrol[0] / ppu:0.#}…{e.patrol[1] / ppu:0.#})" : e.type, e.x, e.y);
        foreach (var p in d.props)
            if (p.type is "bench" or "exit") Mark(p.type == "exit" ? $"exit → {p.to}" : "bench", p.x, p.y);

        Selection.activeGameObject = root;
        Debug.Log($"Уровень {zone} построен: {d.solids.Length} платформ, {d.hazards.Length} шипов, {d.enemies.Length} врагов. " +
                  "Поставьте префабы врагов на метки в Spawns.");
    }

    /// <summary>Слой параллакса: стоит в layerPos, когда камера в той же точке; картинка — в childPos относительно слоя.</summary>
    static GameObject AddLayer(GameObject root, string name, Sprite sprite, Vector3 layerPos, Vector3 childPos,
                               float depth, float verticalScale, int order)
    {
        var go = new GameObject(name);
        go.transform.SetParent(root.transform, false);
        go.transform.localPosition = layerPos;
        if (sprite)
        {
            var child = new GameObject(sprite.name);
            child.transform.SetParent(go.transform, false);
            child.transform.localPosition = childPos;
            child.AddComponent<SpriteRenderer>().sprite = sprite;
        }
        var layer = go.AddComponent<ParallaxLayer>();
        var so = new SerializedObject(layer);
        so.FindProperty("depth").floatValue = depth;
        so.FindProperty("verticalScale").floatValue = verticalScale;
        so.FindProperty("applyTint").boolValue = false;  // цвета уже в рисунке
        so.FindProperty("sortingOrder").intValue = order;
        so.ApplyModifiedPropertiesWithoutUndo();
        return go;
    }
}
