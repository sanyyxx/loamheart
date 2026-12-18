using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Автопроверка игры без рук: Play в Room_Roots, кнопки «нажимаются» через GameInput.
///   Корни: бег, прыжок, рывок, скольжение по стене и прыжок от неё, удар по врагу, лечение, скамейка, пауза,
///          дверь (с закрытой стороны не ломается, с открытой — ломается), семя жизни, переход в Пепельные залы.
///   Арена: герой бьёт Хранителя, затем смерть героя → возрождение у скамейки.
/// Каждая проверка пишет строку «OK» или «FAIL» в Logs/smoke.txt; кадры камеры — Logs/smoke_*.png.
/// Сохранение игрока на время теста откладывается в сторону и потом возвращается.
///   Tools → Корни → Проверить игру (смоук-тест)
///   Unity -batchmode -projectPath . -executeMethod SmokeTest.Run -logFile smoke.log   (без -quit: тест сам закроет Unity)
/// </summary>
[InitializeOnLoad]
public static class SmokeTest
{
    const string Key = "Loamheart.Smoke";
    const string Report = "Logs/smoke.txt";
    static string SavePath => Path.Combine(Application.persistentDataPath, "save.json");
    static string SaveBackup => SavePath + ".smoke-backup";

    static SmokeTest()
    {
        if (SessionState.GetBool(Key, false)) Hook(); // продолжение после перезагрузки домена при входе в Play
    }

    static void Hook()
    {
        Application.logMessageReceived -= OnLog;
        Application.logMessageReceived += OnLog;
        EditorApplication.update -= Tick;
        EditorApplication.update += Tick;
    }

    [MenuItem("Tools/Корни/Проверить игру (смоук-тест)")]
    public static void Run()
    {
        Directory.CreateDirectory("Logs");
        File.WriteAllText(Report, "");
        if (File.Exists(SaveBackup)) File.Delete(SaveBackup);
        if (File.Exists(SavePath)) File.Move(SavePath, SaveBackup);
        SaveSystem.DeleteSave();
        GameInput.ResetSimulation();
        heard.Clear();
        ZoneAtmosphere.ResetZone();
        F("ztn", 0); F("ztmax", 0); F("ys", 0); F("hits", 0); F("tick", 0);
        SessionState.SetBool(Key, true);
        SessionState.SetInt(Key + ".step", 0);
        SessionState.SetInt(Key + ".errors", 0);
        SessionState.SetInt(Key + ".fails", 0);
        F("t0", -1);
        GameEvents.OnZoneEntered -= OnZone;
        GameEvents.OnZoneEntered += OnZone;
        Hook(); // если перезагрузка домена при Play выключена (Enter Play Mode Options), статический конструктор не повторится
        EditorSceneManager.OpenScene("Assets/Scenes/Room_Roots.unity");
        EditorApplication.EnterPlaymode();
    }

    // ------------------------------------------------------------------ журнал
    static void Note(string line)
    {
        File.AppendAllText(Report, line + "\n");
        Debug.Log("SMOKE: " + line);
    }

    static void Check(string what, bool ok, string details)
    {
        if (!ok) SessionState.SetInt(Key + ".fails", SessionState.GetInt(Key + ".fails", 0) + 1);
        Note($"{(ok ? "OK  " : "FAIL")} {what}: {details}");
    }

    static void OnLog(string condition, string stack, LogType type)
    {
        if (type != LogType.Error && type != LogType.Exception && type != LogType.Assert) return;
        if (condition.StartsWith("SMOKE")) return;
        if (stack.Contains("UnityEditor.Search")) return; // сбой индексатора поиска самого редактора, к игре не относится
        SessionState.SetInt(Key + ".errors", SessionState.GetInt(Key + ".errors", 0) + 1);
        File.AppendAllText(Report, $"[{type}] {condition}\n{stack}\n");
    }

