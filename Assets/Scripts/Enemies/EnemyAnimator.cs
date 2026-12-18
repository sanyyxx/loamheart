using System;
using UnityEngine;

/// <summary>
/// Анимация врага по его состоянию и событиям — без Animator Controller.
///   • Состояние автомата (PatrolState, ChaseState, ...) → зацикленный клип; при входе можно один раз сыграть enterClip.
///   • Триггеры (Shoot, DashWindUp, Roar, ...) от ShooterEnemy/BossEnemy → свой клип, важнее состояний.
///     hold — держать последний кадр до следующего триггера/смены состояния; then — какой триггер запустить после.
///   • Урон → клип hurt; смерть → клип death (обычным врагам — на отдельном «трупе», ведь сам враг сразу удаляется).
/// При добавлении компонента настройки подставляются сами по типу врага (или ПКМ → «Подставить пресет»).
/// </summary>
public class EnemyAnimator : MonoBehaviour
{
    [Serializable]
    public class StateClip
    {
        public string state;
        public SpriteClip clip;
        [Tooltip("Один раз при входе в состояние (например, рык перед погоней)")]
        public SpriteClip enterClip;
        public float speed = 1;
    }

    [Serializable]
    public class TriggerClip
    {
        public string trigger;
        public SpriteClip clip;
        [Tooltip("Держать последний кадр, пока не придёт следующий триггер")]
        public bool hold;
        [Tooltip("После окончания клипа запустить этот триггер (пусто — вернуться к состояниям)")]
        public string then;
    }

    [SerializeField] SpriteAnimator anim;
    [SerializeField] SpriteClip idle;
    [SerializeField] StateClip[] states = Array.Empty<StateClip>();
    [SerializeField] TriggerClip[] triggers = Array.Empty<TriggerClip>();
    [SerializeField] SpriteClip hurt;
    [SerializeField] SpriteClip death;
    [Tooltip("Играть гибель на отдельном объекте (враг удаляется сразу). Для босса выключено.")]
    [SerializeField] bool deathOnCorpse = true;

    EnemyBase enemy;
    string lastState;
    TriggerClip activeTrigger;
    bool oneShot;
    int triggerFrame = -1;

    void Awake()
    {
        enemy = GetComponent<EnemyBase>();
        if (!anim) anim = GetComponentInChildren<SpriteAnimator>();
    }

    void OnEnable()
    {
        if (!enemy) return;
        enemy.Hurt += OnHurt;
        enemy.Died += OnDied;
        enemy.AnimTriggered += OnTrigger;
    }

    void OnDisable()
    {
        if (!enemy) return;
        enemy.Hurt -= OnHurt;
        enemy.Died -= OnDied;
        enemy.AnimTriggered -= OnTrigger;
    }

    void OnHurt()
    {
        if (!hurt || (activeTrigger != null && activeTrigger.hold)) return; // замах не сбиваем
        activeTrigger = null;
        oneShot = true;
        anim.Play(hurt, restart: true);
    }

    void OnTrigger(string trigger)
    {
        var t = Array.Find(triggers, x => x.trigger == trigger);
        if (t == null || !t.clip) return;
        activeTrigger = t;
        oneShot = false;
        triggerFrame = Time.frameCount;
        anim.speed = 1;
        anim.Play(t.clip, restart: true);
    }

    void OnDied()
    {
        if (!death) return;
        if (!deathOnCorpse) { activeTrigger = null; oneShot = true; anim.Play(death, restart: true); enabled = false; return; }

        var src = anim.GetComponent<SpriteRenderer>();
        var corpse = new GameObject(name + " (гибель)");
        corpse.transform.SetPositionAndRotation(anim.transform.position, anim.transform.rotation);
        corpse.transform.localScale = anim.transform.lossyScale;
        var sr = corpse.AddComponent<SpriteRenderer>();
        sr.sortingLayerID = src.sortingLayerID;
        sr.sortingOrder = src.sortingOrder;
        sr.sharedMaterial = src.sharedMaterial;
        corpse.AddComponent<SpriteAnimator>().Play(death);
        Destroy(corpse, death.Duration + 0.05f);
        src.enabled = false;
    }

