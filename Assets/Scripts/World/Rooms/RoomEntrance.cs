using UnityEngine;

/// <summary>Как игрок появляется у входа.</summary>
public enum EnterDirection
{
    WalkRight,   // вошёл через левый край комнаты, идёт вправо
    WalkLeft,    // вошёл через правый край, идёт влево
    JumpUp,      // вылетает снизу вверх (переход из нижней комнаты)
    FallDown     // падает сверху (переход из верхней комнаты)
}

/// <summary>
/// Точка появления игрока в комнате. Её id указывают в RoomTransition другой комнаты.
/// Ставьте точку на 1.5–2 клетки ВНУТРЬ комнаты от триггера выхода,
/// иначе игрок сразу же уйдёт обратно.
/// </summary>
public class RoomEntrance : MonoBehaviour
{
    [Tooltip("Уникальное имя входа в этой сцене, например: left, right, top, bottom, door1")]
    [SerializeField] string id = "left";
    [SerializeField] EnterDirection direction = EnterDirection.WalkRight;

    [Tooltip("Сколько секунд персонаж сам идёт после появления")]
    [SerializeField] float autoWalkTime = 0.25f;
    [Tooltip("Скорость вверх для JumpUp")]
    [SerializeField] float jumpUpVelocity = 18f;

    public string Id => id;
    public EnterDirection Direction => direction;
    public float AutoWalkTime => autoWalkTime;
    public float JumpUpVelocity => jumpUpVelocity;

    public static RoomEntrance Find(string entranceId)
    {
        foreach (var e in FindObjectsByType<RoomEntrance>(FindObjectsSortMode.None))
            if (e.id == entranceId) return e;
        return null;
    }

    void OnDrawGizmos()
    {
        Gizmos.color = Color.cyan;
        Gizmos.DrawWireSphere(transform.position, 0.4f);
        Vector3 arrow = direction switch
        {
            EnterDirection.WalkRight => Vector3.right,
            EnterDirection.WalkLeft => Vector3.left,
            EnterDirection.JumpUp => Vector3.up,
            _ => Vector3.down
        };
        Gizmos.DrawLine(transform.position, transform.position + arrow);
    }
}
