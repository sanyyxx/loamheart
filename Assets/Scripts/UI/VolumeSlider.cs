using UnityEngine;
using UnityEngine.UI;

/// <summary>Ползунок громкости (в паузе или настройках). Значение сохраняется.</summary>
[RequireComponent(typeof(Slider))]
public class VolumeSlider : MonoBehaviour
{
    [SerializeField] VolumeChannel channel = VolumeChannel.Master;

    void Start()
    {
        var slider = GetComponent<Slider>();
        slider.minValue = 0f;
        slider.maxValue = 1f;
        slider.SetValueWithoutNotify(AudioManager.GetVolume(channel));
        slider.onValueChanged.AddListener(v => AudioManager.SetVolume(channel, v));
    }
}
