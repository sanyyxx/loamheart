using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

public enum VolumeChannel { Master, Music, Effects }

/// <summary>
/// Весь звук игры. Создаётся автоматически, в сцену класть не нужно.
///
///  • Эффекты:  AudioManager.Play(sound, position) — пул источников, вариации, стерео-панорама
///              по положению на экране, тише за краем экрана.
///  • Музыка:   плавная смена при переходе между зонами (ZoneAtmosphere), музыка босса
///              поверх музыки зоны, после победы — возврат.
///  • Эмбиент:  фон зоны (капли, ветер) — отдельный канал, тоже с плавной сменой.
///  • Пауза:    музыка "уходит под воду" (фильтр низких частот).
///  • Громкость: Master / Music / Effects, сохраняется между запусками.
/// </summary>
public class AudioManager : MonoBehaviour
{
    const int PoolSize = 24;
    const float MuffledCutoff = 900f;
    const float ClearCutoff = 22000f;

    static AudioManager instance;
    public static AudioManager Instance
    {
        get
        {
            if (instance == null) new GameObject("AudioManager").AddComponent<AudioManager>();
            return instance;
        }
    }

    /// <summary>Канал с двумя источниками для плавного перехода между треками.</summary>
    class Channel
    {
        public readonly AudioSource[] src = new AudioSource[2];
        public readonly float[] level = new float[2];
        public int active;
        public Coroutine fade;
        public AudioClip Current => src[active].isPlaying ? src[active].clip : null;
    }

    AudioSource[] pool;
    int nextSource;
    readonly Channel music = new();
    readonly Channel ambience = new();
    AudioLowPassFilter[] musicFilters;
    float cutoffTarget = ClearCutoff;

    AudioClip zoneMusic;
    bool overrideActive;

    readonly float[] volumes = { 1f, 0.7f, 0.8f };

    // ---------- Жизненный цикл ----------

    void Awake()
    {
        if (instance != null && instance != this) { Destroy(gameObject); return; }
        instance = this;
        DontDestroyOnLoad(gameObject);

        pool = new AudioSource[PoolSize];
        for (int i = 0; i < PoolSize; i++) pool[i] = CreateSource($"Sfx{i}", false);

        musicFilters = new AudioLowPassFilter[2];
        for (int i = 0; i < 2; i++)
        {
            music.src[i] = CreateSource($"Music{i}", true);
            musicFilters[i] = music.src[i].gameObject.AddComponent<AudioLowPassFilter>();
            musicFilters[i].cutoffFrequency = ClearCutoff;
            ambience.src[i] = CreateSource($"Ambience{i}", true);
        }

        for (int i = 0; i < volumes.Length; i++)
            volumes[i] = PlayerPrefs.GetFloat(PrefKey((VolumeChannel)i), volumes[i]);

        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    void OnDestroy()
    {
        if (instance == this) SceneManager.sceneLoaded -= OnSceneLoaded;
    }

    AudioSource CreateSource(string name, bool loop)
    {
        var go = new GameObject(name);
        go.transform.SetParent(transform, false);
        var s = go.AddComponent<AudioSource>();
        s.playOnAwake = false;
        s.loop = loop;
        s.spatialBlend = 0f; // 2D-игра: панораму считаем сами
        return s;
    }

    void Update()
    {
        AudioListener.volume = volumes[(int)VolumeChannel.Master];

        for (int i = 0; i < 2; i++)
        {
            music.src[i].volume = music.level[i] * volumes[(int)VolumeChannel.Music];
            ambience.src[i].volume = ambience.level[i] * volumes[(int)VolumeChannel.Effects];

            // Плавно "под воду" и обратно — на реальном времени, работает и на паузе
            float c = musicFilters[i].cutoffFrequency;
            musicFilters[i].cutoffFrequency = Mathf.Lerp(c, cutoffTarget, 1f - Mathf.Exp(-8f * Time.unscaledDeltaTime));
        }
    }

    void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        // Например, погибли во время боя с боссом — музыка босса не должна остаться
        if (overrideActive)
        {
            overrideActive = false;
            PlayOn(music, zoneMusic, 1f);
        }
    }

    // ---------- Эффекты ----------

    /// <summary>Звук без позиции (интерфейс, глобальные события).</summary>
    public static void Play(SoundEvent sound) => Instance.PlayInternal(sound, Vector3.zero, false);

