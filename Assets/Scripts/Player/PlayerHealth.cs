using System.Collections;
using UnityEngine;

/// <summary>
/// Здоровье игрока в "масках", кадры неуязвимости, отбрасывание, лечение за энергию.
/// Энергия копится за попадания по врагам (событие GameEvents.OnEnemyHit).
/// </summary>
[RequireComponent(typeof(PlayerController))]
public class PlayerHealth : MonoBehaviour, IDamageable
{

    [Header("Здоровье")]
    [SerializeField] int maxHealth = 5;
    [SerializeField] float invincibleTime = 1.0f;
    [SerializeField] Vector2 knockback = new(8f, 8f);
    [SerializeField] float knockbackDuration = 0.2f;

    [Header("Лечение")]
    [SerializeField] int maxEnergy = 99;
    [SerializeField] int healCost = 33;
    [SerializeField] float healChannelTime = 1.0f;

    [Header("Визуал")]
    [SerializeField] SpriteRenderer sprite;

    [Header("Звуки")]
    [SerializeField] SoundEvent hurtSound;
    [SerializeField] SoundEvent healSound;
    [SerializeField] SoundEvent deathSound;

    PlayerController controller;
    float invincibleTimer, healTimer;
    bool dead;

    public int Health { get; private set; }
    public int MaxHealth => maxHealth;
    public int Energy { get; private set; }
    public int MaxEnergy => maxEnergy;

    void Awake()
    {
        controller = GetComponent<PlayerController>();
        if (!sprite) sprite = GetComponentInChildren<SpriteRenderer>();
        maxHealth += SaveSystem.Data.bonusHealth; // подобранные семена жизни
        Health = maxHealth;
    }

    /// <summary>Семя жизни: +максимум и полное здоровье.</summary>
    public void AddMaxHealth(int amount)
    {
        maxHealth += amount;
        Health = maxHealth;
        GameEvents.HealthChanged(Health, maxHealth);
    }

    void Start() => GameEvents.HealthChanged(Health, maxHealth);

    void OnEnable() => GameEvents.OnEnemyHit += AddEnergy;
    void OnDisable() => GameEvents.OnEnemyHit -= AddEnergy;

    void Update()
    {
        if (PauseMenu.IsPaused) return;
        invincibleTimer -= Time.deltaTime;
        if (sprite) sprite.enabled = invincibleTimer <= 0 || Mathf.Repeat(Time.time, 0.15f) > 0.075f;

        // Лечение: держать клавишу стоя на земле
        bool canHeal = GameInput.Held(GameAction.Heal) && !controller.InputBlocked && controller.IsGrounded && Energy >= healCost && Health < maxHealth;
        healTimer = canHeal ? healTimer + Time.deltaTime : 0;
        if (healTimer >= healChannelTime)
        {
            healTimer = 0;
            Energy -= healCost;
            Health++;
            AudioManager.Play(healSound, transform.position);
            Healed?.Invoke();
            GameEvents.HealthChanged(Health, maxHealth);
            GameEvents.EnergyChanged(Energy, maxEnergy);
        }
    }

    void AddEnergy(int amount)
    {
        Energy = Mathf.Min(Energy + amount, maxEnergy);
        GameEvents.EnergyChanged(Energy, maxEnergy);
    }

    public void TakeDamage(int amount, Vector2 hitDirection)
    {
        if (dead || invincibleTimer > 0 || controller.IsDashing) return;

        Health = Mathf.Max(Health - amount, 0);
        invincibleTimer = invincibleTime;
        healTimer = 0;
        GameEvents.HealthChanged(Health, maxHealth);
        HitStop.Do(0.1f);
        Vfx.PlayerHurt(transform.position);
        AudioManager.Play(hurtSound, transform.position);
        CameraFollow.Shake(0.3f, 0.3f);
        if (Health > 0) Hurt?.Invoke();

        float side = hitDirection.x != 0 ? Mathf.Sign(hitDirection.x) : -controller.Facing;
        controller.ApplyKnockback(new Vector2(side * knockback.x, knockback.y), knockbackDuration);

        if (Health == 0) StartCoroutine(Die());
    }

    /// <summary>Полное восстановление (на скамейке).</summary>
    public void RestoreFull()
    {
        Health = maxHealth;
        GameEvents.HealthChanged(Health, maxHealth);
    }

    /// <summary>Вернуть к жизни после смерти (вызывает GameManager при возрождении).</summary>
    public void Revive()
    {
        dead = false;
        controller.enabled = true;
        invincibleTimer = 0;
        healTimer = 0;
        RestoreFull();
    }

    public bool IsDead => dead;
    /// <summary>Игрок держит клавишу лечения и оно идёт.</summary>
    public bool IsHealing => healTimer > 0;
    public event System.Action Hurt, Died, Healed;

    /// <summary>Разослать текущее состояние (новый HUD в новой сцене должен его узнать).</summary>
    public void BroadcastState()
    {
        GameEvents.HealthChanged(Health, maxHealth);
        GameEvents.EnergyChanged(Energy, maxEnergy);
    }

    IEnumerator Die()
    {
        dead = true;
        controller.enabled = false;
        AudioManager.Play(deathSound, transform.position);
        GameEvents.PlayerDied();
        Died?.Invoke();
        yield return new WaitForSeconds(1.5f);
        GameManager.Instance.Respawn();
    }
}
