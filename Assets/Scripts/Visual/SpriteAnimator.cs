using UnityEngine;

/// <summary>
/// Простой проигрыватель покадровых клипов (без Animator Controller).
/// Идёт по Time.deltaTime, поэтому при HitStop (timeScale = 0) кадр замирает — удар ощущается «тяжёлым».
/// </summary>
[RequireComponent(typeof(SpriteRenderer))]
public class SpriteAnimator : MonoBehaviour
{
    [SerializeField] SpriteClip startClip;
    [Tooltip("Множитель скорости всех клипов")]
    public float speed = 1;

    SpriteRenderer sr;
    float time;

    public SpriteClip Current { get; private set; }
    /// <summary>Неповторяющийся клип доигран до конца.</summary>
    public bool IsDone => Current && !Current.loop && time >= Current.Duration;
    public float Time01 => Current && Current.Duration > 0 ? Mathf.Clamp01(time / Current.Duration) : 0;
    public float Elapsed => time;

    void Awake()
    {
        sr = GetComponent<SpriteRenderer>();
        if (startClip) Play(startClip);
    }

    /// <summary>Запустить клип. Если он уже играет — продолжить (restart = true начнёт заново).</summary>
    public void Play(SpriteClip clip, bool restart = false, float startTime = 0)
    {
        if (!clip || clip.frames == null || clip.frames.Length == 0) return;
        if (clip == Current && !restart) return;
        Current = clip;
        time = startTime;
        Apply();
    }

    void Update()
    {
        if (!Current) return;
        time += Time.deltaTime * speed;
        Apply();
    }

    void Apply()
    {
        int n = Current.frames.Length;
        int i = Mathf.FloorToInt(time * Current.fps);
        i = Current.loop ? i % n : Mathf.Min(i, n - 1);
        sr.sprite = Current.frames[i];
    }
}
