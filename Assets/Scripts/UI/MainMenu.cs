using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// Главное меню: Начать / Продолжить / Настройки / Об игре / Выход.
/// Собирается одной командой: Tools → Корни → Интерфейс → Главное меню (в открытую сцену).
/// Кнопки вызывают методы этого скрипта (Button → On Click). Esc или Backspace закрывает открытую панель.
/// Клавиатура и геймпад работают сразу: при старте выделен первый пункт.
/// </summary>
public class MainMenu : MonoBehaviour
{
    [Tooltip("Первая комната новой игры")]
    [SerializeField] string firstScene = "Room_01";
    [Tooltip("Кнопка 'Продолжить' — неактивна, если сохранения нет")]
    [SerializeField] Button continueButton;
    [Tooltip("Какой пункт выделить при открытии (обычно 'Начать')")]
    [SerializeField] GameObject firstSelected;
    [SerializeField] GameObject settingsPanel;
    [SerializeField] GameObject settingsFirst;
    [SerializeField] GameObject aboutPanel;
    [SerializeField] GameObject aboutFirst;
    [Tooltip("Затемнение и вход: логотип и пункты появляются по очереди")]
    [SerializeField] CanvasGroup logoGroup;
    [SerializeField] CanvasGroup itemsGroup;
    [SerializeField] AudioClip menuMusic;
    [SerializeField] AudioClip menuAmbience;
    [SerializeField] SoundEvent openSound;
    [SerializeField] SoundEvent closeSound;

    GameObject openPanel, returnTo;
    float introTime;

    void Start()
    {
        Time.timeScale = 1f;
        ZoneAtmosphere.ResetZone();
        AudioManager.SetMuffled(false);
        AudioManager.SetZoneMusic(menuMusic, menuAmbience, 1.5f);
        if (continueButton) continueButton.interactable = SaveSystem.HasSave;
        if (settingsPanel) settingsPanel.SetActive(false);
        if (aboutPanel) aboutPanel.SetActive(false);
        Select(firstSelected);
        if (logoGroup) logoGroup.alpha = 0;
        if (itemsGroup) itemsGroup.alpha = 0;
    }

    void Update()
    {
        // вход: логотип проявляется за 2 с, пункты — с секунды до двух с половиной
        introTime += Time.unscaledDeltaTime;
        if (logoGroup) logoGroup.alpha = Mathf.SmoothStep(0, 1, introTime / 2f);
        if (itemsGroup) itemsGroup.alpha = Mathf.SmoothStep(0, 1, (introTime - 1f) / 1.5f);

        if (openPanel && (Input.GetKeyDown(KeyCode.Escape) || Input.GetKeyDown(KeyCode.Backspace))) ClosePanel();
    }

    public void NewGame()
    {
        SaveSystem.DeleteSave();
        GameManager.Instance.LoadGame(firstScene);
    }

    public void Continue() => GameManager.Instance.LoadGame(firstScene);

    public void OpenSettings() => Open(settingsPanel, settingsFirst);
    public void OpenAbout() => Open(aboutPanel, aboutFirst);

    void Open(GameObject panel, GameObject first)
    {
        if (!panel) return;
        if (openPanel) openPanel.SetActive(false);
        returnTo = EventSystem.current ? EventSystem.current.currentSelectedGameObject : null;
        openPanel = panel;
        panel.SetActive(true);
        AudioManager.Play(openSound);
        Select(first);
    }

    public void ClosePanel()
    {
        if (!openPanel) return;
        openPanel.SetActive(false);
        openPanel = null;
        AudioManager.Play(closeSound);
        Select(returnTo ? returnTo : firstSelected);
    }

    public void Quit()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    static void Select(GameObject go)
    {
        if (!go || !EventSystem.current) return;
        EventSystem.current.SetSelectedGameObject(null);
        EventSystem.current.SetSelectedGameObject(go);
    }
}
