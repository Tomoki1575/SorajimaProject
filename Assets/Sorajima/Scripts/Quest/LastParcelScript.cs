using System.Collections;
using UnityEngine;

/// <summary> 山頂にある最後の荷物。局長の話を聞くと現れ、風の羽根が足りると開けられる。中の手紙を読むと、大飛射機で飛び立てるようになる </summary>
public class LastParcelScript : InteractableScript
{
    [Header("荷物の見た目をアタッチ")]
    [SerializeField] private GameObject model;

    [Header("荷物を包む風をアタッチ。羽根が足りると消える")]
    [SerializeField] private Transform wind;

    [Header("羽根が足りない時の言葉。{0} に、あと何個いるかが入る")]
    [TextArea(2, 4)] [SerializeField] private string windLine = "強い風が荷物を包んでいて、近づけない。\n風の羽根が、あと {0} 個いる。";

    [Header("荷物を開けた時の言葉")]
    [TextArea(2, 4)] [SerializeField] private string[] openLines = { "宛名には、自分の名前が書いてある。" };

    [Header("手紙の差出人")]
    [SerializeField] private string letterFrom = "師匠の手紙";

    [Header("手紙の内容。1つが1ページ")]
    [TextArea(2, 5)] [SerializeField] private string[] letterLines = { "次の島で待っている。" };

    private bool HasEnoughFeathers => GetMissingFeathers() <= 0;

    private bool IsVisible => QuestManagerScript.Instance != null && QuestManagerScript.Instance.Stage >= StoryStage.LastParcel;

    public override string ActionName
    {
        get
        {
            if (!IsVisible) return "";
            return HasEnoughFeathers ? "開ける" : "調べる";
        }
    }

    private void Start()
    {
        if (model != null && wind != null) return;

        Debug.LogError("[Unassigned] LastParcelScript に未割り当ての項目があります。", this);
        enabled = false;
    }

    private void Update()
    {
        model.SetActive(IsVisible);
        wind.gameObject.SetActive(IsVisible && !HasEnoughFeathers);
        wind.Rotate(0f, 240f * Time.deltaTime, 0f, Space.World);
    }

    public override void Interact(Transform player)
    {
        if (DialogueUIScript.Instance == null) return;

        if (!HasEnoughFeathers)
        {
            DialogueUIScript.Instance.Talk("", new[] { string.Format(windLine, GetMissingFeathers()) });
            return;
        }

        StartCoroutine(OpenCoroutine());
    }

    private int GetMissingFeathers()
    {
        if (QuestManagerScript.Instance == null || FeatherManagerScript.Instance == null) return 0;
        return QuestManagerScript.Instance.LastParcelFeathers - FeatherManagerScript.Instance.Count;
    }

    /// <summary> 荷物を開けて手紙を読み、初めての時だけ、次にすることを知らせる </summary>
    private IEnumerator OpenCoroutine()
    {
        DialogueUIScript dialogue = DialogueUIScript.Instance;
        dialogue.Talk("", openLines);
        while (dialogue.IsTalking) yield return null;

        dialogue.Talk(letterFrom, letterLines);
        while (dialogue.IsTalking) yield return null;

        if (QuestManagerScript.Instance.Stage >= StoryStage.Letter) yield break;

        QuestManagerScript.Instance.AdvanceStory(StoryStage.Letter);
        if (MessageUIScript.Instance != null) MessageUIScript.Instance.Show("次の島へ", SaveDataManager.Data.IsGreatLauncherBuilt ? "大飛射機で、飛び立とう" : "大飛射機に、3つの部品を取り付けよう");
    }
}
