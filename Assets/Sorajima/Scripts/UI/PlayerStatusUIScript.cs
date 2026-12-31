using UnityEngine;
using UnityEngine.UI;

/// <summary> 左上のハートと、主人公の横に出るスタミナの輪を、今の値に合わせる </summary>
// カメラが動き終わる前に位置を決めると、輪が主人公からずれて揺れるため、カメラより後に動かす
[DefaultExecutionOrder(100)]
public class PlayerStatusUIScript : MonoBehaviour
{
    [Header("PlayerHealthScript をアタッチ")]
    [SerializeField] private PlayerHealthScript health;

    [Header("PlayerStaminaScript をアタッチ")]
    [SerializeField] private PlayerStaminaScript stamina;

    [Header("主人公を映しているカメラをアタッチ")]
    [SerializeField] private Camera playerCamera;

    // ハートの設定
    [Header("ハートを並べる親をアタッチ。子の Image を左から順に使う")]
    [SerializeField] private RectTransform heartParent;

    [Header("残っているハートの色")]
    [SerializeField] private Color heartColor = new Color(1f, 0.36f, 0.40f);

    [Header("なくなったハートの色")]
    [SerializeField] private Color emptyHeartColor = new Color(0.10f, 0.16f, 0.28f, 0.55f);

    [Header("ハートが減った時に、何倍まで大きくなるか")]
    [SerializeField] private float heartPopScale = 1.5f;

    [Header("大きくなったハートが、何秒で元の大きさに戻るか")]
    [SerializeField] private float heartPopTime = 0.4f;

    // スタミナの設定
    [Header("スタミナの輪をまとめた CanvasGroup をアタッチ")]
    [SerializeField] private CanvasGroup staminaGroup;

    [Header("減っていく輪の Image をアタッチ（Image Type は Filled）")]
    [SerializeField] private Image staminaRing;

    [Header("ふだんの輪の色")]
    [SerializeField] private Color staminaColor = new Color(0.55f, 0.92f, 0.45f);

    [Header("息切れしている間の輪の色")]
    [SerializeField] private Color exhaustedColor = new Color(1f, 0.42f, 0.30f);

    [Header("主人公の足元から見た、輪の位置（右・上・前 に何mか）")]
    [SerializeField] private Vector3 staminaOffset = new Vector3(1.15f, 1.6f, 0f);

    [Header("カメラが近い時、体の端から輪の中心までを最大何ピクセル空けるか（1920×1080 の画面での値）")]
    [SerializeField] private float staminaMaxGap = 115f;

    [Header("満タンになった後、何秒かけて輪が消えるか")]
    [SerializeField] private float staminaFadeTime = 0.4f;

    private Image[] hearts;
    private int shownHealth = -1;       // 今画面に出しているハートの数。-1 は、まだ一度も出していない

    private void Start()
    {
        if (health == null || stamina == null || playerCamera == null || heartParent == null || staminaGroup == null || staminaRing == null)
        {
            Debug.LogError("[Unassigned] PlayerStatusUIScript に未割り当ての項目があります。", this);
            enabled = false;
            return;
        }

        hearts = heartParent.GetComponentsInChildren<Image>();
        if (hearts.Length < health.MaxHealth) Debug.LogWarning("[UI] ハートの画像が最大の数より少ないため、一部が表示されません。", this);
    }

    private void LateUpdate()
    {
        UpdateHearts();
        UpdateStamina();
    }

    private void UpdateHearts()
    {
        float shrinkSpeed = (heartPopScale - 1f) / Mathf.Max(0.01f, heartPopTime);
        foreach (Image heart in hearts) heart.transform.localScale = Vector3.MoveTowards(heart.transform.localScale, Vector3.one, shrinkSpeed * Time.deltaTime);

        if (shownHealth == health.Health) return;

        // 減ったハートを一瞬大きくして、ダメージを受けたと気付けるようにする
        for (int i = health.Health; i < shownHealth && i < hearts.Length; i++) hearts[i].transform.localScale = Vector3.one * heartPopScale;

        shownHealth = health.Health;
        for (int i = 0; i < hearts.Length; i++)
        {
            hearts[i].enabled = i < health.MaxHealth;
            hearts[i].color = i < shownHealth ? heartColor : emptyHeartColor;
        }
    }

    /// <summary> 輪の量・色・位置が今の値に合う。満タンの間は、景色の邪魔をしないように消える </summary>
    private void UpdateStamina()
    {
        staminaRing.fillAmount = stamina.Rate;
        staminaRing.color = stamina.IsExhausted ? exhaustedColor : staminaColor;

        // 減り始めたらすぐ見せ、消える時だけゆっくりにする
        if (!stamina.IsFull) staminaGroup.alpha = 1f;

        else staminaGroup.alpha = Mathf.MoveTowards(staminaGroup.alpha, 0f, Time.deltaTime / staminaFadeTime);

        // 主人公の向きではなくカメラの右側に置く。主人公の向きに合わせると、振り向くたびに左右へ飛び回るため
        Transform view = playerCamera.transform;
        Vector3 center = stamina.transform.position + Vector3.up * staminaOffset.y + view.forward * staminaOffset.z;
        Vector3 screenPosition = playerCamera.WorldToScreenPoint(center);
        screenPosition.x += GetStaminaDistance(center, screenPosition.x);
        screenPosition.z = 0f;
        staminaGroup.transform.position = screenPosition;
    }

    /// <summary> 主人公の中心から輪までを、画面の上で何ピクセル離すかを返す。center は輪と同じ高さの主人公の中心、centerX はその画面上の位置 </summary>
    private float GetStaminaDistance(Vector3 center, float centerX)
    {
        const float BodyHalfWidth = 0.33f;      // 主人公の中心から腕の外側まで（m）
        Vector3 right = playerCamera.transform.right;
        float distance = playerCamera.WorldToScreenPoint(center + right * staminaOffset.x).x - centerX;

        // 見上げるとカメラが地面に当たって近づき、同じ 1.15m でも画面では遠く離れて見える。そのため、体の端からのすき間に上限を付ける
        float bodyEdge = playerCamera.WorldToScreenPoint(center + right * BodyHalfWidth).x - centerX;
        float canvasScale = staminaGroup.transform.lossyScale.x;
        distance = Mathf.Min(distance, bodyEdge + staminaMaxGap * canvasScale);

        // 壁ぎわなどでカメラがさらに近づいても、画面の外へは出さない
        const float ScreenMargin = 50f;
        return Mathf.Min(distance, playerCamera.pixelWidth - ScreenMargin * canvasScale - centerX);
    }
}
