using UnityEngine;

/// <summary> 集めた風の羽根の数を数え、数に合わせて主人公のスタミナと滑空を強くする </summary>
public class FeatherManagerScript : MonoBehaviour
{
    public static FeatherManagerScript Instance { get; private set; }

    [Header("主人公の PlayerStaminaScript をアタッチ")]
    [SerializeField] private PlayerStaminaScript stamina;

    [Header("主人公の PlayerMoveScript をアタッチ")]
    [SerializeField] private PlayerMoveScript player;

    [Header("羽根1つで、スタミナの最大値がいくつ増えるか")]
    [SerializeField] private float staminaPerFeather = 5f;

    [Header("羽根をいくつ集めるごとに、グライダーが強くなるか")]
    [SerializeField] private int feathersPerGlideLevel = 5;

    [Header("グライダーが1段強くなると、落ちる速さが1秒に何m遅くなるか")]
    [SerializeField] private float fallReductionPerLevel = 0.25f;

    /// <summary> 集めた羽根の数 </summary>
    public int Count { get; private set; }

    /// <summary> 島にある羽根の数。置いてある物を数えるため、増やしても減らしても合う </summary>
    public int TotalCount { get; private set; }

    private int GlideLevel => Count / Mathf.Max(1, feathersPerGlideLevel);

    private void Awake()
    {
        // シングルトンの処理
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;

        // 羽根は、取った後だと非表示になっている。それも含めて数える
        WindFeatherScript[] feathers = FindObjectsByType<WindFeatherScript>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        TotalCount = feathers.Length;
        foreach (WindFeatherScript feather in feathers)
        {
            if (SaveDataManager.Data.Feathers.Contains(feather.name)) Count++;
        }
    }

    private void Start()
    {
        if (stamina == null || player == null)
        {
            Debug.LogError("[Unassigned] FeatherManagerScript に未割り当ての項目があります。", this);
            return;
        }

        ApplyUpgrade();
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    /// <summary> 羽根が1つ増え、主人公が強くなって、画面に知らせが出る。すぐに保存もされる。同じ名前では1度しか増えない </summary>
    public void Collect(string featherName)
    {
        if (SaveDataManager.Data.Feathers.Contains(featherName)) return;

        int oldLevel = GlideLevel;
        SaveDataManager.Data.Feathers.Add(featherName);
        Count++;
        ApplyUpgrade();
        stamina.RecoverAll();
        Debug.Log($"[Feather] 風の羽根を取りました : {Count} / {TotalCount}");

        string effect = GlideLevel > oldLevel ? "グライダーが、もっと遠くまで飛べるようになった！" : "スタミナが少し伸びた";
        if (MessageUIScript.Instance != null) MessageUIScript.Instance.Show("風の羽根を見つけた", effect);
        if (AutoSaveScript.Instance != null) AutoSaveScript.Instance.SaveNow();
    }

    /// <summary> 今の羽根の数に合わせて、スタミナの最大値と滑空の落ちる速さが決まる </summary>
    private void ApplyUpgrade()
    {
        stamina.SetBonus(Count * staminaPerFeather);
        player.SetGlideFallReduction(GlideLevel * fallReductionPerLevel);
    }
}
