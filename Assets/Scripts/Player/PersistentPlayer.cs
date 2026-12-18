using UnityEngine;

/// <summary>
/// Делает игрока общим для всех сцен (комнат): здоровье, энергия и способности
/// не сбрасываются при переходе.
///
/// Игрока можно положить в КАЖДУЮ сцену — так любую комнату удобно запускать
/// прямо из редактора. Если игрок уже существует, копия из новой сцены удаляется.
/// </summary>
[DefaultExecutionOrder(-100)] // раньше остальных скриптов игрока
public class PersistentPlayer : MonoBehaviour
{
    public static PersistentPlayer Instance { get; private set; }

    public PlayerController Controller { get; private set; }
    public PlayerHealth Health { get; private set; }

    void Awake()
    {
        if (Instance != null && Instance != this)
        {
            // Выключаем сразу, чтобы копия не успела ни на что подписаться
            gameObject.SetActive(false);
            Destroy(gameObject);
            return;
        }

        Instance = this;
        transform.SetParent(null);
        DontDestroyOnLoad(gameObject);
        Controller = GetComponent<PlayerController>();
        Health = GetComponent<PlayerHealth>();
    }

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }
}
