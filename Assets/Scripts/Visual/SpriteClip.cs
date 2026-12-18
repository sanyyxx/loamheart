using UnityEngine;

/// <summary>
/// Покадровый клип: список спрайтов + скорость. Создаётся автоматически меню
/// «Tools → Корни → Собрать клипы анимаций» из папок Assets/Art/Anim.
/// </summary>
[CreateAssetMenu(menuName = "Корни/Sprite Clip", fileName = "Clip")]
public class SpriteClip : ScriptableObject
{
    public Sprite[] frames;
    [Min(1)] public float fps = 24;
    public bool loop = true;

    public float Duration => frames == null || frames.Length == 0 ? 0 : frames.Length / fps;
}
