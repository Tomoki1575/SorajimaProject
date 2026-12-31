using UnityEngine;

/// <summary> 配達屋の局長。物語の始まりと、最後の荷物の話をする </summary>
public class PostmasterScript : NpcScript
{
    [Header("初めて会った時の会話。読み終わると、3人の頼み事が始まる")]
    [TextArea(2, 4)] [SerializeField] private string[] arrivalLines = { "ようこそ。" };

    [Header("配達の途中の会話")]
    [TextArea(2, 4)] [SerializeField] private string[] deliveryLines = { "頼んだよ。" };

    [Header("全ての配達が終わった時の会話。読み終わると、最後の荷物を取りに行けるようになる")]
    [TextArea(2, 4)] [SerializeField] private string[] lastParcelLines = { "最後の荷物が残っている。" };

    [Header("最後の荷物を取りに行く途中の会話")]
    [TextArea(2, 4)] [SerializeField] private string[] summitLines = { "山頂へ行ってごらん。" };

    [Header("手紙を読んだ後の会話")]
    [TextArea(2, 4)] [SerializeField] private string[] endingLines = { "いい顔になったね。" };

    protected override void Talk()
    {
        QuestManagerScript manager = QuestManagerScript.Instance;
        if (manager == null) return;

        switch (manager.Stage)
        {
            case StoryStage.Arrival:
            {
                Say(arrivalLines, () => manager.AdvanceStory(StoryStage.Deliveries));
                break;
            }
            case StoryStage.Deliveries:
            {
                if (manager.IsAllDone) Say(lastParcelLines, () => manager.AdvanceStory(StoryStage.LastParcel));

                else Say(deliveryLines);
                break;
            }
            case StoryStage.LastParcel:
            {
                Say(summitLines);
                break;
            }
            case StoryStage.Letter:
            case StoryStage.Ending:
            {
                Say(endingLines);
                break;
            }
        }
    }
}
