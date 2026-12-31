using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary> 「風の羽根を見つけた」などの短い知らせを、画面の下側に出す。続けて呼ぶと、順番に1つずつ出る </summary>
public class MessageUIScript : MonoBehaviour
{
    public static MessageUIScript Instance { get; private set; }

    [Header("知らせ全体をまとめた CanvasGroup をアタッチ")]
    [SerializeField] private CanvasGroup group;

    [Header("大きい文字の Text をアタッチ")]
    [SerializeField] private Text titleText;

    [Header("その下の、小さい文字の Text をアタッチ")]
    [SerializeField] private Text bodyText;

    [Header("何秒かけて現れる・消えるか")]
    [SerializeField] private float fadeTime = 0.3f;

    [Header("現れた後、何秒そのまま見せるか")]
    [SerializeField] private float showTime = 2.6f;

    private readonly Queue<(string title, string body)> messages = new Queue<(string title, string body)>();    // まだ出していない知らせ
    private Coroutine showCoroutine;    // 表示中の処理。表示していない時は null

    private void Awake()
    {
        // シングルトンの処理
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
    }

    private void Start()
    {
        if (group == null || titleText == null || bodyText == null)
        {
            Debug.LogError("[Unassigned] MessageUIScript に未割り当ての項目があります。", this);
            return;
        }

        if (showCoroutine == null) group.alpha = 0f;
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    /// <summary> 知らせが画面に出て、数秒後に自動で消える。前の知らせが出ている間は、それが消えてから出る </summary>
    public void Show(string title, string body)
    {
        if (group == null || titleText == null || bodyText == null) return;

        messages.Enqueue((title, body));
        if (showCoroutine == null) showCoroutine = StartCoroutine(ShowCoroutine());
    }

    private IEnumerator ShowCoroutine()
    {
        while (messages.Count > 0)
        {
            // 会話の窓と重なって読めなくなるため、会話が終わるまで待つ
            while (IsTalking) yield return null;

            (string title, string body) = messages.Dequeue();
            titleText.text = title;
            bodyText.text = body;
            yield return FadeCoroutine(targetAlpha: 1f);
            for (float time = 0f; time < showTime && !IsTalking; time += Time.deltaTime) yield return null;
            yield return FadeCoroutine(targetAlpha: 0f);
        }

        showCoroutine = null;
    }

    private static bool IsTalking => DialogueUIScript.Instance != null && DialogueUIScript.Instance.IsTalking;

    private IEnumerator FadeCoroutine(float targetAlpha)
    {
        while (!Mathf.Approximately(group.alpha, targetAlpha))
        {
            group.alpha = Mathf.MoveTowards(group.alpha, targetAlpha, Time.deltaTime / fadeTime);
            yield return null;
        }
    }
}
