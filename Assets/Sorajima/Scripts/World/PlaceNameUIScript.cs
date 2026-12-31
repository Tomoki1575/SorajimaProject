using System.Collections;
using UnityEngine;
using UnityEngine.UI;

/// <summary> 見つけた場所の名前を、画面の上側にふわっと出す </summary>
public class PlaceNameUIScript : MonoBehaviour
{
    public static PlaceNameUIScript Instance { get; private set; }

    [Header("名前と飾り線をまとめた CanvasGroup をアタッチ")]
    [SerializeField] private CanvasGroup group;

    [Header("名前を出す Text をアタッチ")]
    [SerializeField] private Text nameText;

    [Header("何秒かけて現れる・消えるか")]
    [SerializeField] private float fadeTime = 0.6f;

    [Header("現れた後、何秒そのまま見せるか")]
    [SerializeField] private float showTime = 2.4f;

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
        if (group == null) Debug.LogError("[Unassigned] group が割り当てられていません。", this);
        if (nameText == null) Debug.LogError("[Unassigned] nameText が割り当てられていません。", this);
        if (group != null) group.alpha = 0f;
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    /// <summary> 場所の名前が画面に出て、数秒後に自動で消える。表示中に呼ぶと、新しい名前に入れ替わる </summary>
    public void Show(string placeName)
    {
        if (group == null || nameText == null) return;

        // 前の表示が残っていると、2つの処理が透明度を取り合ってちらつくため止める
        if (showCoroutine != null) StopCoroutine(showCoroutine);

        nameText.text = placeName;
        showCoroutine = StartCoroutine(ShowCoroutine());
    }

    private IEnumerator ShowCoroutine()
    {
        yield return FadeCoroutine(targetAlpha: 1f);
        yield return new WaitForSeconds(showTime);
        yield return FadeCoroutine(targetAlpha: 0f);
        showCoroutine = null;
    }

    private IEnumerator FadeCoroutine(float targetAlpha)
    {
        while (!Mathf.Approximately(group.alpha, targetAlpha))
        {
            group.alpha = Mathf.MoveTowards(group.alpha, targetAlpha, Time.deltaTime / fadeTime);
            yield return null;
        }
    }
}
