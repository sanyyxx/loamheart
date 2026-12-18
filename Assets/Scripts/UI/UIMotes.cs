using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Светящиеся споры, медленно всплывающие по экрану меню (то же, что AmbientDust в игре, но в UI).
/// Создаёт count маленьких Image с мягким спрайтом glow; часть — тёплые.
/// При «мало частиц» в настройках показывает треть.
/// </summary>
[RequireComponent(typeof(RectTransform))]
public class UIMotes : MonoBehaviour
{
    [SerializeField] Sprite sprite;
    [SerializeField] int count = 90;
    [SerializeField] Color cold = new(0.21f, 0.94f, 1f);
    [SerializeField] Color warm = new(1f, 0.75f, 0.35f);
    [SerializeField, Range(0, 1)] float warmShare = 0.14f;
    [SerializeField] Vector2 sizeRange = new(4, 16);
    [SerializeField] Vector2 speedRange = new(14, 40);

    struct Mote { public RectTransform rt; public Image img; public float speed, phase, depth; public Color color; }
    Mote[] motes;
    RectTransform area;

    void Start()
    {
        area = (RectTransform)transform;
        int n = GameSettings.RichParticles ? count : count / 3;
        motes = new Mote[n];
        for (int i = 0; i < n; i++)
        {
            var go = new GameObject("Mote", typeof(RectTransform), typeof(Image));
            go.transform.SetParent(transform, false);
            var m = new Mote { rt = (RectTransform)go.transform, img = go.GetComponent<Image>() };
            m.img.sprite = sprite;
            m.img.raycastTarget = false;
            m.color = Random.value < warmShare ? warm : cold;
            Respawn(ref m, true);
            motes[i] = m;
        }
    }

    void Respawn(ref Mote m, bool anywhere)
    {
        var r = area.rect;
        float s = Random.Range(sizeRange.x, sizeRange.y);
        m.rt.sizeDelta = new Vector2(s, s);
        m.speed = Random.Range(speedRange.x, speedRange.y);
        m.phase = Random.Range(0f, 6.28f);
        m.depth = Random.Range(0.3f, 1.4f);
        m.rt.anchoredPosition = new Vector2(Random.Range(r.xMin, r.xMax), anywhere ? Random.Range(r.yMin, r.yMax) : r.yMin - 20);
    }

    void Update()
    {
        if (motes == null) return;
        var r = area.rect;
        float dt = Time.unscaledDeltaTime, t = Time.unscaledTime;
        for (int i = 0; i < motes.Length; i++)
        {
            ref var m = ref motes[i];
            var p = m.rt.anchoredPosition;
            p.y += m.speed * dt;
            p.x += Mathf.Sin(t * 0.6f + m.phase) * 12f * dt;
            m.rt.anchoredPosition = p;
            if (p.y > r.yMax + 20) Respawn(ref m, false);
            var c = m.color;
            float s = Mathf.Sin(t * 1.1f + m.phase);
            c.a = (0.2f + 0.55f * s * s) * Mathf.Min(1f, m.depth);
            m.img.color = c;
        }
    }
}
