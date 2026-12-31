using System.Collections;
using UnityEngine;

/// <summary> 山頂の大飛射機。3つの部品を取り付けると完成し、師匠の手紙を読んだ後に、次の島へ飛び立てる </summary>
public class GreatLauncherScript : LauncherScript
{
    [Header("取り付ける部品の見た目を、もらう順番に関係なく全てアタッチ")]
    [SerializeField] private GameObject[] partModels;

    [Header("部品が足りない時の言葉。{0} に、持っている数が入る")]
    [TextArea(2, 4)] [SerializeField] private string partLine = "大飛射機だ。大事な部品が、3つ抜けている。\n（集めた部品　{0} / 3）";

    [Header("完成した後、まだ手紙を読んでいない時の言葉")]
    [TextArea(2, 4)] [SerializeField] private string parcelLine = "大飛射機は、いつでも飛び立てる。\nでも、まだ開けていない荷物がある。";

    [Header("飛び立ってから、終わりの画面が出始めるまでの時間（秒）")]
    [SerializeField] private float endingDelay = 3.2f;

    [Header("終わりの画面の後に、主人公が立っている場所をアタッチ")]
    [SerializeField] private Transform returnPoint;

    private bool isAttaching;       // 部品を取り付けている途中か

    private static bool IsBuilt => SaveDataManager.Data.IsGreatLauncherBuilt;

    private static bool HasReadLetter => QuestManagerScript.Instance != null && QuestManagerScript.Instance.Stage >= StoryStage.Letter;

    protected override bool IsWorking => IsBuilt && HasReadLetter;

    public override string ActionName
    {
        get
        {
            if (isAttaching || QuestManagerScript.Instance == null) return "";
            if (!IsBuilt && QuestManagerScript.Instance.IsAllDone) return "部品を取り付ける";
            return base.ActionName;
        }
    }

    protected override void Start()
    {
        if (partModels != null && partModels.Length > 0 && returnPoint != null)
        {
            base.Start();
            return;
        }

        Debug.LogError("[Unassigned] GreatLauncherScript に未割り当ての項目があります。メニュー「空島/飛射機だけ置き直す」で直せます。", this);
        enabled = false;
    }

    protected override void UpdateModel()
    {
        foreach (GameObject part in partModels) part.SetActive(IsBuilt);
    }

    // 完成の知らせは、部品を取り付けた時に出している
    protected override void ShowRepairedMessage()
    {
    }

    public override void Interact(Transform player)
    {
        QuestManagerScript manager = QuestManagerScript.Instance;
        if (IsWorking)
        {
            base.Interact(player);
            return;
        }

        if (!IsBuilt && manager.IsAllDone)
        {
            StartCoroutine(AttachCoroutine());
            return;
        }

        string line = IsBuilt ? parcelLine : string.Format(partLine, manager.DoneCount);
        if (DialogueUIScript.Instance != null) DialogueUIScript.Instance.Talk("", new[] { line });
    }

    /// <summary> 部品が1つずつ、はずみながら取り付けられ、大飛射機が完成する </summary>
    private IEnumerator AttachCoroutine()
    {
        const float PopTime = 0.35f;
        isAttaching = true;
        foreach (GameObject part in partModels)
        {
            part.SetActive(true);
            for (float time = 0f; time < PopTime; time += Time.deltaTime)
            {
                // 少し大きくなりすぎてから、元の大きさに落ち着く
                float t = time / PopTime;
                part.transform.localScale = Vector3.one * (Mathf.SmoothStep(0f, 1f, t) + Mathf.Sin(t * Mathf.PI) * 0.25f);
                yield return null;
            }

            part.transform.localScale = Vector3.one;
            yield return new WaitForSeconds(0.25f);
        }

        SaveDataManager.Data.IsGreatLauncherBuilt = true;
        if (AutoSaveScript.Instance != null) AutoSaveScript.Instance.SaveNow();
        if (MessageUIScript.Instance != null) MessageUIScript.Instance.Show("大飛射機が完成した", HasReadLetter ? "次の島へ、飛び立とう" : "最後の荷物を、開けてみよう");
        isAttaching = false;
    }

    /// <summary> 次の島へ向かって飛んでいる間に、終わりの画面が出る。画面が隠れたら、主人公を山頂へ戻す </summary>
    protected override void OnLaunched(PlayerMoveScript player) => StartCoroutine(EndingCoroutine(player));

    private IEnumerator EndingCoroutine(PlayerMoveScript player)
    {
        // 飛び立った後は、ボタンを押してもグライダーを開かず、そのまま飛んでいく
        player.SetControllable(false);
        yield return new WaitForSeconds(endingDelay);

        QuestManagerScript.Instance.AdvanceStory(StoryStage.Ending);
        if (EndingUIScript.Instance != null) EndingUIScript.Instance.Show(() => player.RestoreAt(returnPoint.position, returnPoint.eulerAngles.y));

        else player.SetControllable(true);
    }
}
