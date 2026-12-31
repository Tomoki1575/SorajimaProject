using UnityEngine;

/// <summary> 近づいてボタンを押すと、何かが起きる物の土台。人や荷物は、これを受け継いで作る </summary>
public abstract class InteractableScript : MonoBehaviour
{
    [Header("主人公が何mまで近づくと、ボタンを押せるか")]
    [SerializeField] private float reach = 2.6f;

    public float Reach => reach;

    /// <summary> ボタンの横に出す言葉（「話す」など）。空の時は、今は何もできない </summary>
    public abstract string ActionName { get; }

    /// <summary> ボタンが押された時に、PlayerInteractScript から呼ばれる </summary>
    public abstract void Interact(Transform player);

    protected virtual void OnDrawGizmosSelected()
    {
        // 黄色 ＝ ボタンを押せる範囲
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(transform.position, reach);
    }
}
