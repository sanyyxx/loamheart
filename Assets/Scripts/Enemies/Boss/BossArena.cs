using UnityEngine;

/// <summary>
/// Арена босса. Игрок заходит в триггер → ворота закрываются, камера фиксируется
/// на арене, босс просыпается. Босс побеждён → ворота открываются, появляется награда,
/// победа сохраняется (босс больше не появится).
/// </summary>
[RequireComponent(typeof(Collider2D))]
public class BossArena : MonoBehaviour
{
    [SerializeField] BossEnemy boss;
    [Tooltip("Объекты-ворота: стоят выключенными, включаются на время боя. Слой Ground!")]
    [SerializeField] GameObject[] gates;
    [Tooltip("Что появится после победы (например, AbilityPickup)")]
    [SerializeField] GameObject[] rewards;
    [Tooltip("Границы камеры на время боя (RoomBounds с галочкой Is Arena). Необязательно")]
    [SerializeField] RoomBounds arenaBounds;

    [Header("Звук")]
    [SerializeField] AudioClip bossMusic;
    [SerializeField] SoundEvent gateSound;
    [Tooltip("Тишина после победы перед возвращением музыки зоны")]
    [SerializeField] float silenceAfterVictory = 3f;

    bool started;
    string bossId;

    void Reset() => GetComponent<Collider2D>().isTrigger = true;

    void OnEnable() => GameEvents.OnBossDefeated += HandleBossDefeated;
    void OnDisable() => GameEvents.OnBossDefeated -= HandleBossDefeated;

    void Start()
    {
        bossId = boss ? boss.Id : "";
        SetGates(false);

        bool alreadyDefeated = SaveSystem.Data.defeatedBosses.Contains(bossId);
        if (boss) boss.gameObject.SetActive(!alreadyDefeated);
        SetRewards(alreadyDefeated);
        if (alreadyDefeated) started = true; // повторно бой не начнётся
    }

    void OnTriggerEnter2D(Collider2D other)
    {
        if (started || !boss || !other.CompareTag("Player")) return;
        started = true;

        SetGates(true);
        AudioManager.Play(gateSound, transform.position);
        if (bossMusic) AudioManager.PlayOverrideMusic(bossMusic, 0.3f);
        if (arenaBounds) CameraFollow.SetArenaAll(arenaBounds);
        boss.StartFight();
    }

    void HandleBossDefeated(string id)
    {
        if (id != bossId) return;

        SetGates(false);
        SetRewards(true);
        CameraFollow.SetArenaAll(null);
        AudioManager.Play(gateSound, transform.position);
        if (bossMusic) StartCoroutine(VictoryMusic());

        if (!SaveSystem.Data.defeatedBosses.Contains(id)) SaveSystem.Data.defeatedBosses.Add(id);
        SaveSystem.Save();
    }

    /// <summary>Музыка босса обрывается → тишина → возвращается музыка зоны.</summary>
    System.Collections.IEnumerator VictoryMusic()
    {
        AudioManager.PlayOverrideMusic(null, 1.5f);
        yield return new WaitForSecondsRealtime(silenceAfterVictory);
        AudioManager.ClearOverrideMusic(4f);
    }

    void SetGates(bool closed)
    {
        foreach (var g in gates) if (g) g.SetActive(closed);
    }

    void SetRewards(bool visible)
    {
        foreach (var r in rewards) if (r) r.SetActive(visible);
    }
}
