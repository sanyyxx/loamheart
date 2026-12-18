using System;

/// <summary>
/// Шина событий (паттерн Observer). Системы не знают друг о друге напрямую:
/// UI подписывается на здоровье, звук — на удары и т.д.
/// </summary>
public static class GameEvents
{
    public static event Action<int, int> OnHealthChanged;   // текущее, максимум
    public static event Action<int, int> OnEnergyChanged;   // текущее, максимум
    public static event Action<int> OnEnemyHit;             // сколько энергии дать
    public static event Action OnPlayerDied;
    public static event Action<Ability> OnAbilityUnlocked;
    public static event Action OnGameSaved;
    public static event Action<string, int, int> OnBossFightStarted; // имя, здоровье, максимум
    public static event Action<int, int> OnBossHealthChanged;        // текущее, максимум
    public static event Action<string> OnBossDefeated;               // id босса
    public static event Action<string, string> OnZoneEntered;        // название, подзаголовок

    public static void HealthChanged(int cur, int max) => OnHealthChanged?.Invoke(cur, max);
    public static void EnergyChanged(int cur, int max) => OnEnergyChanged?.Invoke(cur, max);
    public static void EnemyHit(int energy) => OnEnemyHit?.Invoke(energy);
    public static void PlayerDied() => OnPlayerDied?.Invoke();
    public static void AbilityUnlocked(Ability a) => OnAbilityUnlocked?.Invoke(a);
    public static void GameSaved() => OnGameSaved?.Invoke();
    public static void BossFightStarted(string name, int cur, int max) => OnBossFightStarted?.Invoke(name, cur, max);
    public static void BossHealthChanged(int cur, int max) => OnBossHealthChanged?.Invoke(cur, max);
    public static void BossDefeated(string id) => OnBossDefeated?.Invoke(id);
    public static void ZoneEntered(string name, string subtitle) => OnZoneEntered?.Invoke(name, subtitle);
}
