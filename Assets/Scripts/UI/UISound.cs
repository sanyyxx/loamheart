using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>Звуки кнопки: наведение (мышью или стрелками) и нажатие. Повесьте на Button.</summary>
public class UISound : MonoBehaviour, IPointerEnterHandler, ISelectHandler
{
    [SerializeField] SoundEvent hover;
    [SerializeField] SoundEvent click;

    void Start()
    {
        if (TryGetComponent(out Button button))
            button.onClick.AddListener(() => AudioManager.Play(click));
    }

    public void OnPointerEnter(PointerEventData _) => PlayHover();
    public void OnSelect(BaseEventData _) => PlayHover();

    void PlayHover()
    {
        if (TryGetComponent(out Selectable s) && !s.interactable) return;
        AudioManager.Play(hover);
    }
}
