using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Покадровая анимация для UI Image (курсор меню, герой на титульном экране).
/// Идёт по реальному времени, поэтому работает и в паузе (Time.timeScale = 0).
/// </summary>
[RequireComponent(typeof(Image))]
public class UIImageFrames : MonoBehaviour
{
    public Sprite[] frames;
    public float fps = 12f;
    public bool loop = true;
    public bool playOnEnable = true;

    Image image;
    float time;
    bool playing;

    void Awake() => image = GetComponent<Image>();

    void OnEnable()
    {
        if (playOnEnable) Play();
    }

    /// <summary>С начала.</summary>
    public void Play()
    {
        time = 0;
        playing = true;
        Apply();
    }

    void Update()
    {
        if (!playing || frames == null || frames.Length == 0) return;
        time += Time.unscaledDeltaTime;
        Apply();
    }

    void Apply()
    {
        if (!image || frames == null || frames.Length == 0) return;
        int i = Mathf.FloorToInt(time * fps);
        if (loop) i %= frames.Length;
        else if (i >= frames.Length) { i = frames.Length - 1; playing = false; }
        if (image.sprite != frames[i]) image.sprite = frames[i];
    }
}
