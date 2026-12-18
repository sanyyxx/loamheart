using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Переходы между комнатами (сценами) и возрождение игрока.
/// Создаётся автоматически при запуске игры — в сцену класть не обязательно.
/// </summary>
public class GameManager : MonoBehaviour
{
    [SerializeField] float roomFadeTime = 0.25f;
    [SerializeField] float deathFadeTime = 0.6f;
    [SerializeField] float menuFadeTime = 0.8f;

    static GameManager instance;
    public static GameManager Instance
    {
        get
        {
            if (instance == null) new GameObject("GameManager").AddComponent<GameManager>();
            return instance;
        }
    }

    public bool IsTransitioning { get; private set; }

    // Куда возрождать, если игрок ещё не отдыхал на скамейке
    string fallbackScene;
    Vector2 fallbackPosition;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Bootstrap() => _ = Instance;

    void Awake()
    {
        if (instance != null && instance != this) { Destroy(gameObject); return; }
        instance = this;
        DontDestroyOnLoad(gameObject);
    }

    void Start()
    {
        fallbackScene = SceneManager.GetActiveScene().name;
        if (PersistentPlayer.Instance) fallbackPosition = PersistentPlayer.Instance.transform.position;
    }

    // ---------- Переход между комнатами ----------

    public void GoToRoom(string scene, string entranceId)
    {
        if (IsTransitioning) return;
        StartCoroutine(RoomTransitionRoutine(scene, entranceId));
    }

    IEnumerator RoomTransitionRoutine(string scene, string entranceId)
    {
        IsTransitioning = true;
        var player = PersistentPlayer.Instance;
        if (!player)
        {
            Debug.LogError("Нет игрока с компонентом PersistentPlayer");
            IsTransitioning = false;
            yield break;
        }

        // Пока экран темнеет, персонаж продолжает идти туда, куда шёл
        player.Controller.LockInput(true, GameInput.X);
        yield return ScreenFader.Instance.FadeOut(roomFadeTime);

        yield return SceneManager.LoadSceneAsync(scene);

        var entrance = RoomEntrance.Find(entranceId);
        float autoWalk = 0f;
        if (entrance)
        {
            PlaceAtEntrance(player.Controller, entrance);
            autoWalk = entrance.AutoWalkTime;
            fallbackScene = scene;
            fallbackPosition = entrance.transform.position;
        }
        else
        {
            Debug.LogWarning($"В сцене '{scene}' нет RoomEntrance с id '{entranceId}'");
            player.Controller.LockInput(false);
        }

        player.Health.BroadcastState();
        CameraFollow.SnapAll();

        var fade = StartCoroutine(ScreenFader.Instance.FadeIn(roomFadeTime));
        yield return new WaitForSeconds(autoWalk);
        player.Controller.LockInput(false);
        yield return fade;

        IsTransitioning = false;
    }

    static void PlaceAtEntrance(PlayerController c, RoomEntrance e)
    {
        Vector2 pos = e.transform.position;
        switch (e.Direction)
        {
            case EnterDirection.WalkRight:
                c.SetFacing(1);
                c.Teleport(pos);
                c.LockInput(true, 1);
                break;
            case EnterDirection.WalkLeft:
                c.SetFacing(-1);
                c.Teleport(pos);
                c.LockInput(true, -1);
                break;
            case EnterDirection.JumpUp:
                // Вылетает снизу и немного смещается вперёд, чтобы встать на край
                c.Teleport(pos, new Vector2(0, e.JumpUpVelocity));
                c.LockInput(true, c.Facing);
                break;
            case EnterDirection.FallDown:
                c.Teleport(pos);
                c.LockInput(true, 0);
                break;
        }
    }

    // ---------- Смерть и возрождение ----------

    public void Respawn()
    {
        if (IsTransitioning) return;
        StartCoroutine(RespawnRoutine());
    }

    IEnumerator RespawnRoutine()
    {
        IsTransitioning = true;
        yield return ScreenFader.Instance.FadeOut(deathFadeTime);

        var d = SaveSystem.Data;
        bool useBench = d.hasBench && !string.IsNullOrEmpty(d.scene);
        string scene = useBench ? d.scene : fallbackScene ?? SceneManager.GetActiveScene().name;
        Vector2 pos = useBench ? d.benchPosition : fallbackPosition;

        // Сцена перезагружается всегда — враги возвращаются на места
        yield return SceneManager.LoadSceneAsync(scene);

        var player = PersistentPlayer.Instance;
        if (player)
        {
            player.Controller.Teleport(pos);
            player.Controller.LockInput(false);
            player.Health.Revive();
            player.Health.BroadcastState();
        }
        CameraFollow.SnapAll();

        yield return ScreenFader.Instance.FadeIn(deathFadeTime);
        IsTransitioning = false;
    }

    // ---------- Меню ----------

    /// <summary>
    /// Начать игру из меню: если есть скамейка в сохранении — оттуда, иначе с firstScene.
    /// Для новой игры сначала вызовите SaveSystem.DeleteSave().
    /// </summary>
    public void LoadGame(string firstScene)
    {
        if (IsTransitioning) return;
        StartCoroutine(LoadGameRoutine(firstScene));
    }

    IEnumerator LoadGameRoutine(string firstScene)
    {
        IsTransitioning = true;
        yield return ScreenFader.Instance.FadeOut(menuFadeTime);

        var d = SaveSystem.Data;
        bool useBench = d.hasBench && !string.IsNullOrEmpty(d.scene);
        string scene = useBench ? d.scene : firstScene;

        yield return SceneManager.LoadSceneAsync(scene);

        // Игрок появился вместе со сценой (префаб в комнате) и стал общим
        var player = PersistentPlayer.Instance;
        if (player)
        {
            if (useBench) player.Controller.Teleport(d.benchPosition);
            player.Health.Revive();
            player.Health.BroadcastState();
            fallbackScene = scene;
            fallbackPosition = player.transform.position;
        }
        CameraFollow.SnapAll();

        yield return ScreenFader.Instance.FadeIn(menuFadeTime);
        IsTransitioning = false;
    }

    /// <summary>Выйти в главное меню: игрок удаляется, время снова идёт.</summary>
    public void QuitToMenu(string menuScene)
    {
        if (IsTransitioning) return;
        StartCoroutine(QuitToMenuRoutine(menuScene));
    }

    IEnumerator QuitToMenuRoutine(string menuScene)
    {
        IsTransitioning = true;
        yield return ScreenFader.Instance.FadeOut(menuFadeTime);

        Time.timeScale = 1f;
        if (PersistentPlayer.Instance) Destroy(PersistentPlayer.Instance.gameObject);
        yield return SceneManager.LoadSceneAsync(menuScene);

        yield return ScreenFader.Instance.FadeIn(menuFadeTime);
        IsTransitioning = false;
    }
}
