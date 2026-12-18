using System.Collections.Generic;
using UnityEngine;

public enum Ability
{
    Dash,
    DoubleJump,
    WallJump   // добавлять только в конец: сохранения хранят номера
}

/// <summary>Какие способности открыты у игрока. Сохраняется через SaveSystem.</summary>
public class PlayerAbilities : MonoBehaviour
{
    [Tooltip("Способности, открытые с начала (для отладки)")]
    [SerializeField] List<Ability> startAbilities = new();

    readonly HashSet<Ability> unlocked = new();

    void Awake()
    {
        foreach (var a in startAbilities) unlocked.Add(a);
        foreach (var a in SaveSystem.Data.abilities) unlocked.Add(a);
    }

    public bool Has(Ability a) => unlocked.Contains(a);

    public void Unlock(Ability a)
    {
        if (!unlocked.Add(a)) return;
        if (!SaveSystem.Data.abilities.Contains(a)) SaveSystem.Data.abilities.Add(a);
        GameEvents.AbilityUnlocked(a);
    }
}
