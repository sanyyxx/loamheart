using UnityEngine;

/// <summary>
/// Наземный враг: патрулирует, разворачиваясь у стен и обрывов;
/// замечает игрока — бежит к нему; теряет из виду — возвращается к патрулю.
/// </summary>
public class WalkerEnemy : EnemyBase
{
    [Header("Сенсоры")]
    [SerializeField] Transform edgeCheck;   // точка чуть впереди и ниже ног
    [SerializeField] float wallCheckDistance = 0.6f;

    public PatrolState Patrol { get; private set; }
    public ChaseState Chase { get; private set; }

    protected override void Awake()
    {
        base.Awake();
        Patrol = new PatrolState(this);
        Chase = new ChaseState(this);
    }

    protected override void Start()
    {
        base.Start();
        fsm.ChangeState(Patrol);
    }

    public void ChangeState(IState s) => fsm.ChangeState(s);

    /// <summary>Впереди стена или обрыв?</summary>
    public bool BlockedAhead()
    {
        Vector2 dir = new(Facing, 0);
        bool wall = Physics2D.Raycast(transform.position, dir, wallCheckDistance, groundLayer);
        bool ground = !edgeCheck || Physics2D.Raycast(edgeCheck.position, Vector2.down, 0.5f, groundLayer);
        return wall || !ground;
    }

    public void Turn() => Facing = -Facing;

    public void Move(float speed) => Body.linearVelocity = new Vector2(Facing * speed, Body.linearVelocity.y);

    void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.yellow;
        Gizmos.DrawLine(transform.position, transform.position + Vector3.right * transform.localScale.x * wallCheckDistance);
        if (edgeCheck) Gizmos.DrawLine(edgeCheck.position, edgeCheck.position + Vector3.down * 0.5f);
        if (data)
        {
            Gizmos.color = new Color(1, 0, 0, 0.3f);
            Gizmos.DrawWireSphere(transform.position, data.detectRange);
        }
    }
}
