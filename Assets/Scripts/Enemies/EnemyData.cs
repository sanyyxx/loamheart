using UnityEngine;

/// <summary>
/// Параметры врага в ScriptableObject: можно делать разные варианты врагов без кода.
/// Создать: ПКМ в Project → Create → Igra → Enemy Data.
/// </summary>
[CreateAssetMenu(menuName = "Igra/Enemy Data", fileName = "NewEnemyData")]
public class EnemyData : ScriptableObject
{
    [Header("Здоровье")]
    public int maxHealth = 3;
    public float knockbackForce = 6f;
    public float stunTime = 0.2f;

    [Header("Движение")]
    public float patrolSpeed = 2f;
    public float chaseSpeed = 4.5f;

    [Header("Обнаружение игрока")]
    public float detectRange = 6f;
    public float loseRange = 9f;

    [Header("Урон")]
    public int contactDamage = 1;
}
