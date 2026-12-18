using System.Collections;
using TMPro;
using UnityEngine;

/// <summary>
/// Название зоны крупно по центру экрана при входе: плавно появляется и исчезает.
/// Объект с CanvasGroup, внутри два текста (TextMeshPro).
/// </summary>
[RequireComponent(typeof(CanvasGroup))]
public class ZoneTitleUI : MonoBehaviour
{
    [SerializeField] TMP_Text title;
    [SerializeField] TMP_Text subtitle;
    [SerializeField] float delay = 0.6f;
    [SerializeField] float fadeTime = 1.2f;
    [SerializeField] float holdTime = 2.2f;

    CanvasGroup group;
    Coroutine running;

    void Awake()
    {
        group = GetComponent<CanvasGroup>();
        group.alpha = 0;
    }

    void OnEnable() => GameEvents.OnZoneEntered += Show;
    void OnDisable() => GameEvents.OnZoneEntered -= Show;

    void Show(string zoneName, string sub)
    {
        if (title) title.text = zoneName;
        if (subtitle) subtitle.text = sub;
        if (running != null) StopCoroutine(running);
        running = StartCoroutine(Play());
    }

    IEnumerator Play()
    {
        group.alpha = 0;
        yield return new WaitForSecondsRealtime(delay);
        yield return Fade(0, 1);
        yield return new WaitForSecondsRealtime(holdTime);
        yield return Fade(1, 0);
    }

    IEnumerator Fade(float from, float to)
    {
        for (float t = 0; t < fadeTime; t += Time.unscaledDeltaTime)
        {
            group.alpha = Mathf.SmoothStep(from, to, t / fadeTime);
            yield return null;
        }
        group.alpha = to;
    }
}
