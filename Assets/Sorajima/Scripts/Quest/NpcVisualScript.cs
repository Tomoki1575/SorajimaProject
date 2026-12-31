using UnityEngine;

/// <summary> 住人の骨を計算で動かし、息づかい・まばたき・主人公の方を見る動きを付ける </summary>
public class NpcVisualScript : MonoBehaviour
{
    [Header("胸の骨をアタッチ")]
    [SerializeField] private Transform chest;

    [Header("頭の骨をアタッチ")]
    [SerializeField] private Transform head;

    [Header("右のまぶたの骨をアタッチ")]
    [SerializeField] private Transform rightEyelid;

    [Header("左のまぶたの骨をアタッチ")]
    [SerializeField] private Transform leftEyelid;

    [Header("主人公が何mまで近づくと、顔を向けるか")]
    [SerializeField] private float lookDistance = 7f;

    private Transform player;
    private Quaternion chestRotation;
    private Quaternion headRotation;
    private Quaternion eyelidRotation;      // 目を開けている時の角度
    private float lookYaw;                  // 今、顔をどれだけ横に向けているか（度）
    private float bodyYaw;                  // 体が向かう角度
    private float blinkTimer;
    private float offset;                   // 全員が同じ動きにならないように、ずらす量

    private void Start()
    {
        if (chest == null || head == null || rightEyelid == null || leftEyelid == null)
        {
            Debug.LogError("[Unassigned] NpcVisualScript に未割り当ての項目があります。", this);
            enabled = false;
            return;
        }

        var move = FindAnyObjectByType<PlayerMoveScript>();
        player = move != null ? move.transform : null;
        chestRotation = chest.localRotation;
        headRotation = head.localRotation;
        eyelidRotation = rightEyelid.localRotation;
        bodyYaw = transform.eulerAngles.y;
        offset = Random.Range(0f, 10f);
        blinkTimer = Random.Range(1f, 4f);
    }

    private void Update()
    {
        float breath = Mathf.Sin((Time.time + offset) * 1.6f);
        chest.localRotation = chestRotation * Quaternion.Euler(breath * 1.2f, 0f, 0f);

        transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.Euler(0f, bodyYaw, 0f), 240f * Time.deltaTime);

        float targetYaw = Mathf.Sin((Time.time + offset) * 0.35f) * 12f;
        if (player != null && Vector3.Distance(player.position, transform.position) < lookDistance)
        {
            // 首が回りすぎないように、横は 60 度までにする
            Vector3 local = transform.InverseTransformPoint(player.position);
            targetYaw = Mathf.Clamp(Mathf.Atan2(local.x, local.z) * Mathf.Rad2Deg, -60f, 60f);
        }

        lookYaw = Mathf.Lerp(lookYaw, targetYaw, 1f - Mathf.Exp(-6f * Time.deltaTime));
        head.localRotation = headRotation * Quaternion.Euler(breath * -0.8f, lookYaw, 0f);
        UpdateBlink();
    }

    /// <summary> 体ごと主人公の方へ振り向く。話しかけられた時に呼ばれる </summary>
    public void LookAtPlayer()
    {
        if (player == null) return;

        Vector3 direction = player.position - transform.position;
        bodyYaw = Mathf.Atan2(direction.x, direction.z) * Mathf.Rad2Deg;
    }

    private void UpdateBlink()
    {
        const float BlinkTime = 0.14f;
        blinkTimer -= Time.deltaTime;
        if (blinkTimer < -BlinkTime) blinkTimer = Random.Range(2f, 5f);

        // メッシュは目を閉じた形で作ってあるため、0 度が閉じた状態になる
        Quaternion rotation = blinkTimer < 0f ? Quaternion.identity : eyelidRotation;
        rightEyelid.localRotation = rotation;
        leftEyelid.localRotation = rotation;
    }
}
