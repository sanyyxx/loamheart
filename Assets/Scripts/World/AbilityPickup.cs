using UnityEngine;

/// <summary>Предмет, открывающий способность. Collider2D с Is Trigger.</summary>
[RequireComponent(typeof(Collider2D))]
public class AbilityPickup : MonoBehaviour
{
    [SerializeField] Ability ability;
    [SerializeField] SoundEvent pickupSound;

    void Start()
    {
        // Уже подобрано в сохранении — не показываем повторно
        if (SaveSystem.Data.abilities.Contains(ability)) gameObject.SetActive(false);
    }

    void OnTriggerEnter2D(Collider2D other)
    {
        if (!other.CompareTag("Player")) return;
        var abilities = other.GetComponentInParent<PlayerAbilities>();
        if (!abilities) return;

        abilities.Unlock(ability);
        AudioManager.Play(pickupSound);
        Debug.Log($"Открыта способность: {ability}");
        gameObject.SetActive(false);
    }
}
