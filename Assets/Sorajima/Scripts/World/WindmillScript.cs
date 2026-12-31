using UnityEngine;

/// <summary> 風車の羽根が、風の強弱に合わせて速さを変えながら回り続ける </summary>
public class WindmillScript : MonoBehaviour
{
    [Header("羽根をアタッチ")]
    [SerializeField] private Transform sails;

    [Header("1秒に平均で何度回るか")]
    [SerializeField] private float turnSpeed = 26f;

    private void Start()
    {
        if (sails != null) return;

        Debug.LogError("[Unassigned] sails が割り当てられていません。", this);
        enabled = false;
    }

    private void Update()
    {
        float wind = Mathf.Lerp(0.6f, 1.4f, Mathf.PerlinNoise(Time.time * 0.08f, 0.5f));
        sails.Rotate(0f, 0f, turnSpeed * wind * Time.deltaTime, Space.Self);
    }
}
