using UnityEngine;

/// <summary> 主人公が初めて範囲に入ると、画面に場所の名前を出す。見つけたことはセーブデータに残り、次からは出ない </summary>
// 範囲に入ったことを知るために、IsTrigger の当たり判定が必要
[RequireComponent(typeof(SphereCollider))]
public class PlaceNameTriggerScript : MonoBehaviour
{
    [Header("画面に出す場所の名前")]
    [SerializeField] private string placeName = "名前のない場所";

    private bool wasFound;      // もう見つけたか

    private void Start()
    {
        wasFound = SaveDataManager.Data.Places.Contains(name);
    }

    private void OnTriggerEnter(Collider other)
    {
        if (wasFound) return;
        if (!other.CompareTag("Player")) return;
        if (PlaceNameUIScript.Instance == null) return;

        wasFound = true;
        SaveDataManager.Data.Places.Add(name);
        PlaceNameUIScript.Instance.Show(placeName);
    }

    private void OnDrawGizmos()
    {
        // 水色 ＝ 名前が出る範囲
        if (!TryGetComponent<SphereCollider>(out var area)) return;
        Gizmos.color = Color.cyan;
        Gizmos.DrawWireSphere(transform.position + area.center, area.radius);
    }
}
