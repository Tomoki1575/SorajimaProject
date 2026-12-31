using UnityEngine;

/// <summary> 夜になると、ライトがふわっとついて、炎のようにわずかに揺らぐ。昼は消える </summary>
// 明るさを変える相手がないと動かないため必要
[RequireComponent(typeof(Light))]
public class NightLightScript : MonoBehaviour
{
    [Header("夜の一番明るい時の強さ")]
    [SerializeField] private float maxIntensity = 6f;

    [Header("揺らぎの大きさ（0 で揺らがない）")]
    [SerializeField] private float flicker = 0.12f;

    private Light target;
    private float offset;       // 全ての明かりが同じように揺れないように、ずらす量

    private void Awake()
    {
        target = GetComponent<Light>();
        offset = Random.Range(0f, 100f);
    }

    private void Update()
    {
        float rate = DayNightScript.Instance != null ? DayNightScript.Instance.NightRate : 0f;
        // 昼は描く計算から外して、軽くする
        target.enabled = rate > 0.01f;
        if (!target.enabled) return;

        float wave = Mathf.PerlinNoise(Time.time * 2.5f + offset, offset) * 2f - 1f;
        target.intensity = maxIntensity * rate * (1f + wave * flicker);
    }
}
