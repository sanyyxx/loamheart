using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// HUD: сосуд души (бирюзовый — энергия для лечения) и ряд красных сердец здоровья.
/// Подписывается на GameEvents — пример паттерна Observer.
///
/// Сердце: при потере вспыхивает, дрожит и трескается; при лечении «прорастает» из маленького.
/// Сосуд: заливка плавно догоняет значение; когда хватает энергии на лечение, она мягко пульсирует.
/// Спрайты — Assets/Art/UI (heart_full, heart_empty, vessel_*). Собрать HUD целиком: Tools → Корни → Интерфейс.
/// </summary>
public class HealthUI : MonoBehaviour
{
    [Header("Сердца здоровья")]
    [SerializeField] Image maskPrefab;          // Image одного сердца
    [SerializeField] Transform masksParent;     // объект с Horizontal Layout Group
    [SerializeField] Sprite fullSprite;
    [SerializeField] Sprite emptySprite;
    [Tooltip("Если спрайтов нет — пустое сердце просто затемняется этим цветом")]
    [SerializeField] Color emptyColor = new(1, 1, 1, 0.35f);

    [Header("Сосуд души")]
    [Tooltip("Image, Image Type = Filled, Fill Method = Vertical, Fill Origin = Bottom")]
    [SerializeField] Image energyFill;
    [Tooltip("Доля высоты спрайта, где начинается и кончается стекло сосуда (у vessel_fill круг занимает 0.207…0.727)")]
    [SerializeField, Range(0, 1)] float fillBottom = 0.207f;
    [SerializeField, Range(0, 1)] float fillTop = 0.727f;
    [SerializeField] float fillSpeed = 3f;
    [Tooltip("Сколько энергии стоит лечение (как healCost в PlayerHealth) — с этого порога сосуд пульсирует")]
    [SerializeField] int healCost = 33;
    [Tooltip("Мягкое свечение поверх сосуда (спрайт glow): его прозрачность пульсирует, когда можно лечиться")]
    [SerializeField] Image readyGlow;

    readonly List<Image> masks = new();
    readonly List<bool> shownFull = new();
    float energyTarget, energyShown;
    bool canHeal;
    int health, maxHealth;

    void OnEnable()
    {
        GameEvents.OnHealthChanged += UpdateHealth;
        GameEvents.OnEnergyChanged += UpdateEnergy;
    }

    void OnDisable()
    {
        GameEvents.OnHealthChanged -= UpdateHealth;
        GameEvents.OnEnergyChanged -= UpdateEnergy;
    }

    void UpdateHealth(int cur, int max)
    {
        health = cur; maxHealth = max;
        while (masks.Count < max)
        {
            masks.Add(Instantiate(maskPrefab, masksParent));
            shownFull.Add(true);
        }
        for (int i = 0; i < masks.Count; i++)
        {
            var m = masks[i];
            m.gameObject.SetActive(i < max);
            bool full = i < cur;
            if (fullSprite && emptySprite)
            {
                m.sprite = full ? fullSprite : emptySprite;
                m.color = Color.white;
            }
            else m.color = full ? Color.white : emptyColor;

            if (full != shownFull[i] && m.isActiveAndEnabled)
                StartCoroutine(full ? Grow(m.rectTransform) : Crack(m));
            shownFull[i] = full;
        }
    }

    void UpdateEnergy(int cur, int max)
    {
        energyTarget = max > 0 ? (float)cur / max : 0;
        canHeal = cur >= healCost;
    }

    void Update()
    {
        if (!energyFill) return;
        energyShown = Mathf.MoveTowards(energyShown, energyTarget, fillSpeed * Time.unscaledDeltaTime);
        energyFill.fillAmount = Mathf.Lerp(fillBottom, fillTop, energyShown);
        // пульс: можно лечиться и есть что лечить
        if (readyGlow)
        {
            bool pulse = canHeal && health < maxHealth;
            var c = readyGlow.color;
            float target = pulse ? 0.25f + 0.35f * (0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 4f)) : 0f;
            c.a = Mathf.MoveTowards(c.a, target, 3f * Time.unscaledDeltaTime);
            readyGlow.color = c;
        }
    }

    // потеря: вспышка, дрожь, затухание
    IEnumerator Crack(Image img)
    {
        var rt = img.rectTransform;
        Vector2 home = rt.anchoredPosition;
        for (float t = 0; t < 0.45f; t += Time.unscaledDeltaTime)
        {
            float k = 1f - t / 0.45f;
            rt.localScale = Vector3.one * (1f + 0.3f * k * k);
            rt.anchoredPosition = home + new Vector2(Mathf.Sin(t * 70f) * 6f * k, 0);
            rt.localRotation = Quaternion.Euler(0, 0, Mathf.Sin(t * 55f) * 8f * k);
            img.color = Color.Lerp(fullSprite && emptySprite ? Color.white : emptyColor, new Color(1f, 0.82f, 0.78f), k);
            yield return null;
        }
        rt.localScale = Vector3.one; rt.anchoredPosition = home; rt.localRotation = Quaternion.identity;
        img.color = fullSprite && emptySprite ? Color.white : emptyColor;
    }

    // лечение: сердце вырастает с перелётом
    IEnumerator Grow(RectTransform rt)
    {
        for (float t = 0; t < 0.4f; t += Time.unscaledDeltaTime)
        {
            float x = t / 0.4f;
            float back = 1f + 2.2f * Mathf.Pow(x - 1f, 3) + 1.2f * Mathf.Pow(x - 1f, 2); // easeOutBack
            rt.localScale = Vector3.one * Mathf.LerpUnclamped(0.2f, 1f, back);
            yield return null;
        }
        rt.localScale = Vector3.one;
    }
}
