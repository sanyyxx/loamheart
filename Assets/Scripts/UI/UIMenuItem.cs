using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// Пункт меню: наведение мышью выбирает его так же, как стрелки, — тогда курсор-завиток
/// (UIMenuCursor) один и тот же для мыши и клавиатуры. Повесьте на Button рядом с UISound.
/// </summary>
[RequireComponent(typeof(Selectable))]
public class UIMenuItem : MonoBehaviour, IPointerEnterHandler
{
    [Tooltip("Около чего рисовать курсор. Пусто — около самого пункта. Для ползунка громкости — вся строка с подписью")]
    public RectTransform cursorAnchor;

    public RectTransform Anchor => cursorAnchor ? cursorAnchor : (RectTransform)transform;

    public void OnPointerEnter(PointerEventData _)
    {
        var s = GetComponent<Selectable>();
        if (s.IsInteractable() && EventSystem.current)
            EventSystem.current.SetSelectedGameObject(gameObject);
    }
}