    // ------------------------------------------------------------------ состояние между кадрами
    static float F(string k) => SessionState.GetFloat($"{Key}.{k}", 0);
    static void F(string k, float v) => SessionState.SetFloat($"{Key}.{k}", v);
    static bool B(string k) => SessionState.GetBool($"{Key}.{k}", false);
    static void B(string k, bool v) => SessionState.SetBool($"{Key}.{k}", v);

    static GameObject hero;
    static PlayerController pc;
    static PlayerHealth ph;
    static Rigidbody2D rb;

    static void Set(object target, string property, object value) =>
        target.GetType().GetProperty(property, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic).SetValue(target, value);

    static object Priv(object o, string field) =>
        o.GetType().GetField(field, BindingFlags.Instance | BindingFlags.NonPublic)?.GetValue(o);

    static int GroundMask => LayerMask.GetMask("Ground");

    static void Put(Vector2 pos, int face = 0)
    {
        pc.Teleport(pos);
        if (face != 0) pc.SetFacing(face);
    }

    static bool Free(Vector2 feet) => !Physics2D.OverlapBox(feet + Vector2.up * 0.54f, new Vector2(0.45f, 0.95f), 0, GroundMask); // внутренность тела героя, без кромки у стены

    static void Goto(int step) { SessionState.SetInt(Key + ".step", step); F("t0", Time.unscaledTime); }

    static void OnZone(string zone, string sub) => Note($"  событие «вход в зону»: {zone} ({sub}), t {Time.unscaledTime:F2}");

    /// <summary>Серия ударов с интервалом 0.45 с; true, когда все удары нанесены.</summary>
    static bool Strikes(float t, int count)
    {
        if (F("hits") < count && F("tick") <= t) { GameInput.Press(GameAction.Attack); F("hits", F("hits") + 1); F("tick", t + 0.45f); }
        else if (F("tick") - 0.3f <= t) GameInput.Release(GameAction.Attack);
        if (F("hits") < count || t < F("tick")) return false;
        GameInput.Release(GameAction.Attack);
        F("hits", 0); F("tick", 0);
        return true;
    }

    // ------------------------------------------------------------------ сценарий
    // имена клипов, которые AudioManager ставил в источники (в batchmode звук может быть выключен — проверяем, что игра его запускает)
    static readonly HashSet<string> heard = new();

    static bool Heard(string prefix) => heard.Any(n => n == prefix || n.StartsWith(prefix + "_0"));

    static string Missing(params string[] names) => string.Join(", ", names.Where(n => !Heard(n)));

