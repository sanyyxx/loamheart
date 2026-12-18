using UnityEngine;

/// <summary>
/// Движение игрока: бег, прыжок (coyote time + буфер + переменная высота),
/// двойной прыжок и рывок (открываются через PlayerAbilities), скольжение по стене и прыжок от стены, отбрасывание.
/// Значения по умолчанию совпадают с превью (100 px = 1 юнит, Gravity Scale 4).
/// </summary>
[RequireComponent(typeof(Rigidbody2D))]
public class PlayerController : MonoBehaviour
{
    // Кнопки — в GameInput (как в превью: Space/Z/K, Shift/C/L, X/J, F/H)

    [Header("Бег")]
    [SerializeField] float moveSpeed = 5.2f;

    [Header("Прыжок")]
    [SerializeField] float jumpForce = 14f;
    [SerializeField] float doubleJumpForce = 13f;
    [SerializeField] float jumpCutMultiplier = 0.5f;
    [SerializeField] float coyoteTime = 0.1f;
    [SerializeField] float jumpBufferTime = 0.1f;
    [SerializeField] float maxFallSpeed = 20f;

    [Header("Рывок")]
    [SerializeField] float dashSpeed = 15f;
    [SerializeField] float dashDuration = 0.15f;
    [SerializeField] float dashCooldown = 0.5f;

    [Header("Стены")]
    [Tooltip("Прыжок от стены доступен сразу; выключите, чтобы открывать его способностью WallJump")]
    [SerializeField] bool wallJumpFromStart = true;
    [SerializeField] float wallSlideSpeed = 2.4f;
    [SerializeField] Vector2 wallJumpForce = new(6.5f, 13.5f);
    [Tooltip("Сколько секунд после толчка от стены управление по горизонтали не перебивает импульс")]
    [SerializeField] float wallJumpLock = 0.16f;
    [SerializeField] float wallCheckDistance = 0.08f;
    [SerializeField] SoundEvent wallJumpSound;

    [Header("Проверка земли")]
    [SerializeField] Transform groundCheck;
    [SerializeField] float groundRadius = 0.2f;
    [SerializeField] LayerMask groundLayer;

    [Header("Звуки")]
    [SerializeField] SoundEvent footstepSound;
    [SerializeField] float footstepInterval = 0.28f;
    [SerializeField] SoundEvent jumpSound;
    [Tooltip("Если пусто — используется звук обычного прыжка")]
    [SerializeField] SoundEvent doubleJumpSound;
    [SerializeField] SoundEvent landSound;
    [SerializeField] SoundEvent dashSound;

    float stepTimer, airTime;
    bool wasGrounded = true;

    Rigidbody2D rb;
    PlayerAbilities abilities;
    float inputX, coyoteCounter, bufferCounter, dashTimer, dashCooldownTimer, knockbackTimer;
    bool canDash = true, canDoubleJump;
    bool inputLocked;
    float forcedMoveX;
    int facing = 1;
    float defaultGravity;
    Collider2D col;
    float wallJumpTimer, wallCoyote;
    int lastWallDir;

    /// <summary>Прыжок начат (true — двойной). Для анимаций.</summary>
    public event System.Action<bool> Jumped;
    public event System.Action DashStarted;
    public event System.Action WallJumped;
    /// <summary>Скользит по стене (прижат к ней в воздухе).</summary>
    public bool IsWallSliding { get; private set; }
    /// <summary>С какой стороны стена: 1 справа, -1 слева, 0 нет.</summary>
    public int WallDirection { get; private set; }
    public Vector2 Velocity => rb.linearVelocity;
    public float MoveInput => inputX;

    public bool IsGrounded { get; private set; }
    public bool IsDashing { get; private set; }
    public int Facing => facing;
    /// <summary>Отбрасывание: физикой управляет не игрок.</summary>
    public bool ControlLocked => knockbackTimer > 0;
    /// <summary>Игрок не может действовать (отбрасывание или переход между комнатами).</summary>
    public bool InputBlocked => inputLocked || ControlLocked;

