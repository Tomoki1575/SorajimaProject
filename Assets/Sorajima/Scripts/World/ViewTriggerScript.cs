using UnityEngine;

/// <summary> 主人公が初めて範囲に入ると、カメラが景色の方へゆっくり回る。見たことはセーブデータに残り、次からは回らない </summary>
// 見せたい向きは、このオブジェクトの青い矢印（Z軸）で決める。範囲に入ったことを知るために、IsTrigger の当たり判定が必要
[RequireComponent(typeof(SphereCollider))]
public class ViewTriggerScript : MonoBehaviour
{
    [Header("Main Camera の ThirdPersonCameraScript をアタッチ")]
    [SerializeField] private ThirdPersonCameraScript followCamera;

    [Header("上下の角度。小さいほど空が多く映る")]
    [SerializeField] private float pitch = 5f;

    [Header("向き終わるまでの、ゆっくりさ（秒）")]
    [SerializeField] private float smoothTime = 1.4f;

    private bool wasSeen;       // もう見せたか

    private void Start()
    {
        if (followCamera == null)
        {
            Debug.LogError("[Unassigned] followCamera が割り当てられていません。", this);
            enabled = false;
            return;
        }

        wasSeen = SaveDataManager.Data.Places.Contains(name);
    }

    private void OnTriggerEnter(Collider other)
    {
        if (wasSeen || !enabled) return;
        if (!other.CompareTag("Player")) return;

        wasSeen = true;
        SaveDataManager.Data.Places.Add(name);
        followCamera.TurnToView(transform.eulerAngles.y, pitch, smoothTime);
    }

    private void OnDrawGizmos()
    {
        // 黄色 ＝ カメラが回る範囲と、見せる向き
        if (!TryGetComponent<SphereCollider>(out var area)) return;
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(transform.position + area.center, area.radius);
        Gizmos.DrawRay(transform.position + Vector3.up, transform.forward * 8f);
    }
}
