using UnityEngine;

/// <summary> 1つの配達の内容。文章は、Assets/Sorajima/Quests の中のファイルを選ぶと Inspector で書き換えられる </summary>
[CreateAssetMenu(menuName = "空島/配達", fileName = "Quest_New")]
public class QuestData : ScriptableObject
{
    [Header("配達の名前。画面の右上に出る")]
    public string Title = "新しい配達";

    [Header("探して届ける品物の名前")]
    public string ItemName = "荷物";

    [Header("お礼にもらう、大飛射機の部品の名前")]
    public string PartName = "大飛射機の部品";

    [Header("右上に出す、探す場所の手がかり")]
    public string Hint = "どこかにある";

    [Header("右上に出す、届ける相手")]
    public string ReturnHint = "依頼した人に届ける";

    [Header("頼まれる時の会話。1つが1ページ")]
    [TextArea(2, 4)] public string[] RequestLines = { "荷物を探してほしい。" };

    [Header("まだ見つけていない時の会話")]
    [TextArea(2, 4)] public string[] WaitingLines = { "見つかったかい？" };

    [Header("届けた時の会話。師匠の話もここに書く")]
    [TextArea(2, 4)] public string[] ThanksLines = { "ありがとう！" };

    [Header("届け終わった後の会話")]
    [TextArea(2, 4)] public string[] AfterLines = { "この前は助かったよ。" };
}
