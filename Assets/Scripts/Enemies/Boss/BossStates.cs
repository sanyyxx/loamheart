using System;
using System.Collections;

/// <summary>Босс спит, пока игрок не войдёт на арену.</summary>
public class BossSleepState : IState
{
    public void Enter() { }
    public void Tick() { }
    public void FixedTick() { }
    public void Exit() { }
}

/// <summary>
/// Состояние, поведение которого — корутина (последовательность шагов во времени:
/// замах → атака → восстановление). Когда корутина закончилась, босс выбирает,
/// что делать дальше. Если состояние прервали (смена фазы, смерть) — корутина останавливается.
/// </summary>
public class BossRoutineState : IState
{
    readonly BossEnemy boss;
    readonly Func<IEnumerator> routine;
    bool done;

    public string Name { get; }

    public BossRoutineState(BossEnemy boss, string name, Func<IEnumerator> routine)
    {
        this.boss = boss;
        this.routine = routine;
        Name = name;
    }

    public void Enter()
    {
        done = false;
        boss.StartCoroutine(Run());
    }

    IEnumerator Run()
    {
        yield return routine();
        done = true;
    }

    public void Tick()
    {
        if (!done) return;
        done = false;
        boss.OnRoutineFinished(this);
    }

    public void FixedTick() { }

    public void Exit()
    {
        // Останавливаем и саму атаку, и вложенные корутины (замах и т.п.)
        boss.StopAllCoroutines();
        boss.ResetVisual();
    }
}
