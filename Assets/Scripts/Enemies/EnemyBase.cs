using System.Collections;
using UnityEngine;

/// <summary>
/// Общая основа всех врагов: здоровье, получение урона, отбрасывание, оглушение,
/// мигание при ударе, смерть. Поведение задаётся в наследниках через StateMachine.
/// </summary>
[RequireComponent(typeof(Rigidbody2D))]
public abstract class EnemyBase : MonoBehaviour, IDamageable
{
    [SerializeField] protected EnemyData data;
    [SerializeField] protected SpriteRenderer sprite;
    [SerializeField] GameObject deathEffect;
    [Tooltip("Цвет частиц при смерти — у каждого вида врагов свой")]
    [SerializeField] Color essenceColor = new(0.85f, 0.95f, 1f);
    [Tooltip("Слой земли и стен: для проверки, видит ли враг игрока, и для сенсоров")]
    [SerializeField] protected LayerMask groundLayer;

    [Header("Звуки")]
    [SerializeField] protected SoundEvent hitSound;
    [SerializeField] protected SoundEvent deathSound;
    [Tooltip("Заметил игрока")]
    [SerializeField] protected SoundEvent alertSound;

    protected Rigidbody2D rb;
    protected Transform player;
    protected readonly StateMachine fsm = new();

    /// <summary>События для анимации (EnemyAnimator): получил урон, погиб, сработал триггер анимации.</summary>
    public event System.Action Hurt, Died;
    public event System.Action<string> AnimTriggered;
    /// <summary>Имя текущего состояния автомата — по нему EnemyAnimator выбирает клип.</summary>
    public virtual string StateName => fsm.Current != null ? fsm.Current.GetType().Name : "";

    protected void RaiseHurt() => Hurt?.Invoke();
    protected void RaiseDied() => Died?.Invoke();
    protected void RaiseAnim(string trigger) => AnimTriggered?.Invoke(trigger);

    public int Health { get; protected set; }
    public int MaxHealth => data ? data.maxHealth : 3;
    public bool IsStunned => stunTimer > 0;
    public int Facing { get; protected set; } = 1;
    public EnemyData Data => data;
    public Rigidbody2D Body => rb;
    public Transform Player => player;

    float stunTimer;

    protected virtual void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        if (!sprite) sprite = GetComponentInChildren<SpriteRenderer>();
        Health = MaxHealth;
    }

    protected virtual void Start()
    {
        var p = GameObject.FindGameObjectWithTag("Player");
        if (p) player = p.transform;
    }

    protected virtual void Update()
    {
        if (stunTimer > 0) { stunTimer -= Time.deltaTime; return; }
        fsm.Tick();
        transform.localScale = new Vector3(Facing, 1, 1);
    }

    protected virtual void FixedUpdate()
    {
        if (!IsStunned) fsm.FixedTick();
    }

    public float DistanceToPlayer => player ? Vector2.Distance(transform.position, player.position) : float.MaxValue;

    /// <summary>Между врагом и игроком нет стен.</summary>
    public bool CanSeePlayer() =>
        player && !Physics2D.Linecast(transform.position, player.position, groundLayer);

    /// <summary>Игрок ближе range и его не закрывают стены.</summary>
    public bool Notices(float range) => DistanceToPlayer < range && CanSeePlayer();

    public void FaceTowards(float x) { if (Mathf.Abs(x - transform.position.x) > 0.05f) Facing = x > transform.position.x ? 1 : -1; }

    public void PlaySound(SoundEvent sound) => AudioManager.Play(sound, transform.position);
    public void PlayAlert() => PlaySound(alertSound);

    public virtual void TakeDamage(int amount, Vector2 hitDirection)
    {
        Health -= amount;
        StartCoroutine(Flash());
        PlaySound(hitSound);

        if (Health <= 0) { Die(); return; }
        RaiseHurt();

        stunTimer = data ? data.stunTime : 0.2f;
        float force = data ? data.knockbackForce : 6f;
        rb.linearVelocity = new Vector2(hitDirection.x, Mathf.Max(hitDirection.y, 0.3f)) * force;
    }

    protected virtual void Die()
    {
        RaiseDied();
        PlaySound(deathSound);
        SpawnDeathEffects();
        Destroy(gameObject);
    }

    protected void SpawnDeathEffects()
    {
        if (deathEffect) Instantiate(deathEffect, transform.position, Quaternion.identity);
        Vfx.EnemyDeath(transform.position, essenceColor);
    }

    protected IEnumerator Flash()
    {
        if (!sprite) yield break;
        sprite.color = Color.red;
        yield return new WaitForSeconds(0.08f);
        if (sprite) sprite.color = Color.white;
    }

    /// <summary>Ранит ли игрока при касании (босс, например, не ранит после смерти).</summary>
    protected virtual bool DealsContactDamage => true;

    void OnCollisionStay2D(Collision2D c)
    {
        if (!DealsContactDamage || !c.collider.CompareTag("Player")) return;
        var hp = c.collider.GetComponentInParent<PlayerHealth>();
        if (hp) hp.TakeDamage(data ? data.contactDamage : 1, (c.transform.position - transform.position).normalized);
    }
}
