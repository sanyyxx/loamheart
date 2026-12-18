using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Сердцебиение света: двойной толчок (тук-тук) и пауза. На титульном экране — свечение Сердца Корней.
/// Меняет прозрачность Image и чуть масштаб.
/// </summary>
[RequireComponent(typeof(Graphic))]
public class UIPulse : MonoBehaviour
{
    [SerializeField] float period = 3.4f;
    [SerializeField] Vector2 alpha = new(0.55f, 1f);
    [SerializeField] Vector2 scale = new(0.9f, 1.04f);

    Graphic g;

    void Awake() => g = GetComponent<Graphic>();

    void Update()
    {
        float x = Time.unscaledTime % period / period;
        // два пика: на 12 % и 36 % периода, между ними и после — спад
        float k = Mathf.Max(Peak(x, 0.12f, 0.09f), 0.8f * Peak(x, 0.36f, 0.1f));
        var c = g.color;
        c.a = Mathf.Lerp(alpha.x, alpha.y, k);
        g.color = c;
        transform.localScale = Vector3.one * Mathf.Lerp(scale.x, scale.y, k);
    }

    static float Peak(float x, float at, float width)
    {
        float d = (x - at) / width;
        return Mathf.Exp(-d * d);
    }
}
