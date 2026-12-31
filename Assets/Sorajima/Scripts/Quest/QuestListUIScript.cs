using System.Text;
using UnityEngine;
using UnityEngine.UI;

/// <summary> 画面の右上に、今やることの一覧を出す </summary>
public class QuestListUIScript : MonoBehaviour
{
    [Header("後ろの暗い板をアタッチ。文の長さに合わせて伸び縮みする")]
    [SerializeField] private RectTransform panel;

    [Header("一覧を出す Text をアタッチ")]
    [SerializeField] private Text listText;

    [Header("島に着いたばかりの時に出す言葉")]
    [SerializeField] private string arrivalHint = "町の配達屋で、話を聞く";

    [Header("配達を頼んでいる人がいる時に出す言葉")]
    [SerializeField] private string requestHint = "荷物をなくして困っている人を探す（町・風車の丘・山小屋）";

    [Header("全ての配達が終わった時に出す言葉")]
    [SerializeField] private string returnHint = "配達屋へ戻って、局長に知らせる";

    [Header("最後の荷物を取りに行く時に出す言葉")]
    [SerializeField] private string summitHint = "山頂へ、最後の荷物を取りに行く";

    [Header("手紙を読んだ後、大飛射機が完成していない時に出す言葉")]
    [SerializeField] private string attachHint = "山頂の大飛射機に、部品を取り付ける";

    [Header("大飛射機で飛び立てる時に出す言葉")]
    [SerializeField] private string departHint = "大飛射機で、次の島へ飛び立つ";

    private void Start()
    {
        if (listText != null && panel != null) return;

        Debug.LogError("[Unassigned] QuestListUIScript に未割り当ての項目があります。", this);
        enabled = false;
    }

    private void Update()
    {
        QuestManagerScript manager = QuestManagerScript.Instance;
        if (manager == null) return;

        string text = GetText(manager);
        // 毎フレーム入れ直すと、文字の形を作り直して重くなるため、変わった時だけにする
        if (listText.text == text) return;

        listText.text = text;
        panel.gameObject.SetActive(text != "");
        panel.sizeDelta = new Vector2(panel.sizeDelta.x, listText.preferredHeight + 36f);
    }

    private string GetText(QuestManagerScript manager)
    {
        switch (manager.Stage)
        {
            case StoryStage.Arrival: return "・" + arrivalHint;
            case StoryStage.LastParcel: return "・" + summitHint;
            case StoryStage.Letter: return "・" + (SaveDataManager.Data.IsGreatLauncherBuilt ? departHint : attachHint);
            case StoryStage.Ending: return "";
        }

        if (manager.IsAllDone) return "・" + returnHint;

        var builder = new StringBuilder();
        bool hasRequest = false;
        foreach (QuestData quest in manager.Quests)
        {
            QuestState state = manager.GetState(quest);
            if (state == QuestState.NotStarted) hasRequest = true;
            if (state == QuestState.Searching) builder.AppendLine($"・{quest.Title}\n　{quest.Hint}");
            if (state == QuestState.Carrying) builder.AppendLine($"・{quest.Title}\n　{quest.ReturnHint}");
        }

        if (hasRequest) builder.AppendLine("・" + requestHint);
        if (manager.DoneCount > 0) builder.AppendLine($"・大飛射機の部品　{manager.DoneCount} / {manager.Quests.Count}");
        return builder.ToString().TrimEnd();
    }
}