    static void Tick()
    {
        if (!EditorApplication.isPlaying) return;
        var audio = Object.FindAnyObjectByType<AudioManager>(); // не Instance: тот создал бы менеджер сам
        if (audio)
            foreach (var src in audio.GetComponentsInChildren<AudioSource>())
                if (src.clip) heard.Add(src.clip.name);
        if (F("t0") < 0) F("t0", Time.unscaledTime);
        float t = Time.unscaledTime - F("t0"); // игровые часы: в batchmode update редактора зовётся чаще, чем идут кадры
        int step = SessionState.GetInt(Key + ".step", 0);
        var go = PersistentPlayer.Instance ? PersistentPlayer.Instance.gameObject : GameObject.FindWithTag("Player");
        if (go != hero)
        {
            hero = go;
            pc = go ? go.GetComponent<PlayerController>() : null;
            ph = go ? go.GetComponent<PlayerHealth>() : null;
            rb = go ? go.GetComponent<Rigidbody2D>() : null;
        }
        string scene = SceneManager.GetActiveScene().name;
        if (!hero) { if (t > 10) { Check("герой", false, $"не найден в {scene}"); Finish(); } return; }
        Vector2 pos = hero.transform.position;

        void Next() => Goto(step + 1);

        switch (step)
        {
            // ---------- бег
            case 0 when t > 4f:
                Note($"{scene}: герой {pos:F1}, врагов {Object.FindObjectsByType<EnemyBase>(FindObjectsInactive.Exclude).Length}");
                F("x0", pos.x); F("y0", pos.y); F("gt0", Time.time);
                GameInput.SimX = 1;
                Next(); break;
            case 0 when t > 0.5f && F("ztn") < 6 && t > F("ztn") * 0.6f + 0.5f:
            {
                var title = Object.FindAnyObjectByType<ZoneTitleUI>(FindObjectsInactive.Include);
                var cg = title ? title.GetComponent<CanvasGroup>() : null;
                if (cg && cg.alpha > F("ztmax")) F("ztmax", cg.alpha);
                if (F("ztn") == 3) Shot("1_roots", hud: true); // снимок заранее: он подвешивает кадр на ~0.3 с
                F("ztn", F("ztn") + 1);
                if (F("ztn") >= 6) Check("название зоны", F("ztmax") > 0.5f, $"наибольшая непрозрачность за 3.5 с: {F("ztmax"):F2}");
                break;
            }
            case 1 when t > 0.6f:
            {
                float speed = (pos.x - F("x0")) / Mathf.Max(0.01f, Time.time - F("gt0")); // по игровому времени: кадр-снимок не портит замер
                Check("бег", speed > 4f, $"скорость {speed:F2} юн./с (норма 5.2)");
                GameInput.SimX = 0;
                Next(); break;
            }

            // ---------- прыжок (полная высота — кнопка держится)
            case 2 when t > 0.4f:
                F("jy", pos.y); F("ymax", pos.y);
                GameInput.Press(GameAction.Jump);
                Next(); break;
            case 3:
                F("ymax", Mathf.Max(F("ymax"), pos.y));
                if (t > 0.45f) GameInput.Release(GameAction.Jump);
                if (t > 1.3f)
                {
                    Check("прыжок", F("ymax") - F("jy") > 1.6f, $"высота {F("ymax") - F("jy"):F2} юн. (норма ≈2.5)");
                    Next();
                }
                break;

            // ---------- рывок с места
            case 4 when t > 0.4f:
                pc.SetFacing(1);
                F("dx0", pos.x);
                GameInput.Press(GameAction.Dash);
                Next(); break;
            case 5:
                if (t > 0.05f) GameInput.Release(GameAction.Dash);
                if (t > 0.4f)
                {
                    Check("рывок", pos.x - F("dx0") > 1.6f, $"+{pos.x - F("dx0"):F2} юн. (норма ≈2.3)");
                    Next();
                }
                break;

            // ---------- стена: ближайшая слева от старта; герой висит у неё в воздухе и жмёт в неё
            case 6 when t > 0.3f:
            {
                bool placed = false;
                foreach (float up in new[] { 4f, 3.5f, 3f, 2.5f, 2f })
                {
                    float y = F("y0") + up;
                    var a = Physics2D.Raycast(new Vector2(F("x0"), y + 0.25f), Vector2.left, 30f, GroundMask);
                    var b = Physics2D.Raycast(new Vector2(F("x0"), y + 0.9f), Vector2.left, 30f, GroundMask);
                    if (!a.collider || !b.collider || a.distance < 0.5f) continue;
                    float wx = Mathf.Max(a.point.x, b.point.x);
                    if (Mathf.Abs(a.point.x - b.point.x) > 0.1f) continue; // ровная стена на всю высоту героя
                    var p = new Vector2(wx + 0.3f, y);
                    if (!Free(p)) continue;
                    Put(p, -1);
                    placed = true;
                    break;
                }
                if (!placed) { Check("стена", false, "не нашлось стены для проверки"); Goto(10); break; }
                GameInput.SimX = -1;
                B("slid", false); F("ys", 0);
                Next(); break;
            }
            case 7:
                if (pc.IsWallSliding) B("slid", true);
                if (t > 0.1f && F("ys") == 0) { F("ys", pos.y); F("gt0", Time.time); }
                if (t > 0.45f) // ещё на стене: ниже у старта уступ, на него герой встаёт через ~0.6 с
                {
                    float speed = (F("ys") - pos.y) / Mathf.Max(0.01f, Time.time - F("gt0"));
                    Check("скольжение по стене", B("slid") && speed > 1f,
                        $"скольжение {(B("slid") ? "есть" : "нет")}, скорость вниз {speed:F2} юн./с (норма ≈2.4; 0 — прилип)");
                    GameInput.SimX = 0;
                    GameInput.Press(GameAction.Jump);
                    Next();
                }
                break;
            case 8 when t > 0.06f:
                Check("прыжок от стены", rb.linearVelocity.x > 1f && rb.linearVelocity.y > 2f, $"скорость {rb.linearVelocity:F1} (норма: вправо и вверх)");
                GameInput.Release(GameAction.Jump);
                GameInput.SimX = 0;
                Next(); break;
            case 9 when t > 0.8f:
                Next(); break;

            // ---------- удар по врагу (ходок ставится перед героем)
            case 10:
            {
                Put(new Vector2(F("x0"), F("y0") + 0.05f), 1);
                var walker = Object.FindAnyObjectByType<WalkerEnemy>();
                if (!walker) { Check("удар", false, "нет ходока для проверки"); Goto(13); break; }
                walker.transform.position = new Vector3(F("x0") + 1.9f, F("y0") + 0.05f, 0);
                walker.GetComponent<Rigidbody2D>().position = walker.transform.position;
                F("ehp", walker.Health); F("en", ph.Energy);
                GameInput.Press(GameAction.Attack); // сразу, пока ходок не дошёл до героя
                Next(); break;
            }
            case 11:
                Next(); break;
            case 12 when t > 0.3f:
            {
                GameInput.Release(GameAction.Attack);
                var walker = Object.FindAnyObjectByType<WalkerEnemy>();
                Check("удар", walker && walker.Health < F("ehp"), $"здоровье ходока {F("ehp")} → {(walker ? walker.Health : -1)}, энергия героя {F("en")} → {ph.Energy}");
                if (walker) walker.gameObject.SetActive(false); // не мешает следующим проверкам
                string miss = Missing("roots", "step", "jump", "dash", "swing", "hit", "enemy_hurt");
                Check("звук в Тихих Корнях", miss == "", miss == "" ? $"музыка и фон зоны, шаги, прыжок, рывок, взмах, попадание ({heard.Count} клипов)" : $"не звучали: {miss}");
                Next(); break;
            }

            // ---------- лечение
            case 13 when t > 1.2f:
                Put(new Vector2(F("x0"), F("y0") + 0.05f));
                Set(ph, "Health", ph.MaxHealth - 1);
                Set(ph, "Energy", ph.MaxEnergy);
                F("hp", ph.Health);
                GameInput.Press(GameAction.Heal);
                Next(); break;
            case 14 when t > 2.2f:
                GameInput.Release(GameAction.Heal);
                Check("лечение", ph.Health > F("hp"), $"здоровье {F("hp")} → {ph.Health}, энергия {ph.MaxEnergy} → {ph.Energy}");
                Next(); break;

            // ---------- скамейка
            case 15 when t > 0.2f:
            {
                var bench = Object.FindAnyObjectByType<Bench>();
                if (!bench) { Check("скамейка", false, "нет скамейки"); Goto(18); break; }
                Put((Vector2)bench.transform.position + Vector2.up * 0.05f);
                Set(ph, "Health", 1);
                GameEvents.HealthChanged(ph.Health, ph.MaxHealth); // HUD: сердца гаснут
                Next(); break;
            }
            case 16 when t > 0.7f:
                Shot("4_hud", hud: true);
                GameInput.Press(GameAction.Interact);
                Next(); break;
            case 17 when t > 0.5f:
                GameInput.Release(GameAction.Interact);
                Check("скамейка", ph.Health == ph.MaxHealth && SaveSystem.Data.hasBench, $"здоровье {ph.Health}/{ph.MaxHealth}, сохранение у скамейки: {SaveSystem.Data.hasBench}");
                Next(); break;

            // ---------- пауза
            case 18 when t > 0.2f:
                GameInput.Press(GameAction.Pause);
                Next(); break;
            case 19 when t > 0.3f:
                GameInput.Release(GameAction.Pause);
                B("paused", PauseMenu.IsPaused && Time.timeScale == 0);
                Next(); break;
            case 20 when t > 0.2f:
                GameInput.Press(GameAction.Pause);
                Next(); break;
            case 21 when t > 0.3f:
                GameInput.Release(GameAction.Pause);
                Check("пауза", B("paused") && !PauseMenu.IsPaused && Time.timeScale > 0, $"открылась: {B("paused")}, закрылась: {!PauseMenu.IsPaused}");
                Next(); break;

            // ---------- корневая дверь: с закрытой стороны не ломается, с открытой — за 3 удара
            case 22 when t > 0.2f:
            {
                var door = FindDoor();
                if (!door) { Check("дверь", false, "нет двери"); Goto(25); break; }
                F("dx", door.transform.position.x);
                F("dy", door.transform.position.y);
                F("hits", 0); F("tick", 0);
                Put(new Vector2(F("dx") - 1.0f, F("dy") + 0.05f), 1); // слева — закрытая сторона
                Next(); break;
            }
            case 23 when t > 0.3f:
                if (!Strikes(t, 3)) break;
                var closed = FindDoor();
                B("blocked", closed && closed.GetComponent<Collider2D>().enabled);
                Put(new Vector2(F("dx") + 1.0f, F("dy") + 0.05f), -1); // справа — открытая сторона
                Next(); break;
            case 24 when t > 0.3f:
                if (!Strikes(t, 3)) break;
                var door2 = FindDoor(true);
                bool opened = door2 && !door2.GetComponent<Collider2D>().enabled;
                Check("дверь", B("blocked") && opened, $"слева не ломается: {B("blocked")}, справа сломана за 3 удара: {opened}");
                Next(); break;

            // ---------- семя жизни
            case 25 when t > 0.6f:
            {
                var seed = Object.FindAnyObjectByType<LifeSeed>();
                if (!seed) { Check("семя жизни", false, "нет семени"); Goto(27); break; }
                F("max", ph.MaxHealth);
                Put(seed.transform.position);
                Next(); break;
            }
            case 26 when t > 0.6f:
                Check("семя жизни", ph.MaxHealth > F("max"), $"макс. здоровье {F("max")} → {ph.MaxHealth}");
                Next(); break;

            // ---------- переход в Пепельные залы
            case 27 when t > 0.3f:
            {
                var exit = Object.FindAnyObjectByType<RoomTransition>();
                if (exit) Put(exit.transform.position);
                Next(); break;
            }
            case 28 when scene == "Room_Ash" && t > 2.5f:
            {
                Shot("2_ash");
                Check("переход между комнатами", true, $"{scene}, герой {pos:F1}");
                var arena = Object.FindAnyObjectByType<BossArena>();
                if (arena) Put(arena.transform.position + Vector3.down * 1.5f);
                Next(); break;
            }
            case 28 when t > 12f:
                Check("переход между комнатами", false, $"сцена так и осталась {scene}");
                Finish(); break;

            // ---------- Хранитель: просыпается и получает удары
            case 29 when t > 2f:
            {
                var boss = Object.FindAnyObjectByType<BossEnemy>();
                F("bhp", boss ? boss.Health : -1);
                F("hits", 0); F("tick", 0);
                Next(); break;
            }
            case 30:
            {
                var boss = Object.FindAnyObjectByType<BossEnemy>();
                if (boss && F("tick") <= t)
                {
                    float side = Mathf.Sign(pos.x - boss.transform.position.x);
                    if (side == 0) side = -1;
                    Put(new Vector2(boss.transform.position.x + side * 2.3f, boss.transform.position.y + 0.05f), (int)-side);
                    ph.RestoreFull(); // проверяем удары, а не выживание
                }
                bool done = Strikes(t, 8);
                if (!done) break;
                Shot("3_boss", hud: true);
                Check("бой с Хранителем", boss && boss.Health < F("bhp"), $"здоровье Хранителя {F("bhp")} → {(boss ? boss.Health : -1)} после 8 ударов");
                string bmiss = Missing("boss", "ash", "roar", "boss_hurt", "gate");
                Check("звук боя", bmiss == "", bmiss == "" ? "музыка босса, фон зоны, рёв, удары по Хранителю, ворота арены" : $"не звучали: {bmiss}");
                Next(); break;
            }

            // ---------- смерть → возрождение у скамейки
            case 31 when t > 0.5f:
                if (!ph.IsDead) ph.TakeDamage(99, Vector2.right); // повторять, пока не кончатся кадры неуязвимости
                if (ph.IsDead || t > 4f) Next();
                break;
            case 32 when t > 6f:
                Check("смерть и возрождение", scene == "Room_Roots" && !ph.IsDead && ph.Health == ph.MaxHealth,
                    $"сцена {scene}, герой {pos:F1}, здоровье {ph.Health}/{ph.MaxHealth}");
                string dmiss = Missing("hurt", "death", "heal", "bench", "seed", "door_hit", "door_break", "blocked", "ui_ok");
                Check("звук мира", dmiss == "", dmiss == "" ? "урон, гибель, лечение, скамейка, семя, дверь, пауза" : $"не звучали: {dmiss}");
                Finish(); break;
        }
    }

