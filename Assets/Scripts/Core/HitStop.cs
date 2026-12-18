using System.Collections;
using UnityEngine;

/// <summary>
/// Короткая "заморозка" игры при попадании — даёт ощущение веса удара.
/// Создаёт себя сама при первом вызове.
/// </summary>
public class HitStop : MonoBehaviour
{
    static HitStop instance;
    bool running;

    public static void Do(float duration)
    {
        if (instance == null)
        {
            instance = new GameObject("HitStop").AddComponent<HitStop>();
            DontDestroyOnLoad(instance.gameObject);
        }
        if (!instance.running) instance.StartCoroutine(instance.Stop(duration));
    }

    IEnumerator Stop(float duration)
    {
        running = true;
        Time.timeScale = 0f;
        yield return new WaitForSecondsRealtime(duration);
        // Если за это время открыли паузу — время не запускаем
        Time.timeScale = PauseMenu.IsPaused ? 0f : 1f;
        running = false;
    }
}
