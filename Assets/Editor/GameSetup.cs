using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

/// <summary>
/// Вся игра одной командой: слои, клипы, данные врагов, префабы (герой, враги, Хранитель, снаряды, скамейка),
/// сцены MainMenu / Room_Roots / Room_Ash с камерой, светом, HUD, переходами и ареной, список сцен в билде.
///   Tools → Корни → Собрать игру целиком
///   Tools → Корни → Собрать игру и билд для macOS  (Builds/Loamheart.app)
/// Из терминала:
///   Unity -batchmode -quit -projectPath . -executeMethod GameSetup.BuildMac
/// Сцены и префабы пересоздаются заново — правки руками в них перезапишутся.
/// </summary>
public static class GameSetup
{
    const string PrefabDir = "Assets/Prefabs";
    const string DataDir = "Assets/Data";
    const string SceneDir = "Assets/Scenes";
    const string SpritesDir = "Assets/Art/Sprites";
    const string ClipsDir = "Assets/Art/Anim/Clips";
    public const string MenuScene = "MainMenu";
    const string BossId = "root_warden";
    const float Ppu = 100f; // пиксели уровня на юнит (level.json)

    static string Room(string zone) => zone == "ash" ? "Room_Ash" : "Room_Roots";
    static string ScenePath(string name) => $"{SceneDir}/{name}.unity";

    static int ground, player, enemy;

    class Prefabs { public GameObject hero, walker, flyer, shooter, boss, bench; public ZoneStyle roots, ash; }

    // ------------------------------------------------------------------ точки входа
    [MenuItem("Tools/Корни/Собрать игру целиком")]
    public static void BuildAll()
    {
        if (!EnsureTmpResources()) return;
        EnsureFolders();
        EnsureLayers();
        EnsureGraphics();
        ArtImport.ReapplyTextureSettings();
        ArtImport.BuildClips();
        Call(typeof(UIBuilder), "BuildHud");
        var pf = MakePrefabs();
        MakeMenuScene();
        MakeRoom("roots", pf);
        MakeRoom("ash", pf);
        EditorBuildSettings.scenes = new[] { MenuScene, Room("roots"), Room("ash") }
            .Select(n => new EditorBuildSettingsScene(ScenePath(n), true)).ToArray();
        AssetDatabase.SaveAssets();
        AudioImport.FillProject(); // звуки из Assets/Audio (их готовит python3 Tools/gen_audio.py) — во все префабы и сцены
        EditorSceneManager.OpenScene(ScenePath(MenuScene));
        Debug.Log("Loamheart: игра собрана — сцены в Assets/Scenes, префабы в Assets/Prefabs. Запуск: откройте MainMenu и Play.");
    }

