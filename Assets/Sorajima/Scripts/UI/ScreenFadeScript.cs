using System.Collections;
using UnityEngine;

/// <summary> 画面全体を雲のような白で覆う・晴らす。場所を一気に移す時の、画面の飛びを隠すために使う </summary>
public class ScreenFadeScript : MonoBehaviour
{
    public static ScreenFadeScript Instance { get; private set; }

    [Header("画面を覆う画像の CanvasGroup をアタッチ")]
    [SerializeField] private CanvasGroup group;

    [Header("何秒かけて覆う・晴らすか")]
    [SerializeField] private float fadeTime = 0.45f;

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
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    /// <summary> isCovered が true なら画面が真っ白になり、false なら元の景色に戻る。終わるまで yield return で待てる </summary>
    public IEnumerator FadeCoroutine(bool isCovered)
    {
        float targetAlpha = isCovered ? 1f : 0f;
        while (!Mathf.Approximately(group.alpha, targetAlpha))
        {
            group.alpha = Mathf.MoveTowards(group.alpha, targetAlpha, Time.deltaTime / fadeTime);
            yield return null;
        }
    }
}
