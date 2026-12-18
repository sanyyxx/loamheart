using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Полоска здоровья босса внизу экрана. Появляется при начале боя, скрывается после.
/// Вторая "отстающая" полоска плавно догоняет основную — видно, сколько сняли последним ударом.
/// </summary>
public class BossHealthBar : MonoBehaviour
{
    [Tooltip("Корневой объект полоски (его прячем/показываем). Не тот же, на котором этот скрипт!")]
    [SerializeField] GameObject root;
    [SerializeField] TMP_Text nameLabel;
    [Tooltip("Image, Image Type = Filled, Fill Method = Horizontal")]
    [SerializeField] Image fill;
    [Tooltip("Такая же Image под основной, другого цвета (необязательно)")]
    [SerializeField] Image lagFill;
    [SerializeField] float lagSpeed = 0.6f;

    float target = 1f;

    void Awake()
    {
        if (root) root.SetActive(false);
    }

    void OnEnable()
    {
        GameEvents.OnBossFightStarted += Show;
        GameEvents.OnBossHealthChanged += SetHealth;
        GameEvents.OnBossDefeated += Hide;
        GameEvents.OnPlayerDied += HideOnDeath;
    }

    void OnDisable()
    {
        GameEvents.OnBossFightStarted -= Show;
        GameEvents.OnBossHealthChanged -= SetHealth;
        GameEvents.OnBossDefeated -= Hide;
        GameEvents.OnPlayerDied -= HideOnDeath;
    }

    void Update()
    {
        if (lagFill && lagFill.fillAmount > target)
            lagFill.fillAmount = Mathf.MoveTowards(lagFill.fillAmount, target, lagSpeed * Time.unscaledDeltaTime);
    }

    void Show(string bossName, int cur, int max)
    {
        if (root) root.SetActive(true);
        if (nameLabel) nameLabel.text = bossName;
        SetHealth(cur, max);
        if (lagFill) lagFill.fillAmount = target;
    }

    void SetHealth(int cur, int max)
    {
        target = max > 0 ? (float)cur / max : 0;
        if (fill) fill.fillAmount = target;
    }

    void Hide(string _) { if (root) root.SetActive(false); }
    void HideOnDeath() { if (root) root.SetActive(false); }
}
