using System.Collections;
using UnityEngine;

/// <summary>
/// Босс "Хранитель Корней". Три атаки, вторая фаза на половине здоровья.
///
///   Сон → Пробуждение → [Пауза → Атака]* ... → Смерть
///                            ↑ при 50% HP: Смена фазы (быстрее, атаки длиннее)
///
/// Атаки (выбирается случайная, но не та же подряд; учитывается расстояние до игрока):
///   • Рывок — пригибается и разгоняется через всю арену до стены, низко, головой вперёд:
///     увернуться — перепрыгнуть двойным прыжком или уйти на уступ. Фаза 2: рывок туда и обратно.
///   • Прыжок с ударом — прыгает туда, где стоит игрок; при приземлении по земле
///     расходятся две ударные волны. Фаза 2: два прыжка подряд.
///   • Залп — несколько веерных выстрелов в игрока. Фаза 2: больше выстрелов.
///
/// Перед каждой атакой босс мигает (замах) — у игрока есть время среагировать.
/// Босса не отбрасывает и не оглушает ударами, в отличие от обычных врагов.
/// </summary>
[RequireComponent(typeof(Collider2D))]
public class BossEnemy : EnemyBase
{
    [Header("Босс")]
    [SerializeField] string bossId = "root_warden";
    [SerializeField] string bossName = "Хранитель Корней";
    [SerializeField, Range(0.1f, 0.9f)] float phase2Threshold = 0.5f;
    [Tooltip("Пауза между атаками")]
    [SerializeField] float idleTime = 0.9f;
    [Tooltip("Во второй фазе всё быстрее во столько раз")]
    [SerializeField] float phase2SpeedMultiplier = 1.3f;
    [SerializeField] Color telegraphColor = new(1f, 0.45f, 0.2f);
    [SerializeField] Animator animator;

    [Header("Рывок")]
    [SerializeField] float dashWindUp = 0.6f;
    [SerializeField] float dashSpeed = 14f;
    [SerializeField] float dashMaxTime = 1.5f;
    [SerializeField] float dashRecover = 0.6f;
    [Tooltip("Во время тарана босс несётся низко, головой вперёд: коллайдер ниже во столько раз (0.72 → ~2.7 юнита). " +
             "Так над ним можно перепрыгнуть двойным прыжком — это и есть способ увернуться")]
    [SerializeField, Range(0.4f, 1f)] float dashHeightFactor = 0.72f;

    [Header("Прыжок с ударом")]
    [SerializeField] float slamWindUp = 0.45f;
    [SerializeField] float jumpHeight = 5f;
    [SerializeField] float slamRecover = 0.7f;
    [Tooltip("Ударная волна — префаб Projectile, летящий по земле")]
    [SerializeField] Projectile shockwavePrefab;
    [SerializeField] float shockwaveHeight = 0.4f;

    [Header("Залп")]
    [SerializeField] Projectile projectilePrefab;
    [SerializeField] Transform firePoint;
    [SerializeField] float volleyWindUp = 0.5f;
    [SerializeField] int volleyShots = 3;
    [SerializeField] int projectilesPerShot = 3;
    [SerializeField] float volleySpread = 50f;
    [SerializeField] float volleyInterval = 0.35f;

    [Header("Арена: уступы и обвал")]
    [Tooltip("Насколько выше босса должен быть игрок, чтобы считаться «на уступе» (юниты). Тогда рывок не выбирается")]
    [SerializeField] float elevatedHeight = 2.2f;
    [Tooltip("Фаза 2: горящий обломок с потолка (префаб Projectile, летит вниз). Пусто — без обвала")]
    [SerializeField] Projectile debrisPrefab;
    [SerializeField] int debrisCount = 3;
    [Tooltip("С какой высоты над полом арены падают обломки (юниты)")]
    [SerializeField] float debrisHeight = 6.5f;
    [Tooltip("Половина ширины арены от её центра, где могут падать обломки (юниты)")]
    [SerializeField] float debrisHalfWidth = 7.5f;
    [SerializeField] float debrisWarning = 0.8f;

    [Header("Звуки босса (hit / death — в общих полях выше)")]
    [SerializeField] SoundEvent roarSound;
    [SerializeField] SoundEvent windUpSound;
    [SerializeField] SoundEvent dashSound;
    [SerializeField] SoundEvent wallHitSound;
    [SerializeField] SoundEvent jumpSound;
    [SerializeField] SoundEvent slamSound;
    [SerializeField] SoundEvent shootSound;