    void LateUpdate()
    {
        if (!anim || !enemy) return;
        string state = enemy.StateName;
        bool stateChanged = state != lastState;
        lastState = state;

        if (activeTrigger != null)
        {
            // смена состояния снимает удержание (если триггер пришёл не в этом же кадре)
            if (stateChanged && triggerFrame != Time.frameCount) activeTrigger = null;
            else if (activeTrigger.clip.loop || !anim.IsDone || (activeTrigger.hold && string.IsNullOrEmpty(activeTrigger.then))) return;
            else if (!string.IsNullOrEmpty(activeTrigger.then)) { OnTrigger(activeTrigger.then); return; }
            else activeTrigger = null;
        }

        var sc = Array.Find(states, x => x.state == state);
        if (stateChanged && sc != null && sc.enterClip)
        {
            oneShot = true;
            anim.speed = 1;
            anim.Play(sc.enterClip, restart: true);
            return;
        }
        if (oneShot && !anim.IsDone) return;
        oneShot = false;

        anim.speed = sc != null ? sc.speed : 1;
        anim.Play(sc != null && sc.clip ? sc.clip : idle);
    }

#if UNITY_EDITOR
    void Reset() => ApplyPreset();

    [ContextMenu("Подставить пресет")]
    void ApplyPreset()
    {
        if (!anim) anim = GetComponentInChildren<SpriteAnimator>();
        SpriteClip C(string n) => UnityEditor.AssetDatabase.LoadAssetAtPath<SpriteClip>($"Assets/Art/Anim/Clips/{n}.asset");
        StateClip S(string s, string clip, string enter = null, float speed = 1) =>
            new() { state = s, clip = C(clip), enterClip = enter != null ? C(enter) : null, speed = speed };
        TriggerClip T(string t, string clip, bool hold = false, string then = null) =>
            new() { trigger = t, clip = C(clip), hold = hold, then = then };

        var e = GetComponent<EnemyBase>();
        deathOnCorpse = true;
        switch (e)
        {
            case WalkerEnemy:
                idle = C("walker_idle"); hurt = C("walker_hurt"); death = C("walker_death");
                states = new[] { S("PatrolState", "walker_walk"), S("ChaseState", "walker_walk", "walker_alert", 1.7f) };
                triggers = Array.Empty<TriggerClip>();
                break;
            case FlyerEnemy:
                idle = C("flyer_idle"); hurt = C("flyer_hurt"); death = C("flyer_death");
                states = new[] { S("FlyerIdleState", "flyer_idle"), S("FlyerChaseState", "flyer_chase"), S("FlyerReturnState", "flyer_idle") };
                triggers = Array.Empty<TriggerClip>();
                break;
            case ShooterEnemy:
                idle = C("shooter_idle"); hurt = C("shooter_hurt"); death = C("shooter_death");
                states = Array.Empty<StateClip>();
                triggers = new[] { T("WindUp", "shooter_windup", hold: true), T("Shoot", "shooter_shoot") };
                break;
            case BossEnemy:
                idle = C("boss_idle"); hurt = null; death = C("boss_death"); deathOnCorpse = false;
                states = Array.Empty<StateClip>();
                triggers = new[]
                {
                    T("Idle", "boss_idle"), T("Roar", "boss_roar", then: "Idle"),
                    T("DashWindUp", "boss_dash_windup", hold: true), T("Dash", "boss_dash"),
                    T("JumpWindUp", "boss_jump_windup", hold: true), T("Jump", "boss_jump", hold: true),
                    T("Land", "boss_land", then: "Idle"), T("VolleyWindUp", "boss_volley_windup", hold: true),
                    T("Shoot", "boss_shoot"), T("Death", "boss_death", hold: true),
                };
                break;
            default:
                Debug.LogWarning("EnemyAnimator: неизвестный тип врага — заполните клипы вручную", this);
                return;
        }
        UnityEditor.EditorUtility.SetDirty(this);
    }
#endif
}
