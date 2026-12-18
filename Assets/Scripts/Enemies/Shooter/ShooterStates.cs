/// <summary>Ждёт, пока игрок окажется в зоне видимости.</summary>
public class ShooterIdleState : IState
{
    readonly ShooterEnemy e;
    public ShooterIdleState(ShooterEnemy enemy) => e = enemy;

    public void Enter() { }

    public void Tick()
    {
        if (!e.Notices(e.Data.detectRange)) return;
        if (e.TurnsToPlayer) e.FaceTowards(e.Player.position.x);
        e.ChangeState(e.WindUp);
    }

    public void FixedTick() { }
    public void Exit() { }
}

/// <summary>Замах: мигает, следит за игроком, по окончании стреляет.</summary>
public class ShooterWindUpState : IState
{
    readonly ShooterEnemy e;
    float timer;

    public ShooterWindUpState(ShooterEnemy enemy) => e = enemy;

    public void Enter()
    {
        timer = 0;
        e.TriggerAnim("WindUp");
        e.PlayWindUpSound();
    }

    public void Tick()
    {
        timer += UnityEngine.Time.deltaTime;
        e.SetWindUpVisual(timer);
        if (e.TurnsToPlayer && e.Player) e.FaceTowards(e.Player.position.x);

        if (timer >= e.WindUpTime)
        {
            e.TriggerAnim("Shoot");
            e.Shoot();
            e.ChangeState(e.Cooldown);
        }
    }

    public void FixedTick() { }
    public void Exit() => e.ResetVisual();
}

/// <summary>Перезарядка после выстрела.</summary>
public class ShooterCooldownState : IState
{
    readonly ShooterEnemy e;
    float timer;

    public ShooterCooldownState(ShooterEnemy enemy) => e = enemy;

    public void Enter() => timer = 0;

    public void Tick()
    {
        timer += UnityEngine.Time.deltaTime;
        if (timer >= e.CooldownTime) e.ChangeState(e.Idle);
    }

    public void FixedTick() { }
    public void Exit() { }
}