    Collider2D col;
    int phase = 1;
    bool invulnerable = true;
    bool dead;
    BossRoutineState lastAttack;

    BossSleepState sleep;
    BossRoutineState intro, idle, dash, slam, volley, phaseChange;

    public string Id => bossId;
    public int Phase => phase;
    float Speed => phase == 2 ? phase2SpeedMultiplier : 1f;
    public override string StateName => fsm.Current is BossRoutineState r ? r.Name : "Sleep";

    protected override bool DealsContactDamage => !dead && fsm.Current != sleep;

    protected override void Awake()
    {
        base.Awake();
        col = GetComponent<Collider2D>();

        sleep = new BossSleepState();
        intro = new BossRoutineState(this, "Intro", IntroRoutine);
        idle = new BossRoutineState(this, "Idle", IdleRoutine);
        dash = new BossRoutineState(this, "Dash", DashRoutine);
        slam = new BossRoutineState(this, "Slam", SlamRoutine);
        volley = new BossRoutineState(this, "Volley", VolleyRoutine);
        phaseChange = new BossRoutineState(this, "PhaseChange", PhaseChangeRoutine);
    }

    protected override void Start()
    {
        base.Start();
        fsm.ChangeState(sleep);
    }

    /// <summary>Вызывает BossArena, когда игрок вошёл на арену.</summary>
    public void StartFight()
    {
        if (fsm.Current != sleep) return;
        GameEvents.BossFightStarted(bossName, Health, MaxHealth);
        fsm.ChangeState(intro);
    }

    /// <summary>Корутина состояния закончилась — решаем, что дальше.</summary>
    public void OnRoutineFinished(BossRoutineState finished)
    {
        if (dead) return;
        fsm.ChangeState(finished == idle ? PickAttack() : idle);
    }

    BossRoutineState PickAttack()
    {
        float dist = DistanceToPlayer;
        // Веса: издалека чаще рывок и залп, вблизи — прыжок
        float wDash = lastAttack == dash ? 0 : (dist > 5 ? 2f : 1f);
        // игрок на уступе или узле: рывок по полу его не достанет — прыжок к нему или навес
        if (Player && Player.position.y - transform.position.y > elevatedHeight) wDash = 0;
        float wSlam = lastAttack == slam ? 0 : (dist < 6 ? 2f : 1f);
        float wVolley = lastAttack == volley ? 0 : (dist > 6 ? 1.5f : 0.7f);

        float r = Random.Range(0, wDash + wSlam + wVolley);
        lastAttack = r < wDash ? dash : r < wDash + wSlam ? slam : volley;
        return lastAttack;
    }

    // ---------------- Урон и смерть ----------------

    public override void TakeDamage(int amount, Vector2 hitDirection)
    {
        if (dead || invulnerable) return;

        Health -= amount;
        StartCoroutine(Flash());
        PlaySound(hitSound);
        GameEvents.BossHealthChanged(Mathf.Max(Health, 0), MaxHealth);

        if (Health <= 0) Die();
        else RaiseHurt();
        if (Health > 0 && phase == 1 && Health <= MaxHealth * phase2Threshold) fsm.ChangeState(phaseChange);
    }

    protected override void Die()
    {
        if (dead) return;
        dead = true;
        RaiseDied();
        invulnerable = true;
        fsm.ChangeState(null);
        StartCoroutine(DeathRoutine());
    }

    IEnumerator DeathRoutine()
    {
        HitStop.Do(0.25f);
        CameraFollow.Shake(0.5f, 0.6f);
        PlaySound(deathSound);
        Anim("Death");
        rb.linearVelocity = new Vector2(0, rb.linearVelocity.y);
        GameEvents.BossDefeated(bossId);

        for (float t = 0; t < 1.5f; t += Time.deltaTime)
        {
            if (sprite) sprite.color = Color.Lerp(Color.white, new Color(1, 1, 1, 0.2f), Mathf.PingPong(t * 6, 1));
            yield return null;
        }
        RemoveFromScene();
    }

    void RemoveFromScene()
    {
        SpawnDeathEffects();
        Destroy(gameObject);
    }

    // Низкая стойка тарана: коллайдер ниже, низ на месте (поддерживаются Box и Capsule)
    bool crouched;
    Vector2 standSize, standOffset;