    /// <summary>Звук в точке мира: панорама и громкость зависят от положения на экране.</summary>
    public static void Play(SoundEvent sound, Vector3 position) => Instance.PlayInternal(sound, position, true);

    void PlayInternal(SoundEvent sound, Vector3 position, bool positional)
    {
        if (!sound || !sound.ReadyToPlay()) return;
        var clip = sound.PickClip();
        if (!clip) return;

        float pan = 0f, attenuation = 1f;
        if (positional && Camera.main)
        {
            var cam = Camera.main;
            float halfW = cam.orthographicSize * cam.aspect;
            float dx = position.x - cam.transform.position.x;
            pan = Mathf.Clamp(dx / halfW, -1f, 1f) * 0.6f;
            attenuation = Mathf.Lerp(1f, 0.25f, Mathf.InverseLerp(halfW, halfW * 2f, Mathf.Abs(dx)));
        }

        var s = NextFreeSource();
        s.clip = clip;
        s.volume = sound.volume * attenuation * volumes[(int)VolumeChannel.Effects];
        s.pitch = sound.RandomPitch();
        s.panStereo = pan;
        s.Play();
    }

    AudioSource NextFreeSource()
    {
        for (int i = 0; i < PoolSize; i++)
        {
            var s = pool[(nextSource + i) % PoolSize];
            if (!s.isPlaying)
            {
                nextSource = (nextSource + i + 1) % PoolSize;
                return s;
            }
        }
        // Все заняты — перебиваем самый старый
        var oldest = pool[nextSource];
        nextSource = (nextSource + 1) % PoolSize;
        return oldest;
    }

    // ---------- Музыка и эмбиент ----------

    /// <summary>Музыка и фон зоны (вызывает ZoneAtmosphere и главное меню). null — тишина.</summary>
    public static void SetZoneMusic(AudioClip musicClip, AudioClip ambienceClip, float fadeTime = 2f)
    {
        var a = Instance;
        a.zoneMusic = musicClip;
        if (!a.overrideActive) a.PlayOn(a.music, musicClip, fadeTime);
        a.PlayOn(a.ambience, ambienceClip, fadeTime);
    }

    /// <summary>Временная музыка поверх музыки зоны (бой с боссом).</summary>
    public static void PlayOverrideMusic(AudioClip clip, float fadeTime = 0.5f)
    {
        var a = Instance;
        a.overrideActive = true;
        a.PlayOn(a.music, clip, fadeTime);
    }

    /// <summary>Вернуть музыку зоны.</summary>
    public static void ClearOverrideMusic(float fadeTime = 3f)
    {
        var a = Instance;
        a.overrideActive = false;
        a.PlayOn(a.music, a.zoneMusic, fadeTime);
    }

    /// <summary>Приглушить музыку (пауза).</summary>
    public static void SetMuffled(bool muffled) =>
        Instance.cutoffTarget = muffled ? MuffledCutoff : ClearCutoff;

    void PlayOn(Channel ch, AudioClip clip, float fadeTime)
    {
        if (clip == ch.Current) return; // уже играет — не перезапускаем
        if (ch.fade != null) StopCoroutine(ch.fade);
        ch.fade = StartCoroutine(Crossfade(ch, clip, Mathf.Max(fadeTime, 0.01f)));
    }

    IEnumerator Crossfade(Channel ch, AudioClip clip, float time)
    {
        int from = ch.active;
        int to = 1 - from;
        float fromStart = ch.level[from];

        if (clip)
        {
            ch.src[to].clip = clip;
            ch.level[to] = 0f;
            ch.src[to].Play();
            ch.active = to;
        }

        for (float t = 0; t < time; t += Time.unscaledDeltaTime)
        {
            float k = t / time;
            ch.level[from] = Mathf.Lerp(fromStart, 0f, k);
            if (clip) ch.level[to] = k;
            yield return null;
        }

        ch.level[from] = 0f;
        ch.src[from].Stop();
        if (clip) ch.level[to] = 1f;
        ch.fade = null;
    }

    // ---------- Громкость ----------

    public static float GetVolume(VolumeChannel channel) => Instance.volumes[(int)channel];

    public static void SetVolume(VolumeChannel channel, float value)
    {
        value = Mathf.Clamp01(value);
        Instance.volumes[(int)channel] = value;
        PlayerPrefs.SetFloat(PrefKey(channel), value);
    }

    static string PrefKey(VolumeChannel c) => "volume_" + c;
}
