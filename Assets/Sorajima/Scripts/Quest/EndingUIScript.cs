using System;
using System.Collections;
using UnityEngine;

/// <summary> 物語の終わりの画面を出す。消えた後は、そのまま島を歩き続けられる </summary>
public class EndingUIScript : MonoBehaviour
{
    public static EndingUIScript Instance { get; private set; }

    [Header("終わりの画面をまとめた CanvasGroup をアタッチ")]
    [SerializeField] private CanvasGroup group;

    [Header("主人公の PlayerMoveScript をアタッチ")]
    [SerializeField] private PlayerMoveScript player;

    [Header("何秒かけて現れる・消えるか")]
    [SerializeField] private float fadeTime = 2f;

    [Header("現れた後、何秒そのまま見せるか")]
    [SerializeField] private float showTime = 6f;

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
        if (group == null || player == null) Debug.LogError("[Unassigned] EndingUIScript に未割り当ての項目があります。", this);

        else group.alpha = 0f;
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    /// <summary> 終わりの画面が現れて、数秒後に自動で消える。その間、主人公は動けない。画面が全て隠れた時に onCovered が呼ばれる </summary>
    public void Show(Action onCovered = null) => StartCoroutine(ShowCoroutine(onCovered));

    private IEnumerator ShowCoroutine(Action onCovered)
    {
        player.SetControllable(false);
        yield return FadeCoroutine(targetAlpha: 1f);
        onCovered?.Invoke();
        yield return new WaitForSeconds(showTime);
        yield return FadeCoroutine(targetAlpha: 0f);
        player.SetControllable(true);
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
