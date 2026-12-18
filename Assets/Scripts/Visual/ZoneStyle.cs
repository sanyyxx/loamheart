using UnityEngine;

/// <summary>
/// Настроение зоны: цвета, свет, пыль, название. Одна зона = несколько комнат с одним ZoneStyle.
/// Создать: ПКМ в Project → Create → Igra → Zone Style.
/// Готовые палитры — в STYLE.md.
/// </summary>
[CreateAssetMenu(menuName = "Igra/Zone Style", fileName = "NewZoneStyle")]
public class ZoneStyle : ScriptableObject
{
    [Header("Название (показывается при первом входе в зону)")]
    public string zoneName = "Тихие Корни";
    public string subtitle = "";

    [Header("Цвета")]
    [Tooltip("Цвет фона камеры — самый дальний, почти чёрный тон зоны")]
    public Color background = new(0.043f, 0.059f, 0.078f);
    [Tooltip("Цвет общего (Global) света 2D")]
    public Color ambientLight = new(0.55f, 0.65f, 0.8f);
    [Range(0f, 2f)] public float ambientIntensity = 0.45f;

    [Header("Пыль в воздухе")]
    public Color dustColor = new(0.75f, 0.9f, 1f, 0.55f);
    public float dustRate = 10f;

    [Header("Звук (на будущее)")]
    public AudioClip music;
    public AudioClip ambience;
}
