using UnityEngine;

/// <summary>Шипы, кислота и т.п. — наносят урон при касании. Также подходит для тела врага.</summary>
public class Hazard : MonoBehaviour
{
    [SerializeField] int damage = 1;

    void OnCollisionStay2D(Collision2D c) => TryHurt(c.collider);
    void OnTriggerStay2D(Collider2D c) => TryHurt(c);

    void TryHurt(Collider2D other)
    {
        if (!other.CompareTag("Player")) return;
        var hp = other.GetComponentInParent<PlayerHealth>();
        if (hp) hp.TakeDamage(damage, (other.transform.position - transform.position).normalized);
    }
}