    static BreakableWall FindDoor(bool includeInactive = false)
    {
        foreach (var w in Object.FindObjectsByType<BreakableWall>(includeInactive ? FindObjectsInactive.Include : FindObjectsInactive.Exclude))
            if (!w.name.StartsWith("Seal")) return w;
        return null;
    }

    /// <summary>Кадр основной камеры в Logs/smoke_*.png. hud: на время снимка экранные холсты переводятся
    /// в режим Screen Space - Camera, чтобы интерфейс попал в кадр вместе с миром.</summary>
    static void Shot(string name, bool hud = false)
    {
        var cam = Camera.main;
        if (!cam) return;
        var rt = RenderTexture.GetTemporary(1600, 900, 24);
        var old = cam.targetTexture;
        cam.targetTexture = rt;
        var switched = new List<Canvas>();
        if (hud)
        {
            foreach (var c in Object.FindObjectsByType<Canvas>(FindObjectsInactive.Exclude))
                if (c.isRootCanvas && c.renderMode == RenderMode.ScreenSpaceOverlay)
                {
                    c.renderMode = RenderMode.ScreenSpaceCamera;
                    c.worldCamera = cam;
                    c.planeDistance = cam.nearClipPlane + 0.5f;
                    switched.Add(c);
                }
            Canvas.ForceUpdateCanvases();
        }
        cam.Render();
        cam.targetTexture = old;
        foreach (var c in switched) { c.renderMode = RenderMode.ScreenSpaceOverlay; c.worldCamera = null; }
        var prev = RenderTexture.active;
        RenderTexture.active = rt;
        var tex = new Texture2D(1600, 900, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, 1600, 900), 0, 0);
        tex.Apply();
        RenderTexture.active = prev;
        RenderTexture.ReleaseTemporary(rt);
        File.WriteAllBytes($"Logs/smoke_{name}.png", tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
    }

    static void Finish()
    {
        int errors = SessionState.GetInt(Key + ".errors", 0), fails = SessionState.GetInt(Key + ".fails", 0);
        Note($"ИТОГ: проверок не прошло {fails}, ошибок и исключений {errors}");
        SessionState.SetBool(Key, false);
        EditorApplication.update -= Tick;
        Application.logMessageReceived -= OnLog;
        GameInput.ResetSimulation();
        EditorApplication.ExitPlaymode();

        // убрать сохранение теста и вернуть настоящее сохранение игрока
        SaveSystem.DeleteSave();
        if (File.Exists(SaveBackup)) File.Move(SaveBackup, SavePath);
        typeof(SaveSystem).GetField("data", BindingFlags.Static | BindingFlags.NonPublic)?.SetValue(null, null);
        if (Application.isBatchMode) EditorApplication.delayCall += () => EditorApplication.Exit(errors + fails == 0 ? 0 : 1);
    }
}
