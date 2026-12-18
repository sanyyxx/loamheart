using UnityEngine;

/// <summary>
/// Слой параллакса. Повесьте на объект-родитель, внутри — спрайты слоя.
///
///   Depth  1.0  — "на бесконечности", движется вместе с камерой (небо, дальний свет)
///   Depth  0.7  — дальний фон (силуэты колонн, корней)
///   Depth  0.4  — средний фон
///   Depth  0.0  — игровой слой (сам уровень), параллакс не нужен
///   Depth -0.3  — передний план: тёмные силуэты перед игроком, движутся быстрее
///
/// Тон по глубине (атмосферная перспектива): чем дальше слой, тем он светлее,
/// холоднее и бледнее. Передний план — почти чёрный.
/// </summary>
[DefaultExecutionOrder(100)] // после камеры, иначе слои дрожат
public class ParallaxLayer : MonoBehaviour
{
    [SerializeField, Range(-1f, 1f)] float depth = 0.5f;
    [Tooltip("Вертикальный параллакс слабее горизонтального — так приятнее глазу")]
    [SerializeField, Range(0f, 1f)] float verticalScale = 0.5f;

    [Header("Тон слоя")]
    [SerializeField] bool applyTint = true;
    [Tooltip("Умножается на цвет всех спрайтов слоя")]
    [SerializeField] Color tint = new(0.55f, 0.62f, 0.75f, 1f);
    [Tooltip("Порядок отрисовки для всех спрайтов слоя (дальние — меньше)")]
    [SerializeField] bool overrideSorting = true;
    [SerializeField] int sortingOrder = -50;

    Vector3 startPosition;
    Transform cam;

    void Start()
    {
        startPosition = transform.position;
        if (Camera.main) cam = Camera.main.transform;

        foreach (var sr in GetComponentsInChildren<SpriteRenderer>())
        {
            if (applyTint) sr.color *= tint;
            if (overrideSorting) sr.sortingOrder = sortingOrder;
        }
    }

    void LateUpdate()
    {
        if (!cam) return;
        // Когда камера в точке старта слоя — слой стоит там, где его поставили в редакторе
        Vector3 d = cam.position - startPosition;
        transform.position = startPosition + new Vector3(d.x * depth, d.y * depth * verticalScale, 0);
    }
}
