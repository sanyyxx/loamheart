using UnityEngine;

/// <summary>
/// Камера следует за игроком с упреждением по направлению взгляда,
/// не выходит за RoomBounds комнаты и умеет трястись (удары, приземления босса).
/// Повесьте на Main Camera (Orthographic) в каждой сцене.
/// </summary>
[RequireComponent(typeof(Camera))]
public class CameraFollow : MonoBehaviour
{
    [SerializeField] Vector2 offset = new(0f, 1f);
    [SerializeField] float lookAhead = 1.5f;
    [SerializeField] float smoothTime = 0.15f;

    Camera cam;
    Transform target;
    RoomBounds bounds;
    RoomBounds arenaBounds; // если задано — важнее границ комнаты (бой с боссом)
    Vector3 velocity;
    Vector3 smoothPosition;  // позиция без тряски

    float shakeAmplitude, shakeTimer, shakeDuration;

    void Awake()
    {
        cam = GetComponent<Camera>();
        smoothPosition = transform.position;
    }

    void Start() => Snap();

    void LateUpdate()
    {
        if (target || FindTarget())
            smoothPosition = Vector3.SmoothDamp(smoothPosition, Desired(), ref velocity, smoothTime);

        // Тряска на unscaled-времени — работает и во время hit-stop
        Vector3 shake = Vector3.zero;
        if (shakeTimer > 0)
        {
            shakeTimer -= Time.unscaledDeltaTime;
            float k = shakeTimer / shakeDuration;
            shake = (Vector3)(Random.insideUnitCircle * shakeAmplitude * k);
        }
        transform.position = smoothPosition + shake;
    }

    /// <summary>Мгновенно поставить камеру на игрока (после перехода).</summary>
    public void Snap()
    {
        if (!FindTarget()) return;
        bounds = RoomBounds.FindRoomBounds();
        arenaBounds = null;
        smoothPosition = Desired();
        transform.position = smoothPosition;
        velocity = Vector3.zero;
    }

    public static void SnapAll()
    {
        foreach (var c in FindObjectsByType<CameraFollow>(FindObjectsSortMode.None)) c.Snap();
    }

    /// <summary>Ограничить камеру ареной (null — вернуть границы комнаты). Камера переезжает плавно.</summary>
    public static void SetArenaAll(RoomBounds arena)
    {
        foreach (var c in FindObjectsByType<CameraFollow>(FindObjectsSortMode.None)) c.arenaBounds = arena;
    }

    /// <summary>Встряхнуть камеру. amplitude в юнитах (0.1 — лёгкий удар, 0.4 — сильный).</summary>
    public static void Shake(float amplitude, float duration = 0.2f)
    {
        if (!GameSettings.ScreenShake) return;
        foreach (var c in FindObjectsByType<CameraFollow>(FindObjectsSortMode.None))
        {
            if (amplitude < c.shakeAmplitude * (c.shakeTimer / Mathf.Max(c.shakeDuration, 0.001f))) continue;
            c.shakeAmplitude = amplitude;
            c.shakeDuration = c.shakeTimer = duration;
        }
    }

    bool FindTarget()
    {
        if (PersistentPlayer.Instance) target = PersistentPlayer.Instance.transform;
        else
        {
            var p = GameObject.FindGameObjectWithTag("Player");
            target = p ? p.transform : null;
        }
        return target;
    }

    Vector3 Desired()
    {
        float facing = Mathf.Sign(target.localScale.x);
        Vector3 p = target.position + (Vector3)offset + Vector3.right * facing * lookAhead;
        p = ClampToRoom(p);
        p.z = transform.position.z;
        return p;
    }

    Vector3 ClampToRoom(Vector3 p)
    {
        RoomBounds active = arenaBounds ? arenaBounds : bounds;
        if (!active) return p;
        Bounds b = active.Bounds;
        float halfH = cam.orthographicSize;
        float halfW = halfH * cam.aspect;

        p.x = b.size.x <= halfW * 2 ? b.center.x : Mathf.Clamp(p.x, b.min.x + halfW, b.max.x - halfW);
        p.y = b.size.y <= halfH * 2 ? b.center.y : Mathf.Clamp(p.y, b.min.y + halfH, b.max.y - halfH);
        return p;
    }
}
