using UnityEngine;

/// <summary> 主人公の体力（ハート）を持つ。0 になった時にどうなるかは、減らした側が IsDead を見て決める </summary>
public class PlayerHealthScript : MonoBehaviour
{
    [Header("ハートの最大の数")]
    [SerializeField] private int maxHealth = 5;

    [Header("何秒ごとにハートが1つ回復するか。0 にすると、自然には回復しない")]
    [SerializeField] private float recoverInterval = 15f;

    private float recoverTimer;     // 次に回復するまでの残り時間

    public int MaxHealth => maxHealth;
    public int Health { get; private set; }
    public bool IsDead => Health <= 0;

    private void Awake()
    {
        Health = maxHealth;
    }

    private void Update()
    {
        // ハートがなくなった後の回復は、最初の場所へ戻す側に任せる
        if (recoverInterval <= 0f || IsDead || Health >= maxHealth) return;

        recoverTimer -= Time.deltaTime;
        if (recoverTimer > 0f) return;

        recoverTimer = recoverInterval;
        Health++;
    }

    /// <summary> ハートが damage 個減る。0 より下にはならない。自然に回復するまでの時間も、最初から数え直しになる </summary>
    public void TakeDamage(int damage)
    {
        if (IsDead || damage <= 0) return;

        recoverTimer = recoverInterval;

        Health = Mathf.Max(0, Health - damage);
        Debug.Log($"[Player] ハートが減りました : 残り {Health} / {maxHealth}");
    }

    /// <summary> ハートの数が value になる。セーブデータの続きから始める時に使う。0 にはならない </summary>
    public void SetHealth(int value)
    {
        Health = Mathf.Clamp(value, 1, maxHealth);
        recoverTimer = recoverInterval;
    }

    /// <summary> ハートが amount 個戻る。最大の数より多くはならない </summary>
    public void Recover(int amount)
    {
        if (!IsDead) Health = Mathf.Min(maxHealth, Health + amount);
    }

    /// <summary> ハートが全て戻る </summary>
    public void RecoverAll()
    {
        Health = maxHealth;
    }
}
