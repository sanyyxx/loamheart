using UnityEngine;

/// <summary>
/// Выход из комнаты: игрок касается триггера → загружается другая сцена,
/// и игрок появляется у входа с указанным id.
/// Нужен Collider2D с Is Trigger, обычно узкая полоса на краю комнаты.
/// </summary>
[RequireComponent(typeof(Collider2D))]
public class RoomTransition : MonoBehaviour
{
    [Tooltip("Имя сцены, куда ведёт выход (сцена должна быть в File → Build Profiles → Scene List)")]
    [SerializeField] string targetScene;
    [Tooltip("Id входа (RoomEntrance) в той сцене")]
    [SerializeField] string targetEntrance = "left";

    void Reset() => GetComponent<Collider2D>().isTrigger = true;

    void OnTriggerEnter2D(Collider2D other)
    {
        if (!other.CompareTag("Player")) return;
        if (string.IsNullOrEmpty(targetScene))
        {
            Debug.LogWarning($"{name}: не указана сцена назначения", this);
            return;
        }
        GameManager.Instance.GoToRoom(targetScene, targetEntrance);
    }

    void OnDrawGizmos()
    {
        var col = GetComponent<BoxCollider2D>();
        if (!col) return;
        Gizmos.color = new Color(1f, 0.5f, 0f, 0.35f);
        Gizmos.matrix = transform.localToWorldMatrix;
        Gizmos.DrawCube(col.offset, col.size);
    }
}
