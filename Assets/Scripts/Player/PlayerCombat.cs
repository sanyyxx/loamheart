using UnityEngine;

/// <summary>
/// Атака гвоздём-клинком в три стороны: вбок, вверх, вниз (в воздухе).
/// Удар вниз по врагу даёт отскок вверх (pogo). Каждое попадание даёт энергию для лечения.
/// </summary>
[RequireComponent(typeof(PlayerController))]
public class PlayerCombat : MonoBehaviour
{

    [Header("Атака")]
    [SerializeField] int damage = 1;
    [SerializeField] float attackCooldown = 0.35f;
    [Tooltip("Зоны удара (размер и центр) относительно ступней героя — как в превью; центр бокового — для взгляда вправо")]
    [SerializeField] Vector2 sideHitbox = new(2.1f, 1.6f);
    [SerializeField] Vector2 sideCenter = new(1.1f, 0.85f);
    [SerializeField] Vector2 upHitbox = new(1.7f, 2.6f);
    [SerializeField] Vector2 upCenter = new(0f, 2.0f);
    [SerializeField] Vector2 downHitbox = new(1.7f, 2.15f);
    [SerializeField] Vector2 downCenter = new(0f, -0.68f);
    [SerializeField] LayerMask hittableLayers;

    [Header("Отдача")]
    [SerializeField] float pogoForce = 14f;
    [SerializeField] float selfRecoil = 4f;
    [SerializeField] float hitStopDuration = 0.05f;
    [SerializeField] int energyPerHit = 11;

    [Header("Визуал (необязательно)")]
    [SerializeField] Animator animator;

    [Header("Звуки")]
    [SerializeField] SoundEvent swingSound;
    [Tooltip("Звук клинка при попадании (сам враг издаёт свой звук отдельно)")]
    [SerializeField] SoundEvent hitSound;

    PlayerController controller;
    Rigidbody2D rb;
    float cooldownTimer;
    readonly Collider2D[] hits = new Collider2D[8];

    enum Dir { Side, Up, Down }

    void Awake()
    {
        controller = GetComponent<PlayerController>();
        rb = GetComponent<Rigidbody2D>();
    }

    void Update()
    {
        if (PauseMenu.IsPaused) return;
        cooldownTimer -= Time.deltaTime;
        if (!GameInput.Down(GameAction.Attack) || cooldownTimer > 0 || controller.InputBlocked) return;

        cooldownTimer = attackCooldown;
        float v = GameInput.Y;
        Dir dir = v > 0.5f ? Dir.Up
                : v < -0.5f && !controller.IsGrounded ? Dir.Down
                : Dir.Side;
        Attack(dir);
    }

    /// <summary>Удар начат: направление (вверх/вниз/вперёд). Для анимаций и взмаха.</summary>
    public event System.Action<Vector2> Attacked;

    /// <summary>Клинок попал: точка попадания и направление удара. Для вспышки попадания.</summary>
    public event System.Action<Vector2, Vector2> Struck;

    void Attack(Dir dir)
    {
        Attacked?.Invoke(DirVector(dir));
        if (animator) animator.SetTrigger(dir switch { Dir.Up => "AttackUp", Dir.Down => "AttackDown", _ => "Attack" });
        AudioManager.Play(swingSound, transform.position);

        GetHitbox(dir, out Vector2 center, out Vector2 size);
        var filter = new ContactFilter2D { useLayerMask = true, layerMask = hittableLayers, useTriggers = true };
        int count = Physics2D.OverlapBox(center, size, 0f, filter, hits);

        bool hitSomething = false;
        Vector2 hitDir = DirVector(dir);

        for (int i = 0; i < count; i++)
        {
            if (hits[i].transform.root == transform.root) continue;
            if (hits[i].TryGetComponent(out IDamageable target) ||
                (target = hits[i].GetComponentInParent<IDamageable>()) != null)
            {
                target.TakeDamage(damage, hitDir);
                Vector2 point = hits[i].ClosestPoint(center);
                Vfx.HitSpark(point);
                Struck?.Invoke(point, hitDir);
                hitSomething = true;
            }
        }

        if (!hitSomething) return;

        GameEvents.EnemyHit(energyPerHit);
        AudioManager.Play(hitSound, transform.position);
        HitStop.Do(hitStopDuration);
        CameraFollow.Shake(0.08f, 0.1f);

        if (dir == Dir.Down)
            controller.Bounce(pogoForce);
        else if (dir == Dir.Side)
            rb.linearVelocity = new Vector2(-controller.Facing * selfRecoil, rb.linearVelocity.y);
    }

    Vector2 DirVector(Dir dir) => dir switch
    {
        Dir.Up => Vector2.up,
        Dir.Down => Vector2.down,
        _ => new Vector2(controller.Facing, 0)
    };

    // Опорная точка героя — у ступней, поэтому зоны заданы смещением от неё, а не «на 1 юнит в сторону удара»
    void GetHitbox(Dir dir, out Vector2 center, out Vector2 size)
    {
        int face = controller ? controller.Facing : 1;
        (size, center) = dir switch
        {
            Dir.Up => (upHitbox, upCenter),
            Dir.Down => (downHitbox, downCenter),
            _ => (sideHitbox, new Vector2(sideCenter.x * face, sideCenter.y)),
        };
        center += (Vector2)transform.position;
    }

    void OnDrawGizmosSelected()
    {
        if (!Application.isPlaying) controller = GetComponent<PlayerController>();
        Gizmos.color = Color.red;
        foreach (Dir d in System.Enum.GetValues(typeof(Dir)))
        {
            GetHitbox(d, out Vector2 center, out Vector2 size);
            Gizmos.DrawWireCube(center, size);
        }
    }
}