    void Crouch(bool on)
    {
        if (crouched == on) return;
        if (col is BoxCollider2D box)
        {
            if (on) { standSize = box.size; standOffset = box.offset; }
            box.size = on ? new Vector2(standSize.x, standSize.y * dashHeightFactor) : standSize;
            box.offset = on ? standOffset - new Vector2(0, standSize.y * (1 - dashHeightFactor) / 2) : standOffset;
        }
        else if (col is CapsuleCollider2D cap)
        {
            if (on) { standSize = cap.size; standOffset = cap.offset; }
            cap.size = on ? new Vector2(standSize.x, standSize.y * dashHeightFactor) : standSize;
            cap.offset = on ? standOffset - new Vector2(0, standSize.y * (1 - dashHeightFactor) / 2) : standOffset;
        }
        crouched = on;
    }

    // ---------------- Состояния ----------------

    IEnumerator IntroRoutine()
    {
        invulnerable = true;
        FacePlayer();
        Anim("Roar");
        PlaySound(roarSound);
        CameraFollow.Shake(0.25f, 1f);
        yield return Telegraph(1.2f);
        invulnerable = false;
    }

    IEnumerator IdleRoutine()
    {
        Crouch(false); // на случай, если таран прервала смена фазы
        StopX();
        Anim("Idle");
        for (float t = 0; t < idleTime / Speed; t += Time.deltaTime)
        {
            FacePlayer();
            yield return null;
        }
    }

    IEnumerator DashRoutine()
    {
        int dashes = phase == 2 ? 2 : 1;
        for (int i = 0; i < dashes; i++)
        {
            FacePlayer();
            Anim("DashWindUp");
            yield return WindUp(dashWindUp / Speed);

            Anim("Dash");
            PlaySound(dashSound);
            Crouch(true);
            for (float t = 0; t < dashMaxTime && !WallAhead(); t += Time.fixedDeltaTime)
            {
                rb.linearVelocity = new Vector2(Facing * dashSpeed * Speed, rb.linearVelocity.y);
                yield return new WaitForFixedUpdate();
            }
            if (WallAhead())
            {
                CameraFollow.Shake(0.2f, 0.2f);
                PlaySound(wallHitSound);
                Vfx.Dust(col.bounds.center + new Vector3(Facing * col.bounds.extents.x, 0, 0));
            }
            StopX();
            Crouch(false);
            yield return new WaitForSeconds(0.15f);
        }
        Anim("Idle");
        yield return new WaitForSeconds(dashRecover / Speed);
    }

    IEnumerator SlamRoutine()
    {
        int jumps = phase == 2 ? 2 : 1;
        for (int i = 0; i < jumps; i++)
        {
            FacePlayer();
            Anim("JumpWindUp");
            yield return WindUp(slamWindUp / Speed);

            Anim("Jump");
            PlaySound(jumpSound);
            JumpTo(Player ? Player.position.x : transform.position.x);
            yield return new WaitForSeconds(0.15f); // успеть оторваться от земли

            float timeout = 3f;
            while (!(IsGrounded() && rb.linearVelocity.y <= 0.1f) && (timeout -= Time.deltaTime) > 0)
                yield return null;

            StopX();
            Anim("Land");
            SpawnShockwaves();
            PlaySound(slamSound);
            Vfx.Dust(new Vector3(transform.position.x, col.bounds.min.y, 0));
            CameraFollow.Shake(0.35f, 0.35f);
            if (phase == 2) StartCoroutine(DebrisRoutine());
            yield return new WaitForSeconds(0.25f);
        }
        yield return new WaitForSeconds(slamRecover / Speed);
    }

    IEnumerator VolleyRoutine()
    {
        StopX();
        FacePlayer();
        Anim("VolleyWindUp");
        yield return WindUp(volleyWindUp / Speed);

        int shots = volleyShots + (phase == 2 ? 2 : 0);
        for (int i = 0; i < shots; i++)
        {
            FacePlayer();
            Anim("Shoot");
            FireAtPlayer();
            PlaySound(shootSound);
            yield return new WaitForSeconds(volleyInterval / Speed);
        }
        yield return new WaitForSeconds(0.5f / Speed);
    }

    IEnumerator PhaseChangeRoutine()
    {
        Crouch(false);
        invulnerable = true;
        StopX();
        phase = 2;
        lastAttack = null;
        Anim("Roar");
        PlaySound(roarSound);
        CameraFollow.Shake(0.3f, 1f);
        yield return Telegraph(1.2f);
        invulnerable = false;
    }

