using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Звук одной кнопкой.
///   Tools → Корни → Звук → Создать звуковые события
///     Каждая папка Assets/Audio/SFX/&lt;событие&gt; становится SoundEvent в Assets/Audio/Events
///     (громкость, разброс высоты тона и интервал берутся из Assets/Audio/sfx.json, его пишет Tools/gen_audio.py).
///   Tools → Корни → Звук → Подставить звуки в выделенные объекты
///     Для выделенных объектов сцены и префабов заполняет пустые поля SoundEvent и AudioClip
///     (музыка меню, босса, фон) по таблице ниже. Заполненные руками поля не трогает.
///   Tools → Корни → Звук → Музыка и фон в ZoneStyle
///     Ассеты ZoneStyle с «roots»/«ash» в имени получают свою музыку и фон.
/// </summary>
public static class AudioImport
{
    const string SfxRoot = "Assets/Audio/SFX";
    const string EventsDir = "Assets/Audio/Events";
    const string MusicDir = "Assets/Audio/Music";
    const string AmbDir = "Assets/Audio/Ambience";

    // «Класс.поле» или просто «поле» → имя события (папки в Assets/Audio/SFX)
    static readonly Dictionary<string, string> EventFor = new()
    {
        ["PlayerController.footstepSound"] = "step", ["PlayerController.jumpSound"] = "jump",
        ["PlayerController.doubleJumpSound"] = "jump2", ["PlayerController.wallJumpSound"] = "jump",
        ["PlayerController.landSound"] = "land", ["PlayerController.dashSound"] = "dash",
        ["PlayerCombat.swingSound"] = "swing", ["PlayerCombat.hitSound"] = "hit",
        ["PlayerHealth.hurtSound"] = "hurt", ["PlayerHealth.healSound"] = "heal", ["PlayerHealth.deathSound"] = "death",
        ["BossEnemy.roarSound"] = "roar", ["BossEnemy.windUpSound"] = "boss_wind", ["BossEnemy.dashSound"] = "boss_dash",
        ["BossEnemy.wallHitSound"] = "slam", ["BossEnemy.jumpSound"] = "boss_jump", ["BossEnemy.slamSound"] = "slam",
        ["BossEnemy.shootSound"] = "shoot", ["BossEnemy.deathSound"] = "roar",
        ["BossEnemy.hitSound"] = "boss_hurt",
        ["ShooterEnemy.windUpSound"] = "shooter_wind", ["ShooterEnemy.shootSound"] = "shoot",
        ["BossArena.gateSound"] = "gate", ["Projectile.impactSound"] = "parry",
        ["BreakableWall.hitSound"] = "door_hit", ["BreakableWall.blockedSound"] = "blocked", ["BreakableWall.breakSound"] = "door_break",
        ["LifeSeed.pickupSound"] = "seed", ["AbilityPickup.pickupSound"] = "seed", ["Bench.restSound"] = "bench",
        ["UISound.hover"] = "ui_move", ["UISound.click"] = "ui_ok", ["SettingToggle.changeSound"] = "ui_move",
        ["openSound"] = "ui_ok", ["closeSound"] = "ui_back",
        // враги (EnemyBase и наследники)
        ["hitSound"] = "enemy_hurt", ["deathSound"] = "enemy_death", ["alertSound"] = "enemy_alert",
    };

    // поле AudioClip → файл без расширения в Music или Ambience
    static readonly Dictionary<string, string> ClipFor = new()
    {
        ["MainMenu.menuMusic"] = MusicDir + "/menu", ["MainMenu.menuAmbience"] = AmbDir + "/roots",
        ["BossArena.bossMusic"] = MusicDir + "/boss",
    };

    [System.Serializable] class Spec { public string name; public float vol = 0.8f, p0 = 0.95f, p1 = 1.05f, gap = 0.03f; }
    [System.Serializable] class SpecList { public Spec[] events; }

    [MenuItem("Tools/Корни/Звук/Создать звуковые события")]
    public static void BuildEvents()
    {
        if (!AssetDatabase.IsValidFolder(SfxRoot)) { Debug.LogError($"Нет {SfxRoot}: запустите python3 Tools/gen_audio.py"); return; }
        if (!AssetDatabase.IsValidFolder(EventsDir)) AssetDatabase.CreateFolder("Assets/Audio", "Events");
        var specs = new Dictionary<string, Spec>();
        string json = Path.Combine(Application.dataPath, "Audio/sfx.json");
        if (File.Exists(json))
            foreach (var s in JsonUtility.FromJson<SpecList>(File.ReadAllText(json)).events ?? new Spec[0]) specs[s.name] = s;

        int made = 0;
        foreach (string folder in AssetDatabase.GetSubFolders(SfxRoot))
        {
            string name = Path.GetFileName(folder);
            var clips = AssetDatabase.FindAssets("t:AudioClip", new[] { folder })
                .Select(g => AssetDatabase.GUIDToAssetPath(g)).Distinct().OrderBy(p => p)
                .Select(p => AssetDatabase.LoadAssetAtPath<AudioClip>(p)).Where(c => c).ToArray();
            if (clips.Length == 0) continue;
            string path = $"{EventsDir}/{name}.asset";
            var ev = AssetDatabase.LoadAssetAtPath<SoundEvent>(path);
            if (!ev) { ev = ScriptableObject.CreateInstance<SoundEvent>(); AssetDatabase.CreateAsset(ev, path); }
            ev.clips = clips;
            if (specs.TryGetValue(name, out var sp))
            {
                ev.volume = sp.vol; ev.pitch = new Vector2(sp.p0, sp.p1); ev.minInterval = sp.gap;
            }
            EditorUtility.SetDirty(ev);
            made++;
        }
        AssetDatabase.SaveAssets();
        Debug.Log($"Звуковых событий: {made} → {EventsDir}");
    }

