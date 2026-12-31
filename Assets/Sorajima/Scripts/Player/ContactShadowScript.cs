using UnityEngine;

/// <summary>
/// 両足と体の真下の地面に、ぼけた影を置く。足が地面から離れるほど薄くなる。<br/>
/// 体の影は高く跳んでも少し残るため、着地する場所の目印にもなる。
/// </summary>
// 骨が動き終わった後の、足の位置に合わせるため
[DefaultExecutionOrder(50)]
public class ContactShadowScript : MonoBehaviour
{
    [Header("主人公の一番上の親をアタッチ")]
    [SerializeField] private Transform player;

    [Header("右足の骨をアタッチ")]
    [SerializeField] private Transform rightFoot;

    [Header("左足の骨をアタッチ")]
    [SerializeField] private Transform leftFoot;

    // 影の設定
    [Header("右足の影をアタッチ")]
    [SerializeField] private Renderer rightFootShadow;

    [Header("左足の影をアタッチ")]
    [SerializeField] private Renderer leftFootShadow;

    [Header("体の影をアタッチ")]
    [SerializeField] private Renderer bodyShadow;

    [Header("足の影の濃さ（0〜1）")]
    [SerializeField] private float footStrength = 0.85f;

    [Header("体の影の濃さ（0〜1）")]
    [SerializeField] private float bodyStrength = 0.45f;

    [Header("足が地面から何m離れると、足の影が消えるか")]
    [SerializeField] private float footFadeHeight = 0.22f;

    [Header("体が地面から何m離れると、体の影が消えるか")]
    [SerializeField] private float bodyFadeHeight = 6f;

    private const float AnkleHeight = 0.085f;       // 足首の骨から、足の裏までの高さ
    private const float SoleCenter = 0.035f;        // 足首から、靴底の中心までの前後のずれ
    private const float GroundOffset = 0.012f;      // 影を地面から浮かせる高さ
    private static readonly int StrengthId = Shader.PropertyToID("_Strength");

    private MaterialPropertyBlock block;

    private void Start()
    {
        block = new MaterialPropertyBlock();
        if (player != null && rightFoot != null && leftFoot != null && rightFootShadow != null && leftFootShadow != null && bodyShadow != null) return;

        Debug.LogError("[Unassigned] ContactShadowScript に未割り当ての項目があります。", this);
        enabled = false;
    }

    private void LateUpdate()
    {
        PlaceShadow(rightFootShadow, rightFoot.position + rightFoot.forward * SoleCenter, rightFoot.forward, AnkleHeight, footFadeHeight, footStrength);
        PlaceShadow(leftFootShadow, leftFoot.position + leftFoot.forward * SoleCenter, leftFoot.forward, AnkleHeight, footFadeHeight, footStrength);
        PlaceShadow(bodyShadow, player.position, player.forward, 0f, bodyFadeHeight, bodyStrength);
    }

    /// <summary> position の真下の地面に影が張り付く。soleHeight は、position がもともと地面からどれだけ高いか </summary>
    private void PlaceShadow(Renderer shadow, Vector3 position, Vector3 forward, float soleHeight, float fadeHeight, float strength)
    {
        // 坂に少しめり込んだ足からでも地面を見つけられるように、上から調べる
        const float StartHeight = 0.4f;
        bool hasGround = Physics.Raycast(position + Vector3.up * StartHeight, Vector3.down, out RaycastHit hit,
            StartHeight + soleHeight + fadeHeight, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);

        shadow.enabled = hasGround;
        if (!hasGround) return;

        Vector3 groundForward = Vector3.ProjectOnPlane(forward, hit.normal);
        if (groundForward.sqrMagnitude < 0.0001f) groundForward = Vector3.ProjectOnPlane(player.forward, hit.normal);
        shadow.transform.SetPositionAndRotation(hit.point + hit.normal * GroundOffset, Quaternion.LookRotation(groundForward, hit.normal));

        float height = Mathf.Max(0f, position.y - hit.point.y - soleHeight);
        float rate = 1f - Mathf.Clamp01(height / fadeHeight);
        block.SetFloat(StrengthId, strength * rate * rate);
        shadow.SetPropertyBlock(block);
    }
}
