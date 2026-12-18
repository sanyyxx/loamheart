using UnityEngine;

/// <summary>
/// Летающий враг: висит у "дома" и покачивается; заметив игрока — летит к нему
/// с инерцией (заносит на поворотах); потеряв — возвращается домой.
/// Гравитация отключается автоматически.
/// </summary>
public class FlyerEnemy : EnemyBase
{
    [Header("Полёт")]
    [Tooltip("Как быстро меняет скорость. Меньше — сильнее заносит")]
    [SerializeField] float acceleration = 12f;
    [SerializeField] float bobAmplitude = 0.4f;
    [SerializeField] float bobSpeed = 2f;
    [Tooltip("Сколько секунд помнит игрока, когда тот спрятался за стеной")]
    [SerializeField] float memoryTime = 2f;

    public Vector2 Home { get; private set; }
    public float BobAmplitude => bobAmplitude;
    public float BobSpeed => bobSpeed;
    public float MemoryTime => memoryTime;

    public FlyerIdleState Idle { get; private set; }
    public FlyerChaseState Chase { get; private set; }
    public FlyerReturnState Return { get; private set; }

    protected override void Awake()
    {
        base.Awake();
        rb.gravityScale = 0f;
        rb.linearDamping = 2f; // чтобы после отбрасывания не улетал бесконечно
        Home = transform.position;

        Idle = new FlyerIdleState(this);
        Chase = new FlyerChaseState(this);
        Return = new FlyerReturnState(this);
    }

    protected override void Start()
    {
        base.Start();
        fsm.ChangeState(Idle);
    }

    public void ChangeState(IState s) => fsm.ChangeState(s);

    /// <summary>Плавно разогнаться к точке с максимальной скоростью speed.</summary>
    public void FlyTowards(Vector2 point, float speed)
    {
        Vector2 toPoint = point - (Vector2)transform.position;
        // У цели замедляемся, чтобы не дрожать на месте
        Vector2 desired = Vector2.ClampMagnitude(toPoint * 3f, speed);
        rb.linearVelocity = Vector2.MoveTowards(rb.linearVelocity, desired, acceleration * Time.fixedDeltaTime);
        if (Mathf.Abs(rb.linearVelocity.x) > 0.2f) Facing = rb.linearVelocity.x > 0 ? 1 : -1;
    }

    void OnDrawGizmosSelected()
    {
        if (!data) return;
        Vector3 home = Application.isPlaying ? (Vector3)Home : transform.position;
        Gizmos.color = new Color(1, 0, 0, 0.3f);
        Gizmos.DrawWireSphere(home, data.detectRange);
        Gizmos.color = new Color(1, 0.5f, 0, 0.3f);
        Gizmos.DrawWireSphere(home, data.loseRange);
    }
}
