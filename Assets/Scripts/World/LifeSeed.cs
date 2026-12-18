using UnityEngine;

/// <summary>
/// Семя жизни: +1 к максимуму здоровья. Лежит в тайниках — награда за необязательное испытание
/// (в Тихих Корнях — в камере под разорванным корнем-мостом, на арене — за печатью Хранителя).
/// Подобранные семена запоминаются в сохранении.
/// </summary>
[RequireComponent(typeof(Collider2D))]
public class LifeSeed : MonoBehaviour
{
    [Tooltip("Уникальный id для сохранения")]
    [SerializeField] string id;
    [SerializeField] int bonus = 1;
    [SerializeField] SoundEvent pickupSound;
    [Header("Покачивание")]
    [SerializeField] float bobHeight = 0.14f;
    [SerializeField] float bobSpeed = 2.8f;

    Vector3 basePos;

    void Reset() => GetComponent<Collider2D>().isTrigger = true;

    void Start()
    {
        basePos = transform.position;
        if (!string.IsNullOrEmpty(id) && SaveSystem.Data.collectedSeeds.Contains(id)) gameObject.SetActive(false);
    }

    void Update() => transform.position = basePos + Vector3.up * (Mathf.Sin(Time.time * bobSpeed) * bobHeight);

    void OnTriggerEnter2D(Collider2D other)
    {
        var health = other.GetComponentInParent<PlayerHealth>();
        if (!other.CompareTag("Player") || !health) return;
        health.AddMaxHealth(bonus);
        SaveSystem.Data.bonusHealth += bonus;
        if (!string.IsNullOrEmpty(id)) SaveSystem.Data.collectedSeeds.Add(id);
        SaveSystem.Save();
        AudioManager.Play(pickupSound, transform.position);
        HitStop.Do(0.12f);
        gameObject.SetActive(false);
    }
}
