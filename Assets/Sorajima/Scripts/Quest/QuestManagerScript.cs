using System.Collections.Generic;
using UnityEngine;

/// <summary> 1つの配達が、どこまで進んだか </summary>
public enum QuestState
{
    NotStarted,     // まだ頼まれていない
    Searching,      // 頼まれて、品物を探している
    Carrying,       // 品物を持っていて、届けに行く途中
    Done,           // 届け終わった
}

/// <summary> 物語全体の進み具合。セーブデータには番号で残るため、並べ替えると、前のセーブデータの続きがずれる </summary>
public enum StoryStage
{
    Arrival,        // 島に着いたばかり。配達屋へ向かう
    Deliveries,     // 3つの配達をしている
    LastParcel,     // 最後の荷物を取りに、山頂へ向かう
    Letter,         // 師匠の手紙を読み、大飛射機で飛び立てるようになった
    Ending,         // 次の島へ飛び立ち、終わりの画面を見た
}

/// <summary> 全ての配達と、物語の進み具合を持つ。変わるたびに自動で保存される </summary>
public class QuestManagerScript : MonoBehaviour
{
    public static QuestManagerScript Instance { get; private set; }

    [Header("最後の荷物の前に終わらせる配達を、全てアタッチ")]
    [SerializeField] private QuestData[] quests;

    [Header("最後の荷物に近づくために必要な、風の羽根の数")]
    [SerializeField] private int lastParcelFeathers = 10;

    public IReadOnlyList<QuestData> Quests => quests;
    public int LastParcelFeathers => lastParcelFeathers;
    public StoryStage Stage => (StoryStage)SaveDataManager.Data.StoryStage;

    /// <summary> 終わった配達の数。お礼にもらった、大飛射機の部品の数と同じになる </summary>
    public int DoneCount
    {
        get
        {
            int count = 0;
            foreach (QuestData quest in quests)
            {
                if (GetState(quest) == QuestState.Done) count++;
            }

            return count;
        }
    }

    /// <summary> 全ての配達が終わったか </summary>
    public bool IsAllDone => DoneCount >= quests.Length;

    private void Awake()
    {
        // シングルトンの処理
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        if (quests == null || quests.Length == 0) Debug.LogError("[Unassigned] quests が割り当てられていません。", this);
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    /// <summary> 配達の進み具合を返す。頼まれる前に品物を見つけていた時は、頼まれた瞬間に Carrying になる </summary>
    public QuestState GetState(QuestData quest)
    {
        SaveData data = SaveDataManager.Data;
        if (data.DoneQuests.Contains(quest.name)) return QuestState.Done;
        if (!data.StartedQuests.Contains(quest.name)) return QuestState.NotStarted;
        return data.FoundItems.Contains(quest.name) ? QuestState.Carrying : QuestState.Searching;
    }

    public bool HasItem(QuestData quest) => SaveDataManager.Data.FoundItems.Contains(quest.name);

    /// <summary> 配達が始まり、右上に手がかりが出る </summary>
    public void StartQuest(QuestData quest)
    {
        if (GetState(quest) != QuestState.NotStarted) return;

        SaveDataManager.Data.StartedQuests.Add(quest.name);
        ShowMessage("配達を引き受けた", quest.Title);
    }

    /// <summary> 品物を持っている状態になる。頼まれる前に拾ってもよい </summary>
    public void FindItem(QuestData quest)
    {
        if (HasItem(quest)) return;

        SaveDataManager.Data.FoundItems.Add(quest.name);
        bool wasStarted = GetState(quest) != QuestState.NotStarted;
        ShowMessage($"{quest.ItemName}を見つけた", wasStarted ? quest.ReturnHint : "だれかの荷物のようだ");
    }

    /// <summary> 配達が終わる。全て終わった時は、配達屋へ戻るように知らせる </summary>
    public void FinishQuest(QuestData quest)
    {
        if (GetState(quest) != QuestState.Carrying) return;

        SaveDataManager.Data.DoneQuests.Add(quest.name);
        ShowMessage($"{quest.PartName}をもらった", IsAllDone ? "大飛射機の部品がそろった。局長に知らせよう" : $"大飛射機の部品　{DoneCount} / {quests.Length}");
    }

    /// <summary> 物語が next まで進む。前には戻らない </summary>
    public void AdvanceStory(StoryStage next)
    {
        if (next <= Stage) return;

        SaveDataManager.Data.StoryStage = (int)next;
        Debug.Log("[State] 物語の進み具合 : " + next);
        Save();
    }

    private void ShowMessage(string title, string body)
    {
        if (MessageUIScript.Instance != null) MessageUIScript.Instance.Show(title, body);
        Save();
    }

    private void Save()
    {
        if (AutoSaveScript.Instance != null) AutoSaveScript.Instance.SaveNow();
    }
}
