using System;
using UnityEngine;

/// <summary> 配達を頼む住人。配達の進み具合に合わせて、話す内容が変わる </summary>
public class NpcScript : InteractableScript
{
    [Header("会話に出る名前")]
    [SerializeField] private string npcName = "住人";

    [Header("この人が頼む配達をアタッチ。頼まない人は空のままにする")]
    [SerializeField] private QuestData quest;

    [Header("配達を頼む前や、頼まない人の、いつもの会話")]
    [TextArea(2, 4)] [SerializeField] private string[] normalLines = { "いい風だねえ。" };

    public override string ActionName => "話す";

    public override void Interact(Transform player)
    {
        if (DialogueUIScript.Instance == null) return;

        if (TryGetComponent<NpcVisualScript>(out var visual)) visual.LookAtPlayer();
        Talk();
    }

    /// <summary> この人の会話が始まる。読み終わると onFinished が呼ばれる </summary>
    protected void Say(string[] lines, Action onFinished = null) => DialogueUIScript.Instance.Talk(npcName, lines, onFinished, partner: transform);

    /// <summary> 今の進み具合に合った会話が始まる </summary>
    protected virtual void Talk()
    {
        QuestManagerScript manager = QuestManagerScript.Instance;

        // 配達屋で話を聞くまでは、頼み事をしない
        if (quest == null || manager == null || manager.Stage == StoryStage.Arrival)
        {
            Say(normalLines);
            return;
        }

        switch (manager.GetState(quest))
        {
            case QuestState.NotStarted:
            {
                Say(quest.RequestLines, () => manager.StartQuest(quest));
                break;
            }
            case QuestState.Searching:
            {
                Say(quest.WaitingLines);
                break;
            }
            case QuestState.Carrying:
            {
                Say(quest.ThanksLines, () => manager.FinishQuest(quest));
                break;
            }
            case QuestState.Done:
            {
                Say(quest.AfterLines);
                break;
            }
        }
    }
}
