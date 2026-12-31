using UnityEngine;

/// <summary> 敵の体を伸び縮みさせて、浮く・ためる・体当たりする・ひるむ・消える動きを付ける </summary>
[RequireComponent(typeof(EnemyScript))]
public class EnemyVisualScript : MonoBehaviour
{
    [Header("敵の体をアタッチ")]
    [SerializeField] private Transform model;

    [Header("足元の影をアタッチ")]
    [SerializeField] private GameObject shadow;

    [Header("力をためている時の、体の色")]
    [SerializeField] private Color windupColor = new Color(1.9f, 0.75f, 0.6f);

    [Header("剣が当たった時の、体の色")]
    [SerializeField] private Color hurtColor = new Color(2.6f, 2.6f, 2.6f);

    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

    private EnemyScript enemy;
    private Renderer bodyRenderer;
    private MaterialPropertyBlock block;
    private Vector3 startPosition;
    private float offset;       // 全員が同じ動きにならないように、ずらす量

    private void Start()
    {
        enemy = GetComponent<EnemyScript>();
        if (model == null || shadow == null)
        {
            Debug.LogError("[Unassigned] EnemyVisualScript に未割り当ての項目があります。", this);
            enabled = false;
            return;
        }

        bodyRenderer = model.GetComponent<Renderer>();
        block = new MaterialPropertyBlock();
        startPosition = model.localPosition;
        offset = Random.Range(0f, 10f);
    }

    private void LateUpdate()
    {
        float time = Time.time + offset;
        Vector3 scale = GetScale(time, out float height, out Color color);
        bool isVisible = enemy.State != EnemyState.Dead || enemy.StateTime < 0.12f;
        bodyRenderer.enabled = isVisible;
        shadow.SetActive(isVisible);

        // 形が急に変わるとカクついて見えるため、少しずつ近づける
        model.localScale = Vector3.Lerp(model.localScale, scale, 1f - Mathf.Exp(-22f * Time.deltaTime));
        model.localPosition = startPosition + Vector3.up * height;
        block.SetColor(BaseColorId, color);
        bodyRenderer.SetPropertyBlock(block);
    }

    /// <summary> 今の状態に合った、体の大きさ・浮く高さ・色を返す </summary>
    private Vector3 GetScale(float time, out float height, out Color color)
    {
        float breath = Mathf.Sin(time * 2.4f);
        height = 0.10f + breath * 0.06f;
        color = Color.white;
        switch (enemy.State)
        {
            case EnemyState.Chase:
            case EnemyState.Back:
            {
                // 弾みながら進む
                float bounce = Mathf.Abs(Mathf.Sin(time * 6f));
                height = bounce * 0.28f;
                return new Vector3(1.06f - bounce * 0.1f, 0.92f + bounce * 0.16f, 1.06f - bounce * 0.1f);
            }
            case EnemyState.Windup:
            {
                // 平たくつぶれて、赤く光りながら震える。これが、よける合図になる
                float rate = enemy.WindupRate;
                height = 0f;
                color = Color.Lerp(Color.white, windupColor, Mathf.PingPong(rate * 5f, 1f) * 0.5f + rate * 0.5f);
                return new Vector3(1f + rate * 0.32f + Mathf.Sin(time * 60f) * 0.03f, 1f - rate * 0.42f, 1f + rate * 0.22f);
            }
            case EnemyState.Lunge:
            {
                height = 0.2f;
                color = windupColor;
                return new Vector3(0.82f, 0.86f, 1.4f);
            }
            case EnemyState.Rest:
            {
                height = 0f;
                return new Vector3(1.1f, 0.80f + breath * 0.05f, 1.1f);
            }
            case EnemyState.Hurt:
            {
                if (enemy.StateTime < 0.12f) color = hurtColor;
                return new Vector3(1.24f, 0.72f, 1.24f);
            }
            case EnemyState.Dead:
            {
                color = hurtColor;
                return Vector3.one * 1.5f;
            }
            default:
            {
                return new Vector3(1f - breath * 0.03f, 1f + breath * 0.05f, 1f - breath * 0.03f);
            }
        }
    }
}
