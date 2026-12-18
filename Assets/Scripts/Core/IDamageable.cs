using UnityEngine;

/// <summary>Всё, что может получать урон: игрок, враги, разрушаемые объекты.</summary>
public interface IDamageable
{
    /// <param name="amount">Сколько урона.</param>
    /// <param name="hitDirection">Направление удара (от атакующего к цели).</param>
    void TakeDamage(int amount, Vector2 hitDirection);
}
