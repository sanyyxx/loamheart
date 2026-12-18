using UnityEngine;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Применяет ZoneStyle к комнате: цвет фона, общий 2D-свет, пыль.
/// При входе в новую зону показывает её название (как титр).
/// Положите по одному на каждую комнату.
/// </summary>
public class ZoneAtmosphere : MonoBehaviour
{
    [SerializeField] ZoneStyle style;

    static string lastZone; // чтобы название не показывалось при каждом переходе внутри зоны

    /// <summary>Забыть текущую зону (при выходе в меню) — название покажется снова.</summary>
    public static void ResetZone() => lastZone = null;

    void Start()
    {
        if (!style) return;

        var cam = Camera.main;
        if (cam)
        {
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = style.background;
            if (cam.TryGetComponent(out AmbientDust dust)) dust.SetStyle(style.dustColor, style.dustRate);
        }

        foreach (var light in FindObjectsByType<Light2D>(FindObjectsSortMode.None))
        {
            if (light.lightType != Light2D.LightType.Global) continue;
            light.color = style.ambientLight;
            light.intensity = style.ambientIntensity;
        }

        // Музыка и фон зоны. Если трек тот же — он продолжает играть без перезапуска
        AudioManager.SetZoneMusic(style.music, style.ambience);

        if (lastZone != style.zoneName)
        {
            lastZone = style.zoneName;
            GameEvents.ZoneEntered(style.zoneName, style.subtitle);
        }
    }
}
