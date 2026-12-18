using System.Collections;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Затемнение экрана для переходов. Создаёт свой Canvas сам — в сцену класть не нужно.
/// </summary>
public class ScreenFader : MonoBehaviour
{
    static ScreenFader instance;
    Image image;

    public static ScreenFader Instance
    {
        get
        {
            if (instance == null) Create();
            return instance;
        }
    }

    static void Create()
    {
        var go = new GameObject("ScreenFader");
        DontDestroyOnLoad(go);

        var canvas = go.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 1000; // поверх всего UI

        var imgGo = new GameObject("Black");
        imgGo.transform.SetParent(go.transform, false);
        var rt = imgGo.AddComponent<RectTransform>();
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = rt.offsetMax = Vector2.zero;

        instance = go.AddComponent<ScreenFader>();
        instance.image = imgGo.AddComponent<Image>();
        instance.image.color = new Color(0, 0, 0, 0);
        instance.image.raycastTarget = false;
    }

    public IEnumerator FadeOut(float duration) => Fade(1f, duration);
    public IEnumerator FadeIn(float duration) => Fade(0f, duration);

    IEnumerator Fade(float target, float duration)
    {
        float start = image.color.a;
        for (float t = 0; t < duration; t += Time.unscaledDeltaTime)
        {
            SetAlpha(Mathf.Lerp(start, target, t / duration));
            yield return null;
        }
        SetAlpha(target);
    }

    void SetAlpha(float a) => image.color = new Color(0, 0, 0, a);
}