    /// <summary>
    /// Всё сразу (вызывает GameSetup.BuildAll): события, музыка зон и пустые звуковые поля во всех префабах
    /// Assets/Prefabs и во всех сценах билда. Заполненные руками поля не трогает.
    /// </summary>
    [MenuItem("Tools/Корни/Звук/Подключить звук везде (события, префабы, сцены)")]
    public static int FillProject()
    {
        if (!AssetDatabase.IsValidFolder(SfxRoot)) { Debug.LogWarning($"Нет {SfxRoot}: запустите python3 Tools/gen_audio.py"); return 0; }
        BuildEvents();
        FillZoneStyles();
        int filled = 0;
        foreach (string path in AssetDatabase.FindAssets("t:Prefab", new[] { "Assets/Prefabs" }).Select(AssetDatabase.GUIDToAssetPath))
        {
            var root = PrefabUtility.LoadPrefabContents(path);
            int n = root.GetComponentsInChildren<MonoBehaviour>(true).Where(c => c).Sum(Fill);
            if (n > 0) PrefabUtility.SaveAsPrefabAsset(root, path);
            PrefabUtility.UnloadPrefabContents(root);
            filled += n;
        }
        foreach (var entry in EditorBuildSettings.scenes)
        {
            var scene = UnityEditor.SceneManagement.EditorSceneManager.OpenScene(entry.path, UnityEditor.SceneManagement.OpenSceneMode.Single);
            int n = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<MonoBehaviour>(true)).Where(c => c).Sum(Fill);
            if (n > 0) UnityEditor.SceneManagement.EditorSceneManager.SaveScene(scene);
            filled += n;
        }
        AssetDatabase.SaveAssets();
        Debug.Log($"Звук подключён: заполнено полей {filled}");
        return filled;
    }

    [MenuItem("Tools/Корни/Звук/Подставить звуки в выделенные объекты")]
    static void AssignToSelection()
    {
        int filled = 0;
        foreach (var go in Selection.gameObjects)
            foreach (var c in go.GetComponentsInChildren<MonoBehaviour>(true))
                if (c) filled += Fill(c);
        AssetDatabase.SaveAssets();
        Debug.Log($"Заполнено звуковых полей: {filled}");
    }

    [MenuItem("Tools/Корни/Звук/Подставить звуки в выделенные объекты", true)]
    static bool AssignValidate() => Selection.gameObjects.Length > 0;

    static int Fill(MonoBehaviour c)
    {
        var so = new SerializedObject(c);
        string type = c.GetType().Name;
        int n = 0;
        var it = so.GetIterator();
        while (it.NextVisible(true))
        {
            if (it.propertyType != SerializedPropertyType.ObjectReference || it.objectReferenceValue) continue;
            string field = it.name;
            if (it.type == "PPtr<$SoundEvent>")
            {
                string ev = EventFor.TryGetValue($"{type}.{field}", out var e) ? e : EventFor.TryGetValue(field, out e) ? e : null;
                var asset = ev == null ? null : AssetDatabase.LoadAssetAtPath<SoundEvent>($"{EventsDir}/{ev}.asset");
                if (asset) { it.objectReferenceValue = asset; n++; }
            }
            else if (it.type == "PPtr<$AudioClip>" && ClipFor.TryGetValue($"{type}.{field}", out var stem))
            {
                var clip = LoadClip(stem);
                if (clip) { it.objectReferenceValue = clip; n++; }
            }
        }
        if (n > 0) { so.ApplyModifiedProperties(); EditorUtility.SetDirty(c); }
        return n;
    }

    [MenuItem("Tools/Корни/Звук/Музыка и фон в ZoneStyle")]
    public static void FillZoneStyles()
    {
        int n = 0;
        foreach (string guid in AssetDatabase.FindAssets("t:ZoneStyle"))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            var style = AssetDatabase.LoadAssetAtPath<ZoneStyle>(path);
            string lower = Path.GetFileNameWithoutExtension(path).ToLowerInvariant();
            string zone = lower.Contains("ash") || lower.Contains("пепел") ? "ash" : lower.Contains("root") || lower.Contains("корн") ? "roots" : null;
            if (!style || zone == null) continue;
            if (!style.music && zone == "roots") style.music = LoadClip(MusicDir + "/roots");
            if (!style.ambience) style.ambience = LoadClip($"{AmbDir}/{zone}");
            EditorUtility.SetDirty(style);
            n++;
        }
        AssetDatabase.SaveAssets();
        Debug.Log($"ZoneStyle с музыкой: {n}");
    }

    static AudioClip LoadClip(string stem)
    {
        foreach (string ext in new[] { ".ogg", ".mp3", ".wav" })
        {
            var c = AssetDatabase.LoadAssetAtPath<AudioClip>(stem + ext);
            if (c) return c;
        }
        return null;
    }
}

/// <summary>Длинные дорожки (музыка, фон) — потоком, короткие эффекты — целиком в памяти.</summary>
public class AudioImportSettings : AssetPostprocessor
{
    void OnPreprocessAudio()
    {
        if (!assetPath.StartsWith("Assets/Audio/")) return;
        var imp = (AudioImporter)assetImporter;
        var s = imp.defaultSampleSettings;
        bool stream = assetPath.StartsWith("Assets/Audio/Music/") || assetPath.StartsWith("Assets/Audio/Ambience/");
        s.loadType = stream ? AudioClipLoadType.Streaming : AudioClipLoadType.DecompressOnLoad;
        s.compressionFormat = AudioCompressionFormat.Vorbis;
        s.quality = stream ? 0.6f : 0.8f;
        imp.defaultSampleSettings = s;
        imp.forceToMono = !stream;
    }
}
