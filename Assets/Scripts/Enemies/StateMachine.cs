/// <summary>Состояние конечного автомата (паттерн State).</summary>
public interface IState
{
    void Enter();
    void Tick();        // каждый кадр (Update)
    void FixedTick();   // физика (FixedUpdate)
    void Exit();
}

/// <summary>Простой конечный автомат: хранит текущее состояние и переключает его.</summary>
public class StateMachine
{
    public IState Current { get; private set; }

    public void ChangeState(IState next)
    {
        if (next == Current) return;
        Current?.Exit();
        Current = next;
        Current?.Enter();
    }

    public void Tick() => Current?.Tick();
    public void FixedTick() => Current?.FixedTick();
}
