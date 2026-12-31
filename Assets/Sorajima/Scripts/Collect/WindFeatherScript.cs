using System.Collections;
using UnityEngine;

/// <summary>
/// 島のあちこちに浮いている風の羽根。主人公が触れると、数が1つ増えて消える。<br/>
/// 複製して置くだけで増やせる。オブジェクトの名前で保存するため、同じ名前にはしないこと。
/// </summary>
// 触れたことを知るために、IsTrigger の当たり判定が必要
[RequireComponent(typeof(SphereCollider))]
public class WindFeatherScript : MonoBehaviour
{
    [Header("羽根の見た目をアタッチ")]
    [SerializeField] private Transform model;

    [Header("目印の光の柱をアタッチ")]
    [SerializeField] private GameObject beam;

    [Header("1秒に何度回るか")]
    [SerializeField] private float turnSpeed = 70f;

    [Header("上下に何m揺れるか")]
    [SerializeField] private float swingHeight = 0.18f;

    [Header("取った後、何秒で主人公に吸い込まれるか")]
    [SerializeField] private float collectTime = 0.7f;

    private bool wasCollected;      // もう取ったか

    private void Start()
    {
        if (model == null || beam == null)
        {
            Debug.LogError("[Unassigned] WindFeatherScript に未割り当ての項目があります。", this);
            enabled = false;
            return;
        }

        // 前回までに取った羽根は、最初から出さない
        if (SaveDataManager.Data.Feathers.Contains(name)) gameObject.SetActive(false);
    }

    private void Update()
    {
        if (wasCollected) return;

        model.Rotate(0f, turnSpeed * Time.deltaTime, 0f, Space.World);
        // 置いた場所ごとに、揺れるタイミングをずらす
        model.localPosition = Vector3.up * (Mathf.Sin(Time.time * 1.8f + transform.position.x) * swingHeight);
    }

    private void OnTriggerEnter(Collider other)
    {
        if (wasCollected || !enabled) return;
        if (!other.CompareTag("Player")) return;
        if (FeatherManagerScript.Instance == null) return;

        wasCollected = true;
        beam.SetActive(false);
        FeatherManagerScript.Instance.Collect(name);
        StartCoroutine(CollectCoroutine(other.transform));
    }

    /// <summary> 羽根が主人公の周りを回りながら吸い込まれ、終わると消える </summary>
    private IEnumerator CollectCoroutine(Transform player)
    {
        Vector3 startOffset = model.position - player.position;
        Vector3 startScale = model.localScale;

        for (float time = 0f; time < collectTime; time += Time.deltaTime)
        {
            float rate = time / collectTime;
            // 一度ふわっと上がってから、胸に吸い込まれる
            Vector3 offset = Vector3.Lerp(startOffset, Vector3.up, rate * rate) + Vector3.up * Mathf.Sin(rate * Mathf.PI);
            model.position = player.position + Quaternion.Euler(0f, rate * 300f, 0f) * offset;
            model.Rotate(0f, 900f * Time.deltaTime, 0f, Space.World);
            model.localScale = startScale * (1f - rate * rate * rate);
            yield return null;
        }

        gameObject.SetActive(false);
    }

    private void OnDrawGizmos()
    {
        // 緑 ＝ 触れると取れる範囲
        if (!TryGetComponent<SphereCollider>(out var area)) return;
        Gizmos.color = Color.green;
        Gizmos.DrawWireSphere(transform.position + area.center, area.radius);
    }
}
