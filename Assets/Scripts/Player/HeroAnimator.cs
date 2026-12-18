using UnityEngine;

/// <summary>
/// Выбирает анимацию героя по его состоянию и событиям.
/// Вешается на корень игрока; SpriteAnimator — на дочерний объект «Visual» со SpriteRenderer.
/// Приоритет: смерть → урон → рывок → удар → лечение → воздух → приземление → бег → стойка.
/// Клипы подставляются сами при добавлении компонента (или ПКМ по компоненту → «Подставить клипы»).
/// </summary>
public class HeroAnimator : MonoBehaviour
{
    [System.Serializable]
    public class Clips
    {
        public SpriteClip idle, run, jumpStart, jumpRise, jumpApex, fall, land, dash;
        public SpriteClip attackSide, attackUp, attackDown, hurt, heal, death, slash, wallSlide, wallJump;
        [Tooltip("Второй удар вбок в связке: рубящий сверху вниз")] public SpriteClip attackSide2;
        [Tooltip("Серп, бегущий сверху вниз (для рубящего удара и удара вниз)")] public SpriteClip slashAlt;
        [Tooltip("Вспышка в точке попадания")] public SpriteClip hitFlash;
    }

    [SerializeField] SpriteAnimator anim;
    [SerializeField] Clips clips = new Clips();

    [Header("Пороги")]
    [Tooltip("Вертикальная скорость, ниже которой (по модулю) считаем, что герой в верхней точке прыжка")]
    [SerializeField] float apexSpeed = 2.5f;
    [Tooltip("Минимальное время в воздухе, после которого играется приземление")]
    [SerializeField] float landAfterAir = 0.15f;
    [Tooltip("Бег может прервать приземление спустя столько секунд")]
    [SerializeField] float landInterruptAfter = 0.1f;

    [Header("Взмах клинка")]
    [SerializeField] Vector2 slashSideOffset = new Vector2(0.45f, 0.55f);
    [SerializeField] Vector2 slashUpOffset = new Vector2(0.1f, 1.1f);
    [SerializeField] Vector2 slashDownOffset = new Vector2(0.05f, 0f);
    [SerializeField] float slashScale = 1f;
    [SerializeField] int slashSortingOffset = 1;
    [Tooltip("Если следующий удар вбок начат за это время, он рубящий (связка из двух взмахов)")]
    [SerializeField] float comboWindow = 0.7f;
    [SerializeField] float hitFlashScale = 1f;

    PlayerController controller;
    PlayerHealth health;
    PlayerCombat combat;

    enum OneShot { None, JumpStart, Land, Dash, Attack, Hurt }
    OneShot oneShot;
    bool apexPlayed, wasGrounded = true;
    float airTime;
    bool comboSecond;
    float lastSideAttack = -10f;

    void Awake()
    {
        controller = GetComponent<PlayerController>();
        health = GetComponent<PlayerHealth>();
        combat = GetComponent<PlayerCombat>();
        if (!anim) anim = GetComponentInChildren<SpriteAnimator>();
    }

    void OnEnable()
    {
        if (controller) { controller.Jumped += OnJumped; controller.DashStarted += OnDash; controller.WallJumped += OnWallJump; }
        if (combat) { combat.Attacked += OnAttack; combat.Struck += OnStruck; }
        if (health) health.Hurt += OnHurt;
    }

    void OnDisable()
    {
        if (controller) { controller.Jumped -= OnJumped; controller.DashStarted -= OnDash; controller.WallJumped -= OnWallJump; }
        if (combat) { combat.Attacked -= OnAttack; combat.Struck -= OnStruck; }
        if (health) health.Hurt -= OnHurt;
    }

    void OnJumped(bool isDouble)
    {
        if (oneShot == OneShot.Hurt) return;
        apexPlayed = false;
        Begin(OneShot.JumpStart, isDouble ? clips.jumpRise : clips.jumpStart);
    }

    void OnDash() => Begin(OneShot.Dash, clips.dash);

    void OnWallJump() { apexPlayed = false; Begin(OneShot.JumpStart, clips.wallJump ? clips.wallJump : clips.jumpRise); }

    void OnHurt() => Begin(OneShot.Hurt, clips.hurt);

    void OnAttack(Vector2 dir)
    {
        if (oneShot == OneShot.Hurt) return;
        bool side = Mathf.Abs(dir.y) <= 0.5f;
        // связка: второй удар вбок подряд — рубящий, третий снова восходящий
        comboSecond = side && Time.time - lastSideAttack < comboWindow && !comboSecond;
        if (side) lastSideAttack = Time.time;
        var clip = dir.y > 0.5f ? clips.attackUp : dir.y < -0.5f ? clips.attackDown
                 : comboSecond && clips.attackSide2 ? clips.attackSide2 : clips.attackSide;
        Begin(OneShot.Attack, clip);
        // серп бежит туда же, куда клинок: восходящий и вверх — slash, рубящий и вниз — slashAlt
        // (корень героя отражается по X, поэтому направление «вперёд» учитывается само)
        bool alt = dir.y < -0.5f || (side && comboSecond);
        SpawnSlash(dir, alt && clips.slashAlt ? clips.slashAlt : clips.slash);
    }

