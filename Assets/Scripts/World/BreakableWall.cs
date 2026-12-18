using System.Collections;
using UnityEngine;

/// <summary>
/// Корневая дверь. Ломается ударами только с одной стороны — так открываются короткие пути:
/// игрок проходит длинный круг, выходит к двери «с той стороны» и навсегда соединяет её с началом.
/// С другой стороны удары высекают искры и отбрасывают героя, дверь цела.
/// Режим Sealed — печать за боссом: не ломается, исчезает, когда босс побеждён.
/// Открытые двери запоминаются в сохранении.
/// </summary>
[RequireComponent(typeof(Collider2D))]
public class BreakableWall : MonoBehaviour, IDamageable
{
    public enum Side { Right, Left, Any, Sealed }

    [Tooltip("С какой стороны дверь можно сломать (откуда должен бить игрок)")]
    [SerializeField] Side breakableFrom = Side.Right;
    [SerializeField] int hits = 3;
    [Tooltip("Уникальный id для сохранения. Пусто — дверь не запоминается")]
    [SerializeField] string id;
    [Tooltip("Для Sealed: id босса, после победы над которым печать спадает")]
    [SerializeField] string bossId;

    [Header("Отклик")]
    [SerializeField] SpriteRenderer sprite;
    [SerializeField] SoundEvent hitSound;
    [SerializeField] SoundEvent blockedSound;
    [SerializeField] SoundEvent breakSound;
    [SerializeField] float shakeAmount = 0.08f;

    Collider2D col;
    Vector3 basePos;
    int hp;

    void Awake()
    {
        col = GetComponent<Collider2D>();
        if (!sprite) sprite = GetComponentInChildren<SpriteRenderer>();
        basePos = transform.position;
        hp = hits;
    }

    void OnEnable() => GameEvents.OnBossDefeated += HandleBossDefeated;
    void OnDisable() => GameEvents.OnBossDefeated -= HandleBossDefeated;

    void Start()
    {
        bool saved = !string.IsNullOrEmpty(id) && SaveSystem.Data.openedWalls.Contains(id);
        bool bossDown = breakableFrom == Side.Sealed && !string.IsNullOrEmpty(bossId) && SaveSystem.Data.defeatedBosses.Contains(bossId);
        if (saved || bossDown) gameObject.SetActive(false);
    }

    /// <param name="hitDirection">от атакующего к двери: x &lt; 0 — удар пришёл справа</param>
    public void TakeDamage(int amount, Vector2 hitDirection)
    {
        bool fromRight = hitDirection.x < 0f;
        bool allowed = breakableFrom switch
        {
            Side.Right => fromRight,
            Side.Left => !fromRight,
            Side.Any => true,
            _ => false,
        };
        StopAllCoroutines();
        if (!allowed)
        {
            AudioManager.Play(blockedSound, transform.position);
            StartCoroutine(Shake(shakeAmount * 0.4f));
            return;
        }
        hp -= Mathf.Max(1, amount);
        AudioManager.Play(hitSound, transform.position);
        if (hp > 0) { StartCoroutine(Shake(shakeAmount)); return; }
        Open(true);
    }

    void HandleBossDefeated(string defeated)
    {
        if (breakableFrom == Side.Sealed && defeated == bossId) Open(false);
    }

    public void Open(bool broken)
    {
        if (!string.IsNullOrEmpty(id) && !SaveSystem.Data.openedWalls.Contains(id))
        {
            SaveSystem.Data.openedWalls.Add(id);
            SaveSystem.Save();
        }
        col.enabled = false;
        if (broken) AudioManager.Play(breakSound, transform.position);
        StopAllCoroutines();
        StartCoroutine(Vanish(broken ? 0.35f : 0.8f));
    }

    IEnumerator Shake(float amount)
    {
        for (float t = 0; t < 0.15f; t += Time.deltaTime)
        {
            transform.position = basePos + (Vector3)(Random.insideUnitCircle * amount * (1 - t / 0.15f));
            yield return null;
        }
        transform.position = basePos;
    }

    IEnumerator Vanish(float time)
    {
        Vector3 s0 = transform.localScale;
        for (float t = 0; t < time; t += Time.deltaTime)
        {
            float k = t / time;
            if (sprite) sprite.color = new Color(1, 1, 1, 1 - k);
            transform.localScale = new Vector3(s0.x, s0.y * (1 - 0.3f * k), s0.z);
            yield return null;
        }
        gameObject.SetActive(false);
    }
}
