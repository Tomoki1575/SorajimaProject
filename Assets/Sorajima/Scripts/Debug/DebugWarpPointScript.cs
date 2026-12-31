using UnityEngine;

/// <summary> デバッグメニューからワープできる場所。複製して置くだけで、メニューのボタンが増える。<br/>
/// 動く物の中に置くと、一緒に付いてくる </summary>
public class DebugWarpPointScript : MonoBehaviour
{
    [Header("メニューのボタンに出す名前")]
    [SerializeField] private string label = "新しい場所";

    public string Label => label;

    private void OnDrawGizmos()
    {
        // 赤紫 ＝ 立つ場所。線 ＝ 向く方向
        Gizmos.color = Color.magenta;
        Gizmos.DrawWireSphere(transform.position + Vector3.up * 0.9f, 0.9f);
        Gizmos.DrawRay(transform.position + Vector3.up * 0.9f, transform.forward * 2.5f);
    }
}
