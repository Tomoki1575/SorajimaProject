using System;
using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary> 画面の下に会話を出し、ボタンで次のページへ進める。会話の間、主人公は動けない </summary>
public class DialogueUIScript : MonoBehaviour
{
    public static DialogueUIScript Instance { get; private set; }

    /// <summary> 会話の途中か。閉じたフレームも true のまま。同じボタンで、もう一度話しかけるのを防ぐため </summary>
    public bool IsTalking { get; private set; }

    [Header("会話の窓をまとめた CanvasGroup をアタッチ")]
    [SerializeField] private CanvasGroup group;

    [Header("話している人の名前の Text をアタッチ")]
    [SerializeField] private Text nameText;

    [Header("話の内容の Text をアタッチ")]
    [SerializeField] private Text bodyText;

    [Header("ページの最後まで出た時に見せる印をアタッチ")]
    [SerializeField] private GameObject nextMark;

    [Header("主人公の PlayerMoveScript をアタッチ")]
    [SerializeField] private PlayerMoveScript player;

    [Header("主人公を追いかけるカメラをアタッチ")]
    [SerializeField] private ThirdPersonCameraScript followCamera;

    [Header("1秒に何文字ずつ出すか")]
    [SerializeField] private float charactersPerSecond = 32f;

    private InputAction interactAction;
    private InputAction jumpAction;
    private InputAction attackAction;

    private void Awake()
    {
        // シングルトンの処理
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        interactAction = InputSystem.actions.FindAction("Player/Interact");
        jumpAction = InputSystem.actions.FindAction("Player/Jump");
        attackAction = InputSystem.actions.FindAction("Player/Attack");
    }

    private void Start()
    {
        if (group == null || nameText == null || bodyText == null || nextMark == null || player == null || followCamera == null) Debug.LogError("[Unassigned] DialogueUIScript に未割り当ての項目があります。", this);

        else if (!IsTalking) group.alpha = 0f;
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    /// <summary>
    /// speaker の会話が始まる。lines を最後まで読み終わると onFinished が呼ばれる。会話の途中に呼んでも無視される。<br/>
    /// partner を渡すと、カメラがその人と主人公を横から映す
    /// </summary>
    public void Talk(string speaker, string[] lines, Action onFinished = null, Transform partner = null)
    {
        if (IsTalking) return;

        StartCoroutine(TalkCoroutine(speaker, lines, onFinished, partner));
    }

    private IEnumerator TalkCoroutine(string speaker, string[] lines, Action onFinished, Transform partner)
    {
        IsTalking = true;
        player.SetControllable(false);
        followCamera.SetTalkPartner(partner);
        nameText.text = speaker;
        bodyText.text = "";
        nextMark.SetActive(false);
        group.alpha = 1f;
        // 話しかけたボタンで、1ページ目が飛ばされないようにする
        yield return null;

        foreach (string line in lines)
        {
            yield return ShowPageCoroutine(line);
        }

        group.alpha = 0f;
        followCamera.SetTalkPartner(null);
        yield return null;

        IsTalking = false;
        player.SetControllable(true);
        onFinished?.Invoke();
    }

    /// <summary> 1ページ分が少しずつ出て、ボタンが押されるまで待つ。途中で押すと、残りが一気に出る </summary>
    private IEnumerator ShowPageCoroutine(string line)
    {
        nextMark.SetActive(false);
        for (float count = 0f; count < line.Length; count += charactersPerSecond * Time.deltaTime)
        {
            bodyText.text = line.Substring(0, (int)count);
            yield return null;
            if (WasNextPressed()) break;
        }

        bodyText.text = line;
        nextMark.SetActive(true);
        // 残りを一気に出したボタンで、次のページまで進まないようにする
        yield return null;
        while (!WasNextPressed()) yield return null;
        yield return null;
    }

    private bool WasNextPressed() => interactAction.WasPressedThisFrame() || jumpAction.WasPressedThisFrame() || attackAction.WasPressedThisFrame();
}