    void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        abilities = GetComponent<PlayerAbilities>();
        col = GetComponent<Collider2D>();
        defaultGravity = rb.gravityScale;
    }

    void Update()
    {
        if (PauseMenu.IsPaused) return;
        knockbackTimer -= Time.deltaTime;
        dashCooldownTimer -= Time.deltaTime;
        wallJumpTimer -= Time.deltaTime;

        inputX = ControlLocked ? 0 : inputLocked ? forcedMoveX : GameInput.X; // кнопки — в GameInput
        if (inputX != 0 && !IsDashing) facing = (int)Mathf.Sign(inputX);

        IsGrounded = Physics2D.OverlapCircle(groundCheck.position, groundRadius, groundLayer);
        if (IsGrounded)
        {
            coyoteCounter = coyoteTime;
            canDash = true;
            canDoubleJump = true;
        }
        else coyoteCounter -= Time.deltaTime;

        UpdateWalls();
        UpdateMovementSounds();

        bufferCounter = GameInput.Down(GameAction.Jump) && !inputLocked ? jumpBufferTime : bufferCounter - Time.deltaTime;

        if (!IsDashing && !InputBlocked) HandleJump();

        if (GameInput.Down(GameAction.Dash) && CanStartDash()) StartDash();
        if (IsDashing && (dashTimer -= Time.deltaTime) <= 0) EndDash();

        if (IsWallSliding) facing = -WallDirection; // лицом от стены, как в кадрах скольжения
        transform.localScale = new Vector3(facing, 1, 1);
    }

    bool CanWallJump => wallJumpFromStart || Has(Ability.WallJump);

    int WallSide(int dir)
    {
        if (!col) return 0;
        Bounds b = col.bounds;
        var center = new Vector2(b.center.x + dir * (b.extents.x + wallCheckDistance * 0.5f), b.center.y);
        var size = new Vector2(wallCheckDistance, b.size.y * 0.6f);
        return Physics2D.OverlapBox(center, size, 0f, groundLayer) ? dir : 0;
    }

    void UpdateWalls()
    {
        WallDirection = WallSide(1) != 0 ? 1 : WallSide(-1) != 0 ? -1 : 0;
        bool pressing = WallDirection != 0 && Mathf.Sign(inputX) == WallDirection && Mathf.Abs(inputX) > 0.1f;
        IsWallSliding = CanWallJump && !IsGrounded && !IsDashing && !ControlLocked && pressing && rb.linearVelocity.y <= 0.5f;
        if (IsWallSliding)
        {
            wallCoyote = 0.12f;
            lastWallDir = WallDirection;
            canDash = true;         // как в метроидваниях: стена восстанавливает рывок и двойной прыжок
            canDoubleJump = true;
        }
        else wallCoyote -= Time.deltaTime;
    }

    void UpdateMovementSounds()
    {
        // Приземление — только после заметного полёта, а не каждой кочки
        if (IsGrounded && !wasGrounded && airTime > 0.2f) AudioManager.Play(landSound, transform.position);
        airTime = IsGrounded ? 0 : airTime + Time.deltaTime;
        wasGrounded = IsGrounded;

        // Шаги
        if (IsGrounded && !IsDashing && Mathf.Abs(inputX) > 0.1f)
        {
            stepTimer -= Time.deltaTime;
            if (stepTimer <= 0)
            {
                AudioManager.Play(footstepSound, transform.position);
                stepTimer = footstepInterval;
            }
        }
        else stepTimer = 0; // первый шаг звучит сразу, как начали идти
    }

    void HandleJump()
    {
        if (bufferCounter > 0)
        {
            if (wallCoyote > 0 && !IsGrounded && CanWallJump)
            {
                rb.linearVelocity = new Vector2(-lastWallDir * wallJumpForce.x, wallJumpForce.y);
                facing = -lastWallDir;
                wallJumpTimer = wallJumpLock;
                wallCoyote = 0;
                bufferCounter = 0;
                AudioManager.Play(wallJumpSound ? wallJumpSound : jumpSound, transform.position);
                WallJumped?.Invoke();
            }
            else if (coyoteCounter > 0)
            {
                SetVerticalVelocity(jumpForce);
                bufferCounter = 0;
                coyoteCounter = 0;
                AudioManager.Play(jumpSound, transform.position);
                Jumped?.Invoke(false);
            }
            else if (canDoubleJump && Has(Ability.DoubleJump))
            {
                SetVerticalVelocity(doubleJumpForce);
                bufferCounter = 0;
                canDoubleJump = false;
                AudioManager.Play(doubleJumpSound ? doubleJumpSound : jumpSound, transform.position);
                Jumped?.Invoke(true);
            }
        }

        // Отпустил кнопку раньше — прыжок ниже
        if (GameInput.Up(GameAction.Jump) && rb.linearVelocity.y > 0)
            SetVerticalVelocity(rb.linearVelocity.y * jumpCutMultiplier);
    }

    void FixedUpdate()
    {
        if (IsDashing || ControlLocked) return;
        // Физика добавит гравитацию за шаг уже после этой строки — учитываем её, чтобы предел был настоящим (2.4 по стене, как в превью)
        float gravityStep = -Physics2D.gravity.y * rb.gravityScale * Time.fixedDeltaTime;
        float vy = Mathf.Max(rb.linearVelocity.y, (IsWallSliding ? -wallSlideSpeed : -maxFallSpeed) + gravityStep);
        float vx = inputX * moveSpeed;
        // сразу после толчка от стены импульс плавно передаётся обратно игроку
        if (wallJumpTimer > 0) vx = Mathf.Lerp(rb.linearVelocity.x, vx, 1 - wallJumpTimer / wallJumpLock);
        rb.linearVelocity = new Vector2(vx, vy);
    }

    bool CanStartDash() =>
        Has(Ability.Dash) && canDash && dashCooldownTimer <= 0 && !IsDashing && !InputBlocked;

    void StartDash()
    {
        IsDashing = true;
        canDash = false;
        AudioManager.Play(dashSound, transform.position);
        dashTimer = dashDuration;
        dashCooldownTimer = dashCooldown;
        rb.gravityScale = 0;
        rb.linearVelocity = new Vector2(facing * dashSpeed, 0);
        DashStarted?.Invoke();
    }

    void EndDash()
    {
        IsDashing = false;
        rb.gravityScale = defaultGravity;
        rb.linearVelocity = new Vector2(rb.linearVelocity.x * 0.3f, 0);
    }

    bool Has(Ability a) => abilities != null && abilities.Has(a);

    void SetVerticalVelocity(float vy) => rb.linearVelocity = new Vector2(rb.linearVelocity.x, vy);

    /// <summary>Отскок вверх после удара вниз по врагу (pogo).</summary>
    public void Bounce(float force)
    {
        SetVerticalVelocity(force);
        canDash = true;
        canDoubleJump = true;
    }

    /// <summary>
    /// Забрать управление у игрока (переходы, катсцены).
    /// forcedX — куда персонаж сам идёт в это время (-1, 0, 1).
    /// </summary>
    public void LockInput(bool locked, float forcedX = 0)
    {
        inputLocked = locked;
        forcedMoveX = forcedX;
        if (locked) bufferCounter = 0;
    }

    public void SetFacing(int dir) { if (dir != 0) facing = dir > 0 ? 1 : -1; }

    /// <summary>Мгновенно переместить игрока (без интерполяции).</summary>
    public void Teleport(Vector2 position, Vector2 velocity = default)
    {
        if (IsDashing) EndDash();
        knockbackTimer = 0;
        rb.position = position;
        transform.position = position;
        rb.linearVelocity = velocity;
    }

    /// <summary>Отбрасывание с кратковременной потерей управления.</summary>
    public void ApplyKnockback(Vector2 velocity, float duration)
    {
        if (IsDashing) EndDash();
        rb.linearVelocity = velocity;
        knockbackTimer = duration;
    }

    void OnDrawGizmosSelected()
    {
        if (groundCheck) Gizmos.DrawWireSphere(groundCheck.position, groundRadius);
    }
}
