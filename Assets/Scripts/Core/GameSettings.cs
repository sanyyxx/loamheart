using UnityEngine;

/// <summary>
/// Настройки игрока, которые не относятся к звуку (громкость хранит AudioManager).
/// Хранятся в PlayerPrefs, читаются отовсюду: GameSettings.ScreenShake, GameSettings.RichParticles.
/// </summary>
public static class GameSettings
{
    const string ShakeKey = "opt_shake";
    const string ParticlesKey = "opt_particles";

    /// <summary>Тряска камеры при ударах (CameraFollow.Shake ничего не делает, если выключено).</summary>
    public static bool ScreenShake
    {
        get => PlayerPrefs.GetInt(ShakeKey, 1) == 1;
        set { PlayerPrefs.SetInt(ShakeKey, value ? 1 : 0); PlayerPrefs.Save(); }
    }

    /// <summary>Много частиц (иначе Vfx.Burst выпускает примерно 40 %).</summary>
    public static bool RichParticles
    {
        get => PlayerPrefs.GetInt(ParticlesKey, 1) == 1;
        set { PlayerPrefs.SetInt(ParticlesKey, value ? 1 : 0); PlayerPrefs.Save(); }
    }
}
