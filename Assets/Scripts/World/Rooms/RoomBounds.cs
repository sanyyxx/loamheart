using UnityEngine;

/// <summary>
/// Границы комнаты для камеры: камера не показывает ничего за ними.
/// Одна на сцену. Размер настраивается в инспекторе, видно оранжевой рамкой.
/// </summary>
public class RoomBounds : MonoBehaviour
{
    [SerializeField] Vector2 size = new(32f, 18f);
    [Tooltip("Это границы арены босса, а не всей комнаты (включаются только на время боя)")]
    [SerializeField] bool isArena;

    public Bounds Bounds => new(transform.position, size);
    public bool IsArena => isArena;

    /// <summary>Границы комнаты (не арены) в текущей сцене.</summary>
    public static RoomBounds FindRoomBounds()
    {
        foreach (var b in FindObjectsByType<RoomBounds>(FindObjectsSortMode.None))
            if (!b.isArena) return b;
        return null;
    }

    void OnDrawGizmos()
    {
        Gizmos.color = isArena ? new Color(1f, 0.2f, 0.2f) : new Color(1f, 0.6f, 0f);
        Gizmos.DrawWireCube(transform.position, size);
    }
}
