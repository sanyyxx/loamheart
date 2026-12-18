using UnityEngine;
using UnityEngine.EventSystems;

/// <summary>
/// Пауза по Esc: останавливает время, приглушает звук, показывает панель
/// «Продолжить / Настройки / В главное меню». Esc в настройках возвращает к паузе, ещё раз — в игру.
/// Кнопки панели: Resume(), OpenSettings(), CloseSettings(), QuitToMenu().
/// Собирается вместе с HUD: Tools → Корни → Интерфейс → HUD и пауза (префаб).
/// </summary>
public class PauseMenu : MonoBehaviour
{
    [SerializeField] GameObject panel;
    [SerializeField] GameObject firstSelected;
    [SerializeField] GameObject settingsPanel;
    [SerializeField] GameObject settingsFirst;
    [SerializeField] string menuScene = "MainMenu";
    [SerializeField] SoundEvent openSound;
    [SerializeField] SoundEvent closeSound;

    public static bool IsPaused { get; private set; }

    void Start()
    {
        // без EventSystem кнопки не нажимаются, а стрелки не выбирают пункты
        if (!EventSystem.current && !FindAnyObjectByType<EventSystem>())
            new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));
        if (panel) panel.SetActive(false);
        if (settingsPanel) settingsPanel.SetActive(false);
    }

    void Update()
    {
        if (!GameInput.Down(GameAction.Pause) || GameManager.Instance.IsTransitioning) return;
        if (!IsPaused) Pause();
        else if (settingsPanel && settingsPanel.activeSelf) CloseSettings();
        else Resume();
    }

    public void Pause()
    {
        IsPaused = true;
        if (panel) panel.SetActive(true);
        if (settingsPanel) settingsPanel.SetActive(false);
        Time.timeScale = 0f;
        AudioManager.SetMuffled(true);
        AudioManager.Play(openSound);
        Select(firstSelected);
    }

    public void Resume()
    {
        IsPaused = false;
        if (panel) panel.SetActive(false);
        if (settingsPanel) settingsPanel.SetActive(false);
        Time.timeScale = 1f;
        AudioManager.SetMuffled(false);
        AudioManager.Play(closeSound);
        if (EventSystem.current) EventSystem.current.SetSelectedGameObject(null);
    }

    public void OpenSettings()
    {
        if (!settingsPanel) return;
        if (panel) panel.SetActive(false);
        settingsPanel.SetActive(true);
        Select(settingsFirst);
    }

    public void CloseSettings()
    {
        if (settingsPanel) settingsPanel.SetActive(false);
        if (panel) panel.SetActive(true);
        Select(firstSelected);
    }

    public void QuitToMenu()
    {
        IsPaused = false;
        if (panel) panel.SetActive(false);
        if (settingsPanel) settingsPanel.SetActive(false);
        AudioManager.SetMuffled(false);
        GameManager.Instance.QuitToMenu(menuScene);
    }

    void OnDestroy()
    {
        // Сцена выгрузилась во время паузы — не оставляем игру замороженной
        if (IsPaused)
        {
            IsPaused = false;
            Time.timeScale = 1f;
            AudioManager.SetMuffled(false);
        }
    }

    static void Select(GameObject go)
    {
        if (!go || !EventSystem.current) return;
        EventSystem.current.SetSelectedGameObject(null);
        EventSystem.current.SetSelectedGameObject(go);
    }
}
