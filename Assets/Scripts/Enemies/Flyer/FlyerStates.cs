using UnityEngine;

/// <summary>Висит у дома и покачивается вверх-вниз, ждёт игрока.</summary>
public class FlyerIdleState : IState
{
    readonly FlyerEnemy e;
    public FlyerIdleState(FlyerEnemy enemy) => e = enemy;

    public void Enter() { }

    public void Tick()
    {
        if (e.Notices(e.Data.detectRange)) e.ChangeState(e.Chase);
    }

    public void FixedTick()
    {
        Vector2 bob = Vector2.up * Mathf.Sin(Time.time * e.BobSpeed) * e.BobAmplitude;
        e.FlyTowards(e.Home + bob, e.Data.patrolSpeed);
    }

    public void Exit() { }
}

/// <summary>Летит к игроку. Если игрок долго не виден или слишком далеко — домой.</summary>
public class FlyerChaseState : IState
{
    readonly FlyerEnemy e;
    float lostTimer;

    public FlyerChaseState(FlyerEnemy enemy) => e = enemy;

    public void Enter()
    {
        lostTimer = 0;
        e.PlayAlert();
    }

    public void Tick()
    {
        lostTimer = e.CanSeePlayer() ? 0 : lostTimer + Time.deltaTime;

        bool tooFarFromHome = Vector2.Distance(e.transform.position, e.Home) > e.Data.loseRange * 1.5f;
        if (e.DistanceToPlayer > e.Data.loseRange || lostTimer > e.MemoryTime || tooFarFromHome)
            e.ChangeState(e.Return);
    }

    public void FixedTick()
    {
        if (!e.Player) return;
        // Целится чуть выше центра игрока — так атака выглядит как пикирование
        e.FlyTowards((Vector2)e.Player.position + Vector2.up * 0.5f, e.Data.chaseSpeed);
    }

    public void Exit() { }
}

/// <summary>Возвращается домой; по пути может снова заметить игрока.</summary>
public class FlyerReturnState : IState
{
    readonly FlyerEnemy e;
    public FlyerReturnState(FlyerEnemy enemy) => e = enemy;

    public void Enter() { }

    public void Tick()
    {
        float fromHome = Vector2.Distance(e.transform.position, e.Home);
        // Снова в погоню — только если уже недалеко от дома, иначе будет метаться
        if (fromHome < e.Data.loseRange && e.Notices(e.Data.detectRange)) { e.ChangeState(e.Chase); return; }
        if (fromHome < 0.3f) e.ChangeState(e.Idle);
    }

    public void FixedTick() => e.FlyTowards(e.Home, e.Data.patrolSpeed);

    public void Exit() { }
}
