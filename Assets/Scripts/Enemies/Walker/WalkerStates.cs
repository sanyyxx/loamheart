/// <summary>Патруль: ходит туда-сюда, разворачивается у стен и обрывов.</summary>
public class PatrolState : IState
{
    readonly WalkerEnemy e;
    public PatrolState(WalkerEnemy enemy) => e = enemy;

    public void Enter() { }

    public void Tick()
    {
        if (e.Notices(e.Data.detectRange)) e.ChangeState(e.Chase);
    }

    public void FixedTick()
    {
        if (e.BlockedAhead()) e.Turn();
        e.Move(e.Data.patrolSpeed);
    }

    public void Exit() { }
}

/// <summary>Погоня: бежит к игроку, но не прыгает с обрывов.</summary>
public class ChaseState : IState
{
    readonly WalkerEnemy e;
    public ChaseState(WalkerEnemy enemy) => e = enemy;

    public void Enter() => e.PlayAlert();

    public void Tick()
    {
        if (e.DistanceToPlayer > e.Data.loseRange) { e.ChangeState(e.Patrol); return; }
        e.FaceTowards(e.Player.position.x);
    }

    public void FixedTick()
    {
        e.Move(e.BlockedAhead() ? 0 : e.Data.chaseSpeed);
    }

    public void Exit() { }
}
