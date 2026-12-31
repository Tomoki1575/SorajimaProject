using UnityEngine;

/// <summary> 再生を始めた時に前回の続きへ戻し、遊んでいる間は自動で保存する </summary>
// カメラは Start で主人公の向きに合わせるため、それより先に主人公を続きの場所へ移す
[DefaultExecutionOrder(-50)]
public class AutoSaveScript : MonoBehaviour
{
    public static AutoSaveScript Instance { get; private set; }

    [Header("主人公の PlayerMoveScript をアタッチ")]
    [SerializeField] private PlayerMoveScript player;

    [Header("主人公の PlayerHealthScript をアタッチ")]
    [SerializeField] private PlayerHealthScript health;

    [Header("何秒ごとに自動で保存するか")]
    [SerializeField] private float saveInterval = 10f;

    [Header("オフにすると、保存も読み込みもしない。毎回最初から試したい時に使う")]
    [SerializeField] private bool isSaveEnabled = true;

    private float saveTimer;    // 次に保存するまでの残り時間

    // デバッグメニューで物語を移した時は、保存しない設定でも、その続きから始める
    private bool CanRestore => isSaveEnabled || SaveDataManager.WasReplaced;

    private void Awake()
    {
        // シングルトンの処理
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        saveTimer = saveInterval;

        // 他のスクリプトが Start で読む前に、空のデータへ入れ替える
        if (!CanRestore) SaveDataManager.UseEmptyData();
    }

    private void Start()
    {
        if (player == null || health == null)
        {
            Debug.LogError("[Unassigned] AutoSaveScript に未割り当ての項目があります。", this);
            enabled = false;
            return;
        }

        if (CanRestore) RestorePlayer();
    }

    private void Update()
    {
        saveTimer -= Time.deltaTime;
        if (saveTimer <= 0f) SaveNow();
    }

    private void OnApplicationQuit()
    {
        SaveNow();
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    /// <summary> 今の状態がファイルに残る。羽根を取った時など、大事な変化の直後にも呼ぶ </summary>
    public void SaveNow()
    {
        saveTimer = saveInterval;
        if (!isSaveEnabled || !enabled) return;

        // 空中や崖のふちで保存すると、再開した瞬間に落ちてしまうため、最後に立っていた安全な場所を残す
        SaveData data = SaveDataManager.Data;
        data.HasPlayer = true;
        data.PlayerPosition = player.SafePoint;
        data.PlayerYaw = player.transform.eulerAngles.y;
        data.Health = health.Health;
        if (DayNightScript.Instance != null) data.Hour = DayNightScript.Instance.Hour;
        SaveDataManager.Save();
    }

    /// <summary> 主人公・ハート・時刻が、前回保存した時の状態に戻る </summary>
    private void RestorePlayer()
    {
        SaveData data = SaveDataManager.Data;
        if (!data.HasPlayer) return;

        // 地形を作り直した後など、保存した場所に足場がなくなっている時は、最初の場所から始める
        bool hasGround = Physics.Raycast(data.PlayerPosition + Vector3.up, Vector3.down, 3f, ~0, QueryTriggerInteraction.Ignore);
        if (hasGround) player.RestoreAt(data.PlayerPosition, data.PlayerYaw);

        else Debug.LogWarning("[SaveData] 保存した場所に足場がないため、最初の場所から始めます。");

        health.SetHealth(data.Health);
        if (DayNightScript.Instance != null) DayNightScript.Instance.SetHour(data.Hour);
    }
}
