using UnityEngine;

/// <summary>
/// 雲海の板をカメラの真下に置き続ける。<br/>
/// 雲の模様はワールド座標で決まるので、板が動いても模様は動いて見えない。
/// </summary>
public class CloudSeaScript : MonoBehaviour
{
    [Header("カメラをアタッチ")]
    [SerializeField] private Transform cameraTransform;

    [Header("板を何mの刻みで動かすか。板のマス目の大きさに合わせると、雲の形が揺れない")]
    [SerializeField] private float snapSize = 25f;

    private void Start()
    {
        if (cameraTransform == null)
        {
            Debug.LogError("[Unassigned] cameraTransform が割り当てられていません。", this);
            enabled = false;
        }
    }

    private void LateUpdate()
    {
        float x = Mathf.Round(cameraTransform.position.x / snapSize) * snapSize;
        float z = Mathf.Round(cameraTransform.position.z / snapSize) * snapSize;
        transform.position = new Vector3(x, transform.position.y, z);
    }
}
