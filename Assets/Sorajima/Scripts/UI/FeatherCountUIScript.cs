using UnityEngine;
using UnityEngine.UI;

/// <summary> 左上に、集めた風の羽根の数を出す。増えた時は、一瞬大きくなる </summary>
public class FeatherCountUIScript : MonoBehaviour
{
    [Header("数を出す Text をアタッチ")]
    [SerializeField] private Text countText;

    [Header("羽根の絵をアタッチ")]
    [SerializeField] private RectTransform icon;

    [Header("増えた時に、何倍まで大きくなるか")]
    [SerializeField] private float popScale = 1.6f;

    [Header("大きくなった後、何秒で元の大きさに戻るか")]
    [SerializeField] private float popTime = 0.5f;

    private int shownCount = -1;    // 今画面に出している数。-1 は、まだ一度も出していない

    private void Start()
    {
        if (countText != null && icon != null) return;

        Debug.LogError("[Unassigned] FeatherCountUIScript に未割り当ての項目があります。", this);
        enabled = false;
    }

    private void Update()
    {
        icon.localScale = Vector3.MoveTowards(icon.localScale, Vector3.one, (popScale - 1f) / Mathf.Max(0.01f, popTime) * Time.deltaTime);

        FeatherManagerScript manager = FeatherManagerScript.Instance;
        if (manager == null || shownCount == manager.Count) return;

        // 始まってすぐの1回目は、増えたわけではないため大きくしない
        if (shownCount >= 0) icon.localScale = Vector3.one * popScale;

        shownCount = manager.Count;
        countText.text = $"{manager.Count} / {manager.TotalCount}";
    }
}
