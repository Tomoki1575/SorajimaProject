using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary> デバッグメニューで選べる、物語の1つの区切り </summary>
[Serializable]
public class DebugChapter
{
    [Header("メニューのボタンに出す名前")]
    public string Label;

    [Header("オンにすると、羽根や見つけた場所も消えて、最初から始まる")]
    public bool IsFromStart;

    [Header("物語の進み具合")]
    public StoryStage Stage;

    [Header("終わっている配達の数")]
    public int DoneCount;

    [Header("大飛射機に、部品を取り付け終わっているか")]
    public bool IsBuilt;

    [Header("始まる場所をアタッチ")]
    public DebugWarpPointScript StartPoint;
}

/// <summary>
/// 開発中だけ使えるメニュー。好きな場所へのワープと、物語の進み具合の変更ができる。開いている間、ゲームは止まる。<br/>
/// 完成版としてビルドしたゲームでは、自動で消えて使えなくなる。
/// </summary>
public class DebugMenuScript : MonoBehaviour
{
    [Header("メニューを開く・閉じるキー")]
    [SerializeField] private Key openKey = Key.F1;

    [Header("主人公の PlayerMoveScript をアタッチ")]
    [SerializeField] private PlayerMoveScript player;

    [Header("主人公を追いかけるカメラをアタッチ")]
    [SerializeField] private ThirdPersonCameraScript followCamera;

    [Header("メニュー全体をアタッチ")]
    [SerializeField] private GameObject panel;

    [Header("複製してボタンを作る、元のボタンをアタッチ")]
    [SerializeField] private Button buttonTemplate;

    [Header("ワープのボタンを並べる親をアタッチ")]
    [SerializeField] private RectTransform warpParent;

    [Header("チャプターのボタンを並べる親をアタッチ")]
    [SerializeField] private RectTransform chapterParent;

    [Header("控えを取った時の進み具合に戻すボタンをアタッチ")]
    [SerializeField] private Button restoreButton;

    [Header("物語の区切り。上から順に並ぶ")]
    [SerializeField] private DebugChapter[] chapters;

    private bool isOpen;

    private void Awake()
    {
        // 遊ぶ人が開けないように、完成版では消す。Unity の中と、Development Build では true になる
        if (!Debug.isDebugBuild) Destroy(gameObject);
    }

    private void Start()
    {
        if (player == null || followCamera == null || panel == null || buttonTemplate == null || warpParent == null || chapterParent == null || restoreButton == null)
        {
            Debug.LogError("[Unassigned] DebugMenuScript に未割り当ての項目があります。メニュー「空島/デバッグメニューだけ置き直す」で直せます。", this);
            enabled = false;
            return;
        }

        foreach (DebugWarpPointScript point in GetWarpPoints()) AddButton(warpParent, point.Label, () => OnWarpClicked(point));
        foreach (DebugChapter chapter in chapters) AddButton(chapterParent, chapter.Label, () => OnChapterClicked(chapter));
        restoreButton.onClick.AddListener(OnRestoreClicked);
        buttonTemplate.gameObject.SetActive(false);
        panel.SetActive(false);
    }

    private void Update()
    {
        if (Keyboard.current == null) return;

        if (isOpen)
        {
            if (Keyboard.current[openKey].wasPressedThisFrame || Keyboard.current.escapeKey.wasPressedThisFrame) Close();
            return;
        }

        if (Keyboard.current[openKey].wasPressedThisFrame) TryOpen();
    }

    private void OnDestroy()
    {
        // 開いたまま再生を止めたり、シーンを読み直したりした時に、時間が止まったままになるのを防ぐ
        if (isOpen) Time.timeScale = 1f;
    }

    /// <summary> メニューが開き、ゲームが止まって、マウスカーソルが出る。会話の途中や、飛射機に乗っている間は開かない </summary>
    private void TryOpen()
    {
        bool isBusy = !player.IsControllable || player.State == PlayerMoveState.Ride || player.State == PlayerMoveState.Return;
        if (isBusy)
        {
            Debug.Log("[Debug] 会話の途中や、自動で動いている間は、メニューを開けません。");
            return;
        }

        isOpen = true;
        Time.timeScale = 0f;
        player.SetControllable(false);
        // 時間が止まっていても Update は呼ばれるため、押したボタンでジャンプやグライダーが動かないように止める
        player.enabled = false;
        followCamera.enabled = false;
        restoreButton.interactable = SaveDataManager.HasBackup;
        restoreButton.GetComponentInChildren<Text>().text = SaveDataManager.HasBackup ? $"移す前の続きに戻す（{SaveDataManager.BackupTime:M/d HH:mm} の控え）" : "移す前の続きに戻す（控えなし）";
        panel.SetActive(true);
    }

    private void Close()
    {
        isOpen = false;
        panel.SetActive(false);
        Time.timeScale = 1f;
        player.enabled = true;
        player.SetControllable(true);
        followCamera.enabled = true;
    }

