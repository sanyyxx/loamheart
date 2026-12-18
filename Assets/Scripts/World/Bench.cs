using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Точка сохранения ("скамейка"). Игрок подходит и нажимает W/↑:
/// здоровье восстанавливается, прогресс сохраняется, здесь же будет возрождение.
/// Нужен Collider2D с галочкой Is Trigger.
/// </summary>
[RequireComponent(typeof(Collider2D))]
public class Bench : MonoBehaviour
{
    [SerializeField] GameObject prompt; // подсказка "Отдохнуть" (необязательно)
    [SerializeField] SoundEvent restSound;

    PlayerHealth playerInRange;

    void Start() { if (prompt) prompt.SetActive(false); }

    void Update()
    {
        if (!playerInRange) return;
        if (GameInput.Down(GameAction.Interact)) Rest();
    }

    void Rest()
    {
        playerInRange.RestoreFull();
        AudioManager.Play(restSound, transform.position);
        var d = SaveSystem.Data;
        d.scene = SceneManager.GetActiveScene().name;
        d.benchPosition = transform.position;
        d.hasBench = true;
        SaveSystem.Save();
    }

    void OnTriggerEnter2D(Collider2D other)
    {
        if (!other.CompareTag("Player")) return;
        playerInRange = other.GetComponentInParent<PlayerHealth>();
        if (prompt) prompt.SetActive(true);
    }

    void OnTriggerExit2D(Collider2D other)
    {
        if (!other.CompareTag("Player")) return;
        playerInRange = null;
        if (prompt) prompt.SetActive(false);
    }
}