    void OnStruck(Vector2 point, Vector2 dir)
    {
        if (!clips.hitFlash) return;
        var go = new GameObject("HitFlash");
        go.transform.position = point;
        float angle = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg + Random.Range(-12f, 12f);
        go.transform.rotation = Quaternion.Euler(0, 0, angle);
        go.transform.localScale = Vector3.one * hitFlashScale;
        var sr = go.AddComponent<SpriteRenderer>();
        var heroSr = anim.GetComponent<SpriteRenderer>();
        sr.sortingLayerID = heroSr.sortingLayerID;
        sr.sortingOrder = heroSr.sortingOrder + slashSortingOffset + 1;
        sr.sharedMaterial = heroSr.sharedMaterial;
        go.AddComponent<SpriteAnimator>().Play(clips.hitFlash);
        Destroy(go, clips.hitFlash.Duration);
    }

    void Begin(OneShot kind, SpriteClip clip)
    {
        if (!clip) return;
        oneShot = kind;
        anim.Play(clip, restart: true);
    }

    void LateUpdate()
    {
        if (!anim || PauseMenu.IsPaused) return;

        bool grounded = controller.IsGrounded;
        Vector2 v = controller.Velocity;

        // Приземление определяем сами, чтобы не трогать физику
        if (grounded && !wasGrounded && airTime > landAfterAir && oneShot != OneShot.Attack && oneShot != OneShot.Dash)
            Begin(OneShot.Land, clips.land);
        airTime = grounded ? 0 : airTime + Time.deltaTime;
        if (grounded) apexPlayed = false;
        wasGrounded = grounded;

        if (health && health.IsDead) { anim.Play(clips.death); return; }

        // Одноразовые клипы доигрываем до конца (кроме прерываемых)
        if (oneShot != OneShot.None)
        {
            bool done = anim.IsDone;
            if (oneShot == OneShot.Dash && !controller.IsDashing && anim.Time01 > 0.6f) done = true;
            if (oneShot == OneShot.Land && (Mathf.Abs(controller.MoveInput) > 0.1f && anim.Elapsed > landInterruptAfter || !grounded)) done = true;
            if (oneShot == OneShot.JumpStart && grounded && anim.Elapsed > 0.1f) done = true;
            if (oneShot == OneShot.JumpStart && controller.IsWallSliding && anim.Elapsed > 0.1f) done = true;
            if (!done) return;
            oneShot = OneShot.None;
        }

        if (health && health.IsHealing) { anim.Play(clips.heal); return; }

        if (controller.IsWallSliding && clips.wallSlide) { anim.Play(clips.wallSlide); apexPlayed = false; return; }

        if (!grounded)
        {
            if (v.y > apexSpeed) anim.Play(clips.jumpRise);
            else if (v.y >= -apexSpeed && !apexPlayed) { apexPlayed = true; Begin(OneShot.JumpStart, clips.jumpApex); }
            else if (v.y < -apexSpeed || anim.IsDone) anim.Play(clips.fall);
            return;
        }

        anim.Play(Mathf.Abs(controller.MoveInput) > 0.1f && Mathf.Abs(v.x) > 0.1f ? clips.run : clips.idle);
    }

    void SpawnSlash(Vector2 dir, SpriteClip clip)
    {
        if (!clip) return;
        var go = new GameObject("Slash");
        go.transform.SetParent(transform, false); // следует за героем и разворачивается вместе с ним
        Vector2 offset = dir.y > 0.5f ? slashUpOffset : dir.y < -0.5f ? slashDownOffset : slashSideOffset;
        go.transform.localPosition = offset;
        go.transform.localRotation = Quaternion.Euler(0, 0, dir.y > 0.5f ? 90 : dir.y < -0.5f ? -90 : 0);
        go.transform.localScale = Vector3.one * slashScale;

        var sr = go.AddComponent<SpriteRenderer>();
        var heroSr = anim.GetComponent<SpriteRenderer>();
        sr.sortingLayerID = heroSr.sortingLayerID;
        sr.sortingOrder = heroSr.sortingOrder + slashSortingOffset;
        sr.sharedMaterial = heroSr.sharedMaterial;
        go.AddComponent<SpriteAnimator>().Play(clip);
        Destroy(go, clip.Duration);
    }

#if UNITY_EDITOR
    void Reset() => AssignClips();

    [ContextMenu("Подставить клипы")]
    void AssignClips()
    {
        if (!anim) anim = GetComponentInChildren<SpriteAnimator>();
        SpriteClip Load(string n) =>
            UnityEditor.AssetDatabase.LoadAssetAtPath<SpriteClip>($"Assets/Art/Anim/Clips/{n}.asset");
        clips.idle = Load("idle"); clips.run = Load("run");
        clips.jumpStart = Load("jump_start"); clips.jumpRise = Load("jump_rise");
        clips.jumpApex = Load("jump_apex"); clips.fall = Load("fall"); clips.land = Load("land");
        clips.dash = Load("dash"); clips.attackSide = Load("attack_side");
        clips.attackUp = Load("attack_up"); clips.attackDown = Load("attack_down");
        clips.hurt = Load("hurt"); clips.heal = Load("heal"); clips.death = Load("death");
        clips.slash = Load("slash"); clips.slashAlt = Load("slash_alt");
        clips.attackSide2 = Load("attack_side2"); clips.hitFlash = Load("hit");
        clips.wallSlide = Load("wall_slide"); clips.wallJump = Load("wall_jump");
        UnityEditor.EditorUtility.SetDirty(this);
    }
#endif
}
