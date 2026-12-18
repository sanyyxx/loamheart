using UnityEngine;

/// <summary>
/// Живой фон титульного экрана: слои сдвигаются за мышью (дальние меньше, ближние больше)
/// и медленно «дышат», будто камера чуть покачивается. Слои должны быть больше экрана с запасом
/// не меньше strength по краям (UIBuilder делает запас 5 %).
/// </summary>
public class UIParallax : MonoBehaviour
{
    [System.Serializable]
    public class Layer
    {
        public RectTransform rect;
        [Tooltip("Сдвиг в пикселях холста при мыши у края экрана")]
        public float strength = 20f;
        [HideInInspector] public Vector2 home;
    }

    [SerializeField] Layer[] layers;
    [SerializeField] float smooth = 2.5f;
    [Tooltip("Амплитуда «дыхания» как доля strength")]
    [SerializeField] float breathe = 0.2f;

    Vector2 pointer;

    void Start()
    {
        foreach (var l in layers) if (l.rect) l.home = l.rect.anchoredPosition;
    }

    void Update()
    {
        Vector2 m = Input.mousePosition;
        var target = new Vector2(m.x / Mathf.Max(1, Screen.width) * 2f - 1f, m.y / Mathf.Max(1, Screen.height) * 2f - 1f);
        target = Vector2.ClampMagnitude(target, 1.4f);
        pointer = Vector2.Lerp(pointer, target, Mathf.Min(1f, smooth * Time.unscaledDeltaTime));
        float t = Time.unscaledTime;
        var drift = new Vector2(Mathf.Sin(t * 0.17f), Mathf.Cos(t * 0.13f) * 0.6f) * breathe;
        foreach (var l in layers)
        {
            if (!l.rect) continue;
            l.rect.anchoredPosition = l.home + (-pointer * new Vector2(1f, 0.5f) + drift) * l.strength;
        }
    }
}
