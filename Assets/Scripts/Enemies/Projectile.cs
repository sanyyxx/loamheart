using UnityEngine;

/// <summary>
/// Снаряд врага. Летит по прямой, ранит игрока, исчезает об стены.
/// Игрок может разбить снаряд ударом (и даже отскочить от него ударом вниз).
/// Префаб: SpriteRenderer + Rigidbody2D + CircleCollider2D (Is Trigger) + этот скрипт, слой Enemy.
/// </summary>
[RequireComponent(typeof(Rigidbody2D), typeof(Collider2D))]
public class Projectile : MonoBehaviour, IDamageable
{
    [SerializeField] float speed = 9f;
    [SerializeField] float lifetime = 4f;
    [SerializeField] int damage = 1;
    [SerializeField] LayerMask groundLayer;
    [Tooltip("Можно ли разбить снаряд атакой")]
    [SerializeField] bool destructible = true;
    [SerializeField] GameObject hitEffect;
    [Tooltip("Цвет частиц при разрушении, если Hit Effect не задан")]
    [SerializeField] Color effectColor = new(0.9f, 0.6f, 1f);
    [SerializeField] SoundEvent impactSound;

    Rigidbody2D rb;

    void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        rb.bodyType = RigidbodyType2D.Dynamic; // Dynamic-триггер ловит и стены, и игрока
        rb.gravityScale = 0f;
        GetComponent<Collider2D>().isTrigger = true;
    }

    /// <summary>Выпустить веер из count снарядов с общим углом spread (градусы).</summary>
    public static void FireFan(Projectile prefab, Vector2 origin, Vector2 direction, int count, float spread)
    {
        for (int i = 0; i < count; i++)
        {
            float angle = count == 1 ? 0 : Mathf.Lerp(-spread / 2, spread / 2, i / (float)(count - 1));
            Vector2 dir = Quaternion.Euler(0, 0, angle) * direction;
            Instantiate(prefab, origin, Quaternion.identity).Launch(dir);
        }
    }

    public void Launch(Vector2 direction)
    {
        direction.Normalize();
        rb.linearVelocity = direction * speed;
        transform.right = direction; // спрайт должен "смотреть" вправо
        Destroy(gameObject, lifetime);
    }

    void OnTriggerEnter2D(Collider2D other)
    {
        if (other.CompareTag("Player"))
        {
            var hp = other.GetComponentInParent<PlayerHealth>();
            if (hp) hp.TakeDamage(damage, rb.linearVelocity.normalized);
            Explode();
        }
        else if ((groundLayer.value & (1 << other.gameObject.layer)) != 0)
        {
            Explode();
        }
    }

    public void TakeDamage(int amount, Vector2 hitDirection)
    {
        if (destructible) Explode();
    }

    void Explode()
    {
        AudioManager.Play(impactSound, transform.position);
        if (hitEffect) Instantiate(hitEffect, transform.position, Quaternion.identity);
        else Vfx.Burst(transform.position, effectColor, count: 6, speed: 3f, size: 0.2f, lifetime: 0.3f, gravity: 0f, streaks: false);
        Destroy(gameObject);
    }
}
