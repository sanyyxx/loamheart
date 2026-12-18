using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// Пункт настроек-переключатель: «Тряска экрана  вкл». Enter / клик / стрелки влево-вправо меняют значение.
/// Повесьте на Button; valueLabel — отдельный TMP-текст справа от названия.
/// </summary>
[RequireComponent(typeof(Button))]
public class SettingToggle : MonoBehaviour, IMoveHandler
{
    public enum Setting { ScreenShake, Particles }

    [SerializeField] Setting setting;
    [SerializeField] TMP_Text valueLabel;
    [SerializeField] SoundEvent changeSound;

    void Start()
    {
        GetComponent<Button>().onClick.AddListener(Toggle);
        Refresh();
    }

    public void OnMove(AxisEventData e)
    {
        if (e.moveDir == MoveDirection.Left || e.moveDir == MoveDirection.Right) Toggle();
    }

    void Toggle()
    {
        switch (setting)
        {
            case Setting.ScreenShake:
                GameSettings.ScreenShake = !GameSettings.ScreenShake;
                if (GameSettings.ScreenShake) CameraFollow.Shake(0.15f, 0.2f); // сразу показать, что это
                break;
            case Setting.Particles:
                GameSettings.RichParticles = !GameSettings.RichParticles;
                break;
        }
        AudioManager.Play(changeSound);
        Refresh();
    }

    void Refresh()
    {
        if (!valueLabel) return;
        valueLabel.text = setting switch
        {
            Setting.ScreenShake => GameSettings.ScreenShake ? "вкл" : "выкл",
            _ => GameSettings.RichParticles ? "много" : "мало",
        };
    }
}