    /// <summary> シーンにある全てのワープ先を返す。このメニューの中の物を並んでいる順に、その後ろに、飛射機などの中にある物を続ける </summary>
    private List<DebugWarpPointScript> GetWarpPoints()
    {
        var points = new List<DebugWarpPointScript>(GetComponentsInChildren<DebugWarpPointScript>());
        var others = new List<DebugWarpPointScript>(FindObjectsByType<DebugWarpPointScript>(FindObjectsSortMode.None));
        others.RemoveAll(points.Contains);
        others.Sort((a, b) => GetOrder(a).CompareTo(GetOrder(b)));
        points.AddRange(others);
        return points;

        static int GetOrder(DebugWarpPointScript point) => point.transform.parent != null ? point.transform.parent.GetSiblingIndex() : 0;
    }

    private void AddButton(RectTransform parent, string label, UnityEngine.Events.UnityAction onClick)
    {
        Button button = Instantiate(buttonTemplate, parent);
        button.name = "Button";
        button.GetComponentInChildren<Text>().text = label;
        button.onClick.AddListener(onClick);
    }

    /// <summary> 主人公が point に移り、メニューが閉じる。物語の進み具合は変わらない </summary>
    private void OnWarpClicked(DebugWarpPointScript point)
    {
        Close();
        player.RestoreAt(point.transform.position, point.transform.eulerAngles.y);
        followCamera.ResetBehindTarget();
        Debug.Log("[Debug] ワープしました : " + point.Label);
    }

    /// <summary> 物語の進み具合が chapter に変わり、その区切りの場所から始まる。初めて変える時は、元の進み具合の控えを取る </summary>
    private void OnChapterClicked(DebugChapter chapter)
    {
        // 変える直前の場所まで控えに入るように、先に保存しておく
        if (AutoSaveScript.Instance != null) AutoSaveScript.Instance.SaveNow();
        SaveDataManager.BackUp();
        SaveDataManager.Replace(CreateData(chapter));
        Debug.Log("[Debug] 物語を移しました : " + chapter.Label);
        ReloadScene();
    }

    /// <summary> チャプターを初めて変える前の、自分で進めた続きに戻る。控えは消える </summary>
    private void OnRestoreClicked()
    {
        if (!SaveDataManager.TryRestoreBackup()) return;

        Debug.Log("[Debug] 控えを取った時の進み具合に戻しました。");
        ReloadScene();
    }

    /// <summary> chapter の時点のセーブデータを作る。羽根・場所・時刻は今のまま引き継ぎ、羽根が足りない時だけ補う </summary>
    private SaveData CreateData(DebugChapter chapter)
    {
        if (chapter.IsFromStart) return new SaveData();

        // 始まる場所を消していた時は、今いる場所から始める
        Transform start = chapter.StartPoint != null ? chapter.StartPoint.transform : player.transform;
        SaveData now = SaveDataManager.Data;
        var data = new SaveData
        {
            HasPlayer = true,
            PlayerPosition = start.position,
            PlayerYaw = start.eulerAngles.y,
            Health = player.GetComponent<PlayerHealthScript>().MaxHealth,
            Hour = DayNightScript.Instance != null ? DayNightScript.Instance.Hour : now.Hour,
            Feathers = new List<string>(now.Feathers),
            Places = new List<string>(now.Places),
            StoryStage = (int)chapter.Stage,
            IsGreatLauncherBuilt = chapter.IsBuilt,
        };

        QuestManagerScript manager = QuestManagerScript.Instance;
        for (int i = 0; i < Mathf.Min(chapter.DoneCount, manager.Quests.Count); i++)
        {
            string questName = manager.Quests[i].name;
            data.StartedQuests.Add(questName);
            data.FoundItems.Add(questName);
            data.DoneQuests.Add(questName);
        }

        // 最後の荷物は羽根がないと開けられないため、そこから先を試す時は、必要な数まで集めたことにする
        if (chapter.Stage >= StoryStage.LastParcel) AddFeathers(data.Feathers, manager.LastParcelFeathers);
        return data;
    }

    private static void AddFeathers(List<string> feathers, int count)
    {
        foreach (WindFeatherScript feather in FindObjectsByType<WindFeatherScript>(FindObjectsInactive.Include, FindObjectsSortMode.InstanceID))
        {
            if (feathers.Count >= count) return;
            if (!feathers.Contains(feather.name)) feathers.Add(feather.name);
        }
    }

    /// <summary> 今のセーブデータで、シーンが始めからやり直しになる。羽根や落とし物も、進み具合に合った状態になる </summary>
    private void ReloadScene()
    {
        Time.timeScale = 1f;
        Scene scene = SceneManager.GetActiveScene();
#if UNITY_EDITOR
        // シーンが Build Profiles の一覧に入っていなくても読み直せるように、Unity の中では場所を指定して読む
        UnityEditor.SceneManagement.EditorSceneManager.LoadSceneInPlayMode(scene.path, new LoadSceneParameters(LoadSceneMode.Single));
#else
        SceneManager.LoadScene(scene.buildIndex);
#endif
    }
}