    // ---------------- Помощники ----------------

    /// <summary>Замах перед атакой: звук + мигание.</summary>
    IEnumerator WindUp(float duration)
    {
        PlaySound(windUpSound);
        yield return Telegraph(duration);
    }

    /// <summary>Мигание перед атакой.</summary>
    IEnumerator Telegraph(float duration)
    {
        for (float t = 0; t < duration; t += Time.deltaTime)
        {
            if (sprite) sprite.color = Color.Lerp(Color.white, telegraphColor, Mathf.PingPong(t * 8f, 1f));
            yield return null;
        }
        ResetVisual();
    }

    public void ResetVisual()
    {
        if (sprite) sprite.color = Color.white;
    }

    void Anim(string trigger)
    {
        if (animator) animator.SetTrigger(trigger);
        RaiseAnim(trigger);
    }

    void FacePlayer()
    {
        if (Player) FaceTowards(Player.position.x);
    }

    void StopX() => rb.linearVelocity = new Vector2(0, rb.linearVelocity.y);

    bool IsGrounded()
    {
        Bounds b = col.bounds;
        return Physics2D.Raycast(b.center, Vector2.down, b.extents.y + 0.1f, groundLayer);
    }

    bool WallAhead()
    {
        Bounds b = col.bounds;
        return Physics2D.Raycast(b.center, new Vector2(Facing, 0), b.extents.x + 0.3f, groundLayer);
    }

    /// <summary>Прыжок по параболе так, чтобы приземлиться в точке targetX.</summary>
    void JumpTo(float targetX)
    {
        float g = Mathf.Abs(Physics2D.gravity.y * rb.gravityScale);
        float vy = Mathf.Sqrt(2f * g * jumpHeight);
        float flightTime = 2f * vy / g;
        float vx = (targetX - transform.position.x) / flightTime;
        rb.linearVelocity = new Vector2(vx, vy);
    }

    Vector3 arenaCenter;
    bool arenaCenterSet;

    /// <summary>
    /// Обвал второй фазы: сначала пыль сыплется с потолка (предупреждение), потом падают обломки.
    /// Один — над игроком, остальные — случайно. Уступы и корни ловят обломки, под ними можно укрыться.
    /// </summary>
    IEnumerator DebrisRoutine()
    {
        if (!debrisPrefab) yield break;
        float halfWidth = debrisHalfWidth;
        if (!arenaCenterSet)
        {
            arenaCenter = transform.position;
            foreach (var rbnd in FindObjectsByType<RoomBounds>(FindObjectsSortMode.None))
                if (rbnd.IsArena) { arenaCenter = rbnd.Bounds.center; debrisHalfWidth = Mathf.Min(debrisHalfWidth, rbnd.Bounds.extents.x - 0.8f); halfWidth = debrisHalfWidth; break; }
            arenaCenterSet = true;
        }
        float floorY = col.bounds.min.y;
        var xs = new System.Collections.Generic.List<float> { Player ? Player.position.x : transform.position.x };
        for (int tries = 0; xs.Count < debrisCount && tries < 30; tries++)
        {
            float x = arenaCenter.x + Random.Range(-halfWidth, halfWidth);
            if (xs.TrueForAll(o => Mathf.Abs(o - x) > 2.2f)) xs.Add(x);
        }
        foreach (float x in xs) Vfx.Dust(new Vector3(x, floorY + debrisHeight, 0));
        yield return new WaitForSeconds(debrisWarning);
        foreach (float x in xs)
            Instantiate(debrisPrefab, new Vector3(x, floorY + debrisHeight, 0), Quaternion.identity).Launch(Vector2.down);
    }

    void SpawnShockwaves()
    {
        if (!shockwavePrefab) return;
        Vector2 pos = new(transform.position.x, col.bounds.min.y + shockwaveHeight);
        Instantiate(shockwavePrefab, pos, Quaternion.identity).Launch(Vector2.left);
        Instantiate(shockwavePrefab, pos, Quaternion.identity).Launch(Vector2.right);
    }

    void FireAtPlayer()
    {
        if (!projectilePrefab || !Player) return;
        Vector2 origin = firePoint ? (Vector2)firePoint.position : (Vector2)transform.position;
        Vector2 dir = ((Vector2)Player.position - origin).normalized;
        Projectile.FireFan(projectilePrefab, origin, dir, projectilesPerShot, volleySpread);
    }
}