    [MenuItem("Tools/Корни/Собрать игру и билд для macOS")]
    public static void BuildMac()
    {
        BuildAll();
        PlayerSettings.productName = "Loamheart";
        PlayerSettings.SetApplicationIdentifier(UnityEditor.Build.NamedBuildTarget.Standalone, "com.igra.loamheart");
        string output = Path.GetFullPath(Path.Combine(Application.dataPath, "../Builds/Loamheart.app"));
        var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
        {
            scenes = EditorBuildSettings.scenes.Select(s => s.path).ToArray(),
            locationPathName = output,
            target = BuildTarget.StandaloneOSX,
            options = BuildOptions.CompressWithLz4HC, // данные билда сжаты: прозрачные поля картинок почти ничего не весят
        });
        Debug.Log($"Билд: {report.summary.result}, {report.summary.totalSize / (1024 * 1024)} МБ, ошибок {report.summary.totalErrors} → {output}");
        if (Application.isBatchMode && report.summary.result != UnityEditor.Build.Reporting.BuildResult.Succeeded) EditorApplication.Exit(1);
    }

    // ------------------------------------------------------------------ проект
    static void EnsureFolders()
    {
        foreach (var dir in new[] { PrefabDir, DataDir, SceneDir })
            if (!AssetDatabase.IsValidFolder(dir)) AssetDatabase.CreateFolder("Assets", Path.GetFileName(dir));
    }

    /// <summary>Шрифты и настройки TextMeshPro (TMP Essential Resources): без них надписи интерфейса не создаются.</summary>
    static bool EnsureTmpResources()
    {
        if (File.Exists("Assets/TextMesh Pro/Resources/TMP Settings.asset")) return true;
        string pkg = Directory.GetFiles("Library/PackageCache", "TMP Essential Resources.unitypackage", SearchOption.AllDirectories).FirstOrDefault();
        if (pkg == null) { Debug.LogError("Не найден TMP Essential Resources: Window → TextMeshPro → Import TMP Essential Resources"); return false; }
        AssetDatabase.ImportPackage(pkg, false);
        AssetDatabase.Refresh();
        if (File.Exists("Assets/TextMesh Pro/Resources/TMP Settings.asset")) return true;
        Debug.LogWarning("TMP Essential Resources импортируются — запустите сборку ещё раз, когда импорт закончится.");
        return false;
    }

    /// <summary>
    /// Рисунок готовился в браузере, а он смешивает полупрозрачность в гамма-пространстве. В Linear мягкие свечения
    /// превращаются в плоские диски, а тени и штриховка бледнеют — поэтому проект в Gamma, как превью.
    /// </summary>
    static void EnsureGraphics()
    {
        if (PlayerSettings.colorSpace != ColorSpace.Gamma) PlayerSettings.colorSpace = ColorSpace.Gamma;
        PlayerSettings.macRetinaSupport = true;
    }

    /// <summary>Виньетка по краям кадра — как в превью (затемнение к краям, центр чистый).</summary>
    static VolumeProfile PostFx()
    {
        string path = $"{DataDir}/PostFX.asset";
        var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);
        if (!profile) { profile = ScriptableObject.CreateInstance<VolumeProfile>(); AssetDatabase.CreateAsset(profile, path); }
        if (!profile.TryGet(out Vignette v))
        {
            v = profile.Add<Vignette>(true);
            v.name = "Vignette";
            AssetDatabase.AddObjectToAsset(v, profile);
        }
        v.color.Override(Color.black);
        v.center.Override(new Vector2(0.5f, 0.5f));
        v.intensity.Override(0.42f);
        v.smoothness.Override(0.5f);
        v.rounded.Override(false);
        EditorUtility.SetDirty(v);
        EditorUtility.SetDirty(profile);
        return profile;
    }

    /// <summary>Без трения герой не «прилипает» к стене, когда жмёшь в неё в прыжке, а скользит вниз.</summary>
    static PhysicsMaterial2D NoFriction()
    {
        string path = $"{DataDir}/NoFriction.physicsMaterial2D";
        var m = AssetDatabase.LoadAssetAtPath<PhysicsMaterial2D>(path);
        if (!m) { m = new PhysicsMaterial2D("NoFriction"); AssetDatabase.CreateAsset(m, path); }
        m.friction = 0f;
        m.bounciness = 0f;
        EditorUtility.SetDirty(m);
        return m;
    }

    static void EnsureLayers()
    {
        var tm = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset")[0]);
        var layers = tm.FindProperty("layers");
        int Ensure(string name, int preferred)
        {
            for (int i = 0; i < layers.arraySize; i++)
                if (layers.GetArrayElementAtIndex(i).stringValue == name) return i;
            int slot = string.IsNullOrEmpty(layers.GetArrayElementAtIndex(preferred).stringValue) ? preferred : -1;
            for (int i = 8; slot < 0 && i < layers.arraySize; i++)
                if (string.IsNullOrEmpty(layers.GetArrayElementAtIndex(i).stringValue)) slot = i;
            layers.GetArrayElementAtIndex(slot).stringValue = name;
            return slot;
        }
        ground = Ensure("Ground", 6);
        player = Ensure("Player", 7);
        enemy = Ensure("Enemy", 8);
        tm.ApplyModifiedPropertiesWithoutUndo();
        AssetDatabase.SaveAssets();
    }

    static object Call(System.Type type, string method, params object[] args) =>
        type.GetMethod(method, BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public).Invoke(null, args);

    static void CallOn(Object target, string method) =>
        target.GetType().GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public)?.Invoke(target, null);

    static void Set(Object target, params (string field, object value)[] values)
    {
        var so = new SerializedObject(target);
        foreach (var (field, value) in values)
        {
            var p = so.FindProperty(field);
            if (p == null) { Debug.LogWarning($"{target.GetType().Name}: нет поля {field}"); continue; }
            switch (value)
            {
                case Object o: p.objectReferenceValue = o; break;
                case null: p.objectReferenceValue = null; break;
                case int i when p.propertyType == SerializedPropertyType.LayerMask: p.intValue = i; break;
                case int i when p.propertyType == SerializedPropertyType.Enum: p.enumValueIndex = i; break;
                case int i: p.intValue = i; break;
                case float f: p.floatValue = f; break;
                case bool b: p.boolValue = b; break;
                case string s: p.stringValue = s; break;
                case Vector2 v: p.vector2Value = v; break;
                case Color c: p.colorValue = c; break;
            }
        }
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    static T Asset<T>(string path) where T : ScriptableObject
    {
        var a = AssetDatabase.LoadAssetAtPath<T>(path);
        if (!a) { a = ScriptableObject.CreateInstance<T>(); AssetDatabase.CreateAsset(a, path); }
        return a;
    }

    static SpriteClip Clip(string name) => AssetDatabase.LoadAssetAtPath<SpriteClip>($"{ClipsDir}/{name}.asset");
    static Sprite Sprite(string name) => AssetDatabase.LoadAssetAtPath<Sprite>($"{SpritesDir}/{name}.png");

    static GameObject Save(GameObject go, string name)
    {
        var prefab = PrefabUtility.SaveAsPrefabAsset(go, $"{PrefabDir}/{name}.prefab");
        Object.DestroyImmediate(go);
        return prefab;
    }

    // ------------------------------------------------------------------ данные
    static EnemyData Data(string name, int hp, float patrol, float chase, float detect, float lose, float knockback = 6f)
    {
        var d = Asset<EnemyData>($"{DataDir}/{name}.asset");
        d.maxHealth = hp; d.patrolSpeed = patrol; d.chaseSpeed = chase; d.detectRange = detect; d.loseRange = lose;
        d.knockbackForce = knockback; d.contactDamage = 1;
        EditorUtility.SetDirty(d);
        return d;
    }

    static ZoneStyle Zone(string zone, string title, string subtitle, Color bg, Color light, Color dust, float rate)
    {
        var z = Asset<ZoneStyle>($"{DataDir}/Zone_{zone}.asset");
        z.zoneName = title; z.subtitle = subtitle; z.background = bg;
        z.ambientLight = light; z.ambientIntensity = 1f; // рисунок уже освещён — свет не должен его гасить
        z.dustColor = dust; z.dustRate = rate;
        EditorUtility.SetDirty(z);
        return z;
    }

    // ------------------------------------------------------------------ префабы
    static GameObject Visual(GameObject root, string idleClip, int order)
    {
        var v = new GameObject("Visual");
        v.transform.SetParent(root.transform, false);
        var sr = v.AddComponent<SpriteRenderer>();
        sr.sortingOrder = order;
        var clip = Clip(idleClip);
        if (clip && clip.frames is { Length: > 0 }) sr.sprite = clip.frames[0];
        var sa = v.AddComponent<SpriteAnimator>();
        Set(sa, ("startClip", clip));
        return v;
    }

    static GameObject Child(GameObject parent, string name, Vector2 pos)
    {
        var c = new GameObject(name);
        c.transform.SetParent(parent.transform, false);
        c.transform.localPosition = pos;
        return c;
    }

    static Projectile Shot(string name, string sprite, float speed, bool destructible, float width)
    {
        var go = new GameObject(name) { layer = enemy };
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = Sprite(sprite); sr.sortingOrder = 20;
        if (sr.sprite) go.transform.localScale = Vector3.one * (width / sr.sprite.bounds.size.x);
        var rb = go.AddComponent<Rigidbody2D>();
        rb.gravityScale = 0; rb.interpolation = RigidbodyInterpolation2D.Interpolate;
        if (name == "Shockwave") go.AddComponent<BoxCollider2D>().isTrigger = true;
        else go.AddComponent<CircleCollider2D>().isTrigger = true;
        var p = go.AddComponent<Projectile>();
        Set(p, ("speed", speed), ("destructible", destructible), ("groundLayer", 1 << ground));
        return Save(go, name).GetComponent<Projectile>();
    }

    static GameObject EnemyPrefab<T>(string name, EnemyData data, string idle, Vector2 size, Vector2 offset, bool circle = false)
        where T : EnemyBase
    {
        var go = new GameObject(name) { layer = enemy };
        var v = Visual(go, idle, 8);
        var rb = go.AddComponent<Rigidbody2D>();
        rb.freezeRotation = true; rb.gravityScale = 3; rb.interpolation = RigidbodyInterpolation2D.Interpolate;
        if (circle) { var cc = go.AddComponent<CircleCollider2D>(); cc.radius = size.x / 2; cc.offset = offset; }
        else { var bc = go.AddComponent<BoxCollider2D>(); bc.size = size; bc.offset = offset; }
        var e = go.AddComponent<T>();
        Set(e, ("data", data), ("sprite", v.GetComponent<SpriteRenderer>()), ("groundLayer", 1 << ground));
        var ea = go.AddComponent<EnemyAnimator>();
        Set(ea, ("anim", v.GetComponent<SpriteAnimator>()));
        CallOn(ea, "ApplyPreset");
        return go;
    }

    static Prefabs MakePrefabs()
    {
        var pf = new Prefabs();
        var walkerData = Data("Walker", 3, 1.6f, 3.6f, 5f, 8f);
        var flyerData = Data("Flyer", 2, 2f, 4.5f, 6f, 10f);
        var shooterData = Data("Shooter", 3, 0f, 0f, 9f, 12f);
        var bossData = Data("Boss", 30, 0f, 0f, 30f, 60f, 0f);
        pf.roots = Zone("roots", "Тихие Корни", "Первая зона", new Color(0.03f, 0.07f, 0.08f), Color.white,
                        new Color(0.21f, 0.94f, 1f, 0.5f), 10f);
        pf.ash = Zone("ash", "Пепельные залы", "Логово Хранителя", new Color(0.09f, 0.035f, 0.025f), new Color(1f, 0.96f, 0.92f),
                      new Color(1f, 0.43f, 0.18f, 0.6f), 16f);

        var projectile = Shot("Projectile", "projectile", 8f, true, 0.5f);
        var shockwave = Shot("Shockwave", "shockwave", 10f, false, 1.2f);
        var debris = Shot("Debris", "debris", 9f, true, 0.6f);

        // герой: размеры как в превью (56×104 px уровня), опорная точка у ног
        var hero = new GameObject("Player") { tag = "Player", layer = player };
        var hv = Visual(hero, "idle", 10);
        var rb = hero.AddComponent<Rigidbody2D>();
        rb.gravityScale = 4; rb.freezeRotation = true; rb.interpolation = RigidbodyInterpolation2D.Interpolate;
        rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
        var cap = hero.AddComponent<CapsuleCollider2D>();
        cap.size = new Vector2(0.56f, 1.04f); cap.offset = new Vector2(0, 0.52f);
        rb.sharedMaterial = NoFriction();
        cap.sharedMaterial = rb.sharedMaterial;
        var gc = Child(hero, "GroundCheck", new Vector2(0, 0.02f));
        hero.AddComponent<PersistentPlayer>();
        var pc = hero.AddComponent<PlayerController>();
        Set(pc, ("groundCheck", gc.transform), ("groundLayer", 1 << ground));
        var ab = hero.AddComponent<PlayerAbilities>();
        var abSo = new SerializedObject(ab);
        var list = abSo.FindProperty("startAbilities");
        list.arraySize = 2;
        list.GetArrayElementAtIndex(0).enumValueIndex = (int)Ability.Dash;
        list.GetArrayElementAtIndex(1).enumValueIndex = (int)Ability.DoubleJump;
        abSo.ApplyModifiedPropertiesWithoutUndo();
        var combat = hero.AddComponent<PlayerCombat>();
        Set(combat, ("hittableLayers", (1 << enemy) | (1 << ground))); // ground — корневые двери
        var health = hero.AddComponent<PlayerHealth>();
        Set(health, ("sprite", hv.GetComponent<SpriteRenderer>()));
        var ha = hero.AddComponent<HeroAnimator>();
        Set(ha, ("anim", hv.GetComponent<SpriteAnimator>()));
        CallOn(ha, "AssignClips");
        pf.hero = Save(hero, "Player");

        var walker = EnemyPrefab<WalkerEnemy>("Walker", walkerData, "walker_idle", new Vector2(1.5f, 1.1f), new Vector2(0.05f, 0.55f));
        Set(walker.GetComponent<WalkerEnemy>(), ("edgeCheck", Child(walker, "EdgeCheck", new Vector2(0.85f, -0.1f)).transform));
        pf.walker = Save(walker, "Walker");

        var flyer = EnemyPrefab<FlyerEnemy>("Flyer", flyerData, "flyer_idle", new Vector2(0.95f, 0.95f), new Vector2(0, 0.05f), circle: true);
        pf.flyer = Save(flyer, "Flyer");

        var shooter = EnemyPrefab<ShooterEnemy>("Shooter", shooterData, "shooter_idle", new Vector2(1.0f, 1.35f), new Vector2(0, 0.67f));
        Set(shooter.GetComponent<ShooterEnemy>(), ("projectilePrefab", projectile),
            ("firePoint", Child(shooter, "FirePoint", new Vector2(0.45f, 1.0f)).transform));
        pf.shooter = Save(shooter, "Shooter");

        var boss = EnemyPrefab<BossEnemy>("Boss", bossData, "boss_idle", new Vector2(3.0f, 3.7f), new Vector2(0, 1.85f));
        var brb = boss.GetComponent<Rigidbody2D>(); brb.mass = 50; brb.gravityScale = 3;
        Set(boss.GetComponent<BossEnemy>(), ("bossId", BossId), ("shockwavePrefab", shockwave), ("projectilePrefab", projectile),
            ("debrisPrefab", debris), ("firePoint", Child(boss, "FirePoint", new Vector2(0.7f, 3.0f)).transform));
        pf.boss = Save(boss, "Boss");

        var bench = new GameObject("Bench");
        var bsr = bench.AddComponent<SpriteRenderer>(); bsr.sprite = Sprite("bench"); bsr.sortingOrder = 4;
        var btr = bench.AddComponent<BoxCollider2D>(); btr.isTrigger = true; btr.size = new Vector2(2.4f, 1.6f); btr.offset = new Vector2(0, 0.8f);
        bench.AddComponent<Bench>();
        pf.bench = Save(bench, "Bench");

        AssetDatabase.SaveAssets();
        return pf;
    }

    // ------------------------------------------------------------------ сцены
    static Camera MakeCamera(Color bg, bool follow)
    {
        var go = new GameObject("Main Camera") { tag = "MainCamera" };
        go.transform.position = new Vector3(0, 0, -10);
        var cam = go.AddComponent<Camera>();
        cam.orthographic = true; cam.orthographicSize = 4.5f;
        cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = bg;
        if (!go.TryGetComponent(out UniversalAdditionalCameraData data)) data = go.AddComponent<UniversalAdditionalCameraData>();
        data.renderPostProcessing = follow; // виньетка в комнатах
        go.AddComponent<AudioListener>();
        if (follow) { go.AddComponent<CameraFollow>(); go.AddComponent<AmbientDust>(); }
        return cam;
    }

    static void MakeLight()
    {
        var go = new GameObject("Global Light 2D");
        var light = go.AddComponent<Light2D>();
        var so = new SerializedObject(light);
        var type = so.FindProperty("m_LightType");
        var intensity = so.FindProperty("m_Intensity");
        if (type != null) type.intValue = (int)Light2D.LightType.Global; else Debug.LogWarning("Light2D: нет m_LightType");
        if (intensity != null) intensity.floatValue = 1f;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    static void MakeMenuScene()
    {
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        MakeCamera(new Color(0.01f, 0.03f, 0.05f), false);
        MakeLight();
        Call(typeof(UIBuilder), "BuildMainMenu");
        foreach (var m in Object.FindObjectsByType<MainMenu>(FindObjectsInactive.Include)) Set(m, ("firstScene", Room("roots")));
        EditorSceneManager.SaveScene(scene, ScenePath(MenuScene));
    }

    static Vector3 P(float x, float y) => new(x / Ppu, -y / Ppu, 0);

    static GameObject Place(GameObject prefab, Vector3 pos, Transform parent = null)
    {
        var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        go.transform.position = pos;
        if (parent) go.transform.SetParent(parent, true);
        return go;
    }

    static void MakeRoom(string zone, Prefabs pf)
    {
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        // NewScene выгружает из памяти ассеты, на которые не ссылается сцена: ссылка из pf «умирает»,
        // и в поле записался бы null (так пропадали название зоны, свет и пыль). Берём стиль заново с диска.
        var style = AssetDatabase.LoadAssetAtPath<ZoneStyle>($"{DataDir}/Zone_{zone}.asset");
        var cam = MakeCamera(style.background, true);
        MakeLight();

        Call(typeof(ArtImport), "BuildLevel", zone);
        var level = GameObject.Find($"Level_{zone}");
        var spawns = level.transform.Find("Spawns");
        var actors = new GameObject("Actors").transform;
        GameObject hero = null, boss = null;
        string other = zone == "ash" ? "roots" : "ash";

        foreach (var mark in spawns.Cast<Transform>().ToList())
        {
            string n = mark.name;
            Vector3 at = mark.position;
            if (n == "Player Start") hero = Place(pf.hero, at);
            else if (n.StartsWith("walker")) Place(pf.walker, at + Vector3.up * 0.02f, actors);
            else if (n.StartsWith("flyer")) Place(pf.flyer, at + Vector3.up * 0.6f, actors);
            else if (n.StartsWith("shooter")) Place(pf.shooter, at + Vector3.up * 0.02f, actors);
            else if (n.StartsWith("boss")) boss = Place(pf.boss, at, actors);
            else if (n == "bench") Place(pf.bench, at, actors);
            else if (n.StartsWith("exit"))
            {
                // выход: триггер у края, вход — на 2 юнита внутрь комнаты
                bool rightEdge = at.x > 10f;
                var exit = new GameObject($"Exit → {Room(other)}");
                exit.transform.SetParent(actors, false);
                exit.transform.position = at + Vector3.up * 1.5f;
                var tr = exit.AddComponent<BoxCollider2D>(); tr.isTrigger = true; tr.size = new Vector2(0.8f, 3f);
                Set(exit.AddComponent<RoomTransition>(), ("targetScene", Room(other)), ("targetEntrance", $"from_{zone}"));
                var entrance = new GameObject($"Entrance from_{other}");
                entrance.transform.SetParent(actors, false);
                entrance.transform.position = at + new Vector3(rightEdge ? -2.2f : 2.2f, 0.05f, 0);
                Set(entrance.AddComponent<RoomEntrance>(), ("id", $"from_{other}"),
                    ("direction", (int)(rightEdge ? EnterDirection.WalkLeft : EnterDirection.WalkRight)));
            }
        }

        if (hero) cam.transform.position = new Vector3(hero.transform.position.x, hero.transform.position.y + 1.5f, -10);
        if (boss)
        {
            var arena = Object.FindFirstObjectByType<BossArena>();
            if (arena) Set(arena, ("boss", boss.GetComponent<BossEnemy>()));
            foreach (var w in Object.FindObjectsByType<BreakableWall>(FindObjectsInactive.Include))
                if (w.name.StartsWith("Seal")) Set(w, ("bossId", BossId));
        }

        var fx = new GameObject("Post FX").AddComponent<Volume>();
        fx.isGlobal = true;
        fx.sharedProfile = PostFx();

        var atmosphere = new GameObject("Zone Atmosphere");
        Set(atmosphere.AddComponent<ZoneAtmosphere>(), ("style", style));

        var hud = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/UI/HUD.prefab");
        if (hud) PrefabUtility.InstantiatePrefab(hud);
        else Debug.LogWarning("Нет HUD.prefab — сначала Tools → Корни → Интерфейс → HUD и пауза");

        EditorSceneManager.SaveScene(scene, ScenePath(Room(zone)));
    }
}
