using System;
using UnityEngine;
using Random = UnityEngine.Random;

/// <summary>
/// Один игровой звук (например, "взмах клинка") с несколькими вариантами записей.
/// При каждом воспроизведении выбирается случайный вариант (не тот же подряд)
/// и случайная высота тона — так звук не надоедает.
/// Создать: ПКМ в Project → Create → Igra → Sound Event.
/// </summary>
[CreateAssetMenu(menuName = "Igra/Sound Event", fileName = "NewSound")]
public class SoundEvent : ScriptableObject
{
    [Tooltip("Варианты одного звука. Чем больше (3–5), тем живее")]
    public AudioClip[] clips;
    [Range(0f, 1f)] public float volume = 0.8f;
    [Tooltip("Случайная высота тона: от x до y (1 = без изменений)")]
    public Vector2 pitch = new(0.94f, 1.06f);
    [Tooltip("Не чаще, чем раз в столько секунд (чтобы 5 попаданий в один кадр не оглушали)")]
    public float minInterval = 0.03f;

    [NonSerialized] int lastIndex = -1;
    [NonSerialized] float lastTime = -999f;

    public AudioClip PickClip()
    {
        if (clips == null || clips.Length == 0) return null;
        if (clips.Length == 1) return clips[0];

        int i;
        do i = Random.Range(0, clips.Length); while (i == lastIndex);
        lastIndex = i;
        return clips[i];
    }

    public bool ReadyToPlay()
    {
        float now = Time.unscaledTime;
        if (now >= lastTime && now - lastTime < minInterval) return false;
        lastTime = now;
        return true;
    }

    public float RandomPitch() => Random.Range(pitch.x, pitch.y);
}
