using UnityEngine;

/// <summary>
/// 走る・滑空するための体力（スタミナ）を持つ。<br/>
/// 自分では減りも増えもしない。PlayerMoveScript が動きに合わせて Use・UseAtOnce・Recover を呼ぶ。
/// </summary>
public class PlayerStaminaScript : MonoBehaviour
{
    [Header("スタミナの最大値（風の羽根を集める前）")]
    [SerializeField] private float maxStamina = 100f;

    [Header("地上で1秒にどれだけ回復するか")]
    [SerializeField] private float recoverSpeed = 35f;

    private float stamina;      // 今のスタミナ
    private float bonus;        // 風の羽根で増えた分

    /// <summary> 風の羽根で増えた分も含めた、スタミナの最大値 </summary>
    public float MaxStamina => maxStamina + bonus;

    /// <summary> 使い切って息切れしているか。満タンに戻るまで true のまま </summary>
    public bool IsExhausted { get; private set; }

    public bool IsFull => stamina >= MaxStamina;

    /// <summary> 最大値に対する、今のスタミナの割合（0〜1） </summary>
    public float Rate => stamina / MaxStamina;

    private void Awake()
    {
        stamina = MaxStamina;
    }

    /// <summary> 最大値が、元の値より amount だけ大きくなる。前に増やした分は置きかわる。今のスタミナは、増えた分だけ一緒に増える </summary>
    public void SetBonus(float amount)
    {
        stamina = Mathf.Clamp(stamina + amount - bonus, 0f, maxStamina + amount);
        bonus = amount;
    }

    /// <summary> 1秒あたり costPerSecond の速さで減る。0 になると息切れし、満タンに戻るまで走れず滑空もできない </summary>
    public void Use(float costPerSecond)
    {
        stamina = Mathf.Max(0f, stamina - costPerSecond * Time.deltaTime);
        if (stamina <= 0f) IsExhausted = true;
    }

    /// <summary> amount が1回で全部減る。足りなくても失敗はせず、0 になって息切れする </summary>
    public void UseAtOnce(float amount)
    {
        stamina = Mathf.Max(0f, stamina - amount);
        if (stamina <= 0f) IsExhausted = true;
    }

    /// <summary> 1フレーム分だけ回復する。満タンになると息切れも治る </summary>
    public void Recover()
    {
        stamina = Mathf.Min(MaxStamina, stamina + recoverSpeed * Time.deltaTime);
        if (IsFull) IsExhausted = false;
    }

    /// <summary> 一気に満タンになり、息切れも治る </summary>
    public void RecoverAll()
    {
        stamina = MaxStamina;
        IsExhausted = false;
    }
}
