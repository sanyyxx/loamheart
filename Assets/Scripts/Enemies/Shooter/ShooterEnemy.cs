using UnityEngine;

public enum AimMode
{
    AtPlayer,   // стреляет прямо в игрока
    Forward     // стреляет туда, куда смотрит (для турелей в узких коридорах)
}

/// <summary>
/// Стреляющий враг: стоит на месте. Заметив игрока — замахивается (мигает жёлтым,
/// чтобы игрок успел среагировать), стреляет, перезаряжается.
/// Подходит и для наземного стрелка, и для турели на стене/потолке.
/// </summary>
public class ShooterEnemy : EnemyBase
{
    [Header("Стрельба")]
    [SerializeField] Projectile projectilePrefab;
    [SerializeField] Transform firePoint;
    [SerializeField] AimMode aimMode = AimMode.AtPlayer;
    [Tooltip("Сколько снарядов за выстрел (веер)")]
    [SerializeField, Min(1)] int projectilesPerShot = 1;
    [Tooltip("Угол веера в градусах")]
    [SerializeField] float spreadAngle = 30f;

    [Header("Тайминги")]
    [Tooltip("Замах перед выстрелом — время на реакцию игрока")]
    [SerializeField] float windUpTime = 0.6f;
    [SerializeField] float cooldownTime = 1.5f;
    [Tooltip("Поворачивается к игроку (выключите для турели)")]
    [SerializeField] bool turnsToPlayer = true;

    [Header("Визуал (необязательно)")]
    [SerializeField] Animator animator;
    [SerializeField] Color windUpColor = new(1f, 0.85f, 0.2f);

    [Header("Звуки стрельбы")]
    [SerializeField] SoundEvent windUpSound;
    [SerializeField] SoundEvent shootSound;

    public void PlayWindUpSound() => PlaySound(windUpSound);

    public float WindUpTime => windUpTime;
    public float CooldownTime => cooldownTime;
    public bool TurnsToPlayer => turnsToPlayer;

    public ShooterIdleState Idle { get; private set; }
    public ShooterWindUpState WindUp { get; private set; }
    public ShooterCooldownState Cooldown { get; private set; }

    protected override void Awake()
    {
        base.Awake();
        Idle = new ShooterIdleState(this);
        WindUp = new ShooterWindUpState(this);
        Cooldown = new ShooterCooldownState(this);
    }

    protected override void Start()
    {
        base.Start();
        fsm.ChangeState(Idle);
    }

    protected override void FixedUpdate()
    {
        base.FixedUpdate();
        // Стоит на месте (но отбрасывание от ударов работает)
        if (!IsStunned) rb.linearVelocity = new Vector2(0, rb.linearVelocity.y);
    }

    public void ChangeState(IState s) => fsm.ChangeState(s);

    public void SetWindUpVisual(float t)
    {
        if (sprite) sprite.color = Color.Lerp(Color.white, windUpColor, Mathf.PingPong(t * 8f, 1f));
    }

    public void ResetVisual()
    {
        if (sprite) sprite.color = Color.white;
    }

    public void TriggerAnim(string name)
    {
        if (animator) animator.SetTrigger(name);
        RaiseAnim(name);
    }

    public void Shoot()
    {
        if (!projectilePrefab)
        {
            Debug.LogWarning($"{name}: не назначен префаб снаряда", this);
            return;
        }

        Vector2 origin = firePoint ? (Vector2)firePoint.position : (Vector2)transform.position;
        Vector2 baseDir = aimMode == AimMode.AtPlayer && Player
            ? ((Vector2)Player.position - origin).normalized
            : new Vector2(Facing, 0);
        // В режиме Forward у повёрнутой турели стреляем по её оси
        if (aimMode == AimMode.Forward && firePoint) baseDir = firePoint.right * Facing;

        Projectile.FireFan(projectilePrefab, origin, baseDir, projectilesPerShot, spreadAngle);
        PlaySound(shootSound);
    }

    void OnDrawGizmosSelected()
    {
        if (!data) return;
        Gizmos.color = new Color(1, 0, 0, 0.3f);
        Gizmos.DrawWireSphere(transform.position, data.detectRange);
    }
}
