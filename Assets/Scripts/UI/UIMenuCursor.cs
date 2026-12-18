using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// Курсор меню: два корешка-завитка по бокам выбранного пункта. При смене пункта они
/// перескакивают к нему и «прорастают» заново (кадры Assets/Art/UI/cursor).
///
/// Работает с любым пунктом, у которого есть UIMenuItem: стрелки, геймпад и мышь — одно и то же выделение.
/// Если выделение потерялось (клик мимо), первое же нажатие стрелки возвращает его на прежний пункт.
/// </summary>
public class UIMenuCursor : MonoBehaviour
{
    [Tooltip("Левый завиток (Image + UIImageFrames, loop выключен). Правый — его зеркальная копия")]
    [SerializeField] RectTransform left;
    [SerializeField] RectTransform right;
    [Tooltip("Насколько завиток заходит на поле кнопки (px)")]
    [SerializeField] float overlap = 22f;

    GameObject current, last;

    void Update()
    {
        var es = EventSystem.current;
        if (!es) return;
        var sel = es.currentSelectedGameObject;

        // клик мимо снял выделение — вернуть его по первому нажатию стрелки
        if (!sel && last && last.activeInHierarchy && (Input.GetAxisRaw("Vertical") != 0 || Input.GetAxisRaw("Horizontal") != 0))
        {
            es.SetSelectedGameObject(last);
            sel = last;
        }

        var item = sel && sel.activeInHierarchy ? sel.GetComponent<UIMenuItem>() : null;
        if (!item)
        {
            if (current) Show(false);
            current = null;
            return;
        }
        if (sel == current) return;
        current = last = sel;
        Attach(left, item.Anchor, true);
        Attach(right, item.Anchor, false);
        Show(true);
    }

    void Attach(RectTransform cursor, RectTransform item, bool isLeft)
    {
        if (!cursor) return;
        cursor.SetParent(item, false);
        // курсор не должен участвовать в раскладке кнопки
        if (!cursor.TryGetComponent(out LayoutElement le)) le = cursor.gameObject.AddComponent<LayoutElement>();
        le.ignoreLayout = true;
        cursor.anchorMin = cursor.anchorMax = new Vector2(isLeft ? 0 : 1, 0.5f);
        cursor.pivot = new Vector2(1, 0.5f);
        cursor.anchoredPosition = new Vector2(isLeft ? overlap : -overlap, 0);
        cursor.localScale = new Vector3(isLeft ? 1 : -1, 1, 1); // правый — зеркало: pivot (1, .5) после отражения смотрит наружу
        if (cursor.TryGetComponent(out UIImageFrames frames)) frames.Play();
    }

    void Show(bool on)
    {
        if (left) left.gameObject.SetActive(on);
        if (right) right.gameObject.SetActive(on);
    }
}
