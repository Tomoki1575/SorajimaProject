using UnityEngine;
using UnityEngine.InputSystem;

/// <summary> 主人公の後ろを追いかけるカメラ。マウス・矢印キー・右スティックで回せる </summary>
public class ThirdPersonCameraScript : MonoBehaviour
{
    [Header("追いかける相手（主人公）をアタッチ")]
    [SerializeField] private Transform target;

    // 位置の設定
    [Header("主人公の足元から何m上を見るか")]
    [SerializeField] private float lookHeight = 1.6f;

    [Header("主人公から何m離れるか")]
    [SerializeField] private float distance = 6.5f;

    [Header("滑空中は、主人公から何m離れるか。広げると、翼に隠れず行き先が見える")]
    [SerializeField] private float glideDistance = 10f;

    [Header("上下の動きに追いつくまでの時間（秒）。大きいほど段差で揺れにくい")]
    [SerializeField] private float heightSmoothTime = 0.1f;

    // 会話の設定
    [Header("会話中は、2人から何m離れるか")]
    [SerializeField] private float talkDistance = 3.4f;

    [Header("会話中は、何度横から2人を見るか。0 だと主人公の背中に相手が隠れる")]
    [SerializeField] private float talkAngle = 50f;

    // 回転の設定
    [Header("マウスの感度（1ピクセルで何度回るか）")]
    [SerializeField] private float mouseSensitivity = 0.12f;

    [Header("矢印キー・スティックで1秒に何度回るか")]
    [SerializeField] private float stickSpeed = 130f;

    [Header("見下ろせる限界の角度")]
    [SerializeField] private float maxPitch = 70f;

    [Header("見上げられる限界の角度")]
    [SerializeField] private float minPitch = -35f;

    // 壁よけの設定
    [Header("カメラの当たり判定の半径（m）。壁の中が見える時は大きくする")]
    [SerializeField] private float collisionRadius = 0.3f;

    [Header("カメラがよける物のレイヤー")]
    [SerializeField] private LayerMask collisionMask = ~0;

    private InputAction lookAction;
    private PlayerMoveScript playerMove;
    private Transform talkPartner;      // 会話の相手。会話をしていない時は null
    private float talkRate;             // 会話用の位置へ、どれだけ寄っているか（0〜1）
    private Vector3 talkOffset;         // 主人公から、2人の真ん中までのずれ
    private float currentDistance;      // 今、主人公から離れようとしている距離
    private float distanceVelocity;     // currentDistance の SmoothDamp が内部で使う速度
    private float yaw;                  // 左右の角度
    private float pitch = 15f;          // 上下の角度。＋で見下ろす
    private bool isTurningToView;       // 景色の方へ、ひとりでに回っている途中か
    private float viewYaw;              // 景色を見る左右の角度
    private float viewPitch;            // 景色を見る上下の角度
    private float viewSmoothTime;       // 景色の方へ向くまでの、おおよその時間（秒）
    private float yawVelocity;          // SmoothDampAngle が内部で使う速度
    private float pitchVelocity;        // SmoothDamp が内部で使う速度
    private float smoothedHeight;       // なめらかにした主人公の高さ
    private float heightVelocity;       // SmoothDamp が内部で使う速度

    private void Awake()
    {
        lookAction = InputSystem.actions.FindAction("Player/Look");
    }

    private void Start()
    {
        if (target == null)
        {
            Debug.LogError("[Unassigned] target が割り当てられていません。", this);
            enabled = false;
            return;
        }

        playerMove = target.GetComponent<PlayerMoveScript>();
        currentDistance = distance;
        yaw = target.eulerAngles.y;
        smoothedHeight = target.position.y;
    }

    private void OnEnable()
    {
        SetCursorLock(isLocked: true);
    }

    private void OnDisable()
    {
        SetCursorLock(isLocked: false);
    }

    private void Update()
    {
        // Esc でマウスカーソルを出し、画面クリックで操作に戻る
        if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame) SetCursorLock(isLocked: false);
        if (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame) SetCursorLock(isLocked: true);
    }

    // 主人公が動き終わった後に追いかけるため、LateUpdate で動かす。Update だと画面がガタつく
    private void LateUpdate()
    {
        UpdateAngles();
        UpdatePosition();
    }

    /// <summary> 主人公の真後ろへ、すぐに移る。主人公を離れた場所へ一気に移した時に使う </summary>
    public void ResetBehindTarget()
    {
        const float DefaultPitch = 12f;
        yaw = target.eulerAngles.y;
        pitch = DefaultPitch;
        isTurningToView = false;
        smoothedHeight = target.position.y;
        heightVelocity = 0f;
    }

    /// <summary> 景色の見える角度へ、smoothTime 秒くらいかけてゆっくり回る。カメラを操作すると、その場で止まる </summary>
    public void TurnToView(float targetYaw, float targetPitch, float smoothTime)
    {
        isTurningToView = true;
        viewYaw = targetYaw;
        viewPitch = targetPitch;
        viewSmoothTime = smoothTime;
        yawVelocity = 0f;
        pitchVelocity = 0f;
    }

    /// <summary> 景色の方へ、少しだけ近づく。ほぼ向き終わると止まる </summary>
    private void UpdateView()
    {
        const float EndAngle = 0.3f;
        yaw = Mathf.SmoothDampAngle(yaw, viewYaw, ref yawVelocity, viewSmoothTime);
        pitch = Mathf.SmoothDamp(pitch, viewPitch, ref pitchVelocity, viewSmoothTime);
        if (Mathf.Abs(Mathf.DeltaAngle(yaw, viewYaw)) < EndAngle && Mathf.Abs(pitch - viewPitch) < EndAngle) isTurningToView = false;
    }

    /// <summary> partner と主人公の2人が、横から映るように回り込む。partner を null にすると、いつもの動きに戻る </summary>
    public void SetTalkPartner(Transform partner) => talkPartner = partner;

    /// <summary> 会話の相手がいる間、2人を斜め横から見る角度と位置へ、少しずつ寄っていく </summary>
    private void UpdateTalk()
    {
        float smoothing = 1f - Mathf.Exp(-5f * Time.deltaTime);
        talkRate = Mathf.Lerp(talkRate, talkPartner != null ? 1f : 0f, smoothing);
        if (talkPartner == null) return;

        Vector3 toPartner = talkPartner.position - target.position;
        talkOffset = toPartner / 2f;

        // 左右のうち、今のカメラから近い方へ回り込む
        float partnerYaw = Mathf.Atan2(toPartner.x, toPartner.z) * Mathf.Rad2Deg;
        float side = Mathf.DeltaAngle(partnerYaw, yaw) >= 0f ? 1f : -1f;
        yaw = Mathf.LerpAngle(yaw, partnerYaw + talkAngle * side, smoothing);
        pitch = Mathf.Lerp(pitch, 6f, smoothing);
    }

    /// <summary> 入力された分だけ yaw と pitch が変わる。会話中は、操作では回らない </summary>
    private void UpdateAngles()
    {
        UpdateTalk();
        bool isCameraTaken = talkPartner != null || (playerMove != null && playerMove.State == PlayerMoveState.Ride);
        if (isCameraTaken) isTurningToView = false;
        if (talkPartner != null) return;

        // 飛射機に乗っている間は、飛んでいく方を後ろから見せる
        if (playerMove != null && playerMove.State == PlayerMoveState.Ride)
        {
            float smoothing = 1f - Mathf.Exp(-5f * Time.deltaTime);
            yaw = Mathf.LerpAngle(yaw, target.eulerAngles.y, smoothing);
            pitch = Mathf.Lerp(pitch, 4f, smoothing);
            return;
        }

        Vector2 look = lookAction.ReadValue<Vector2>();

        // マウスは「このフレームで動いた量」、キーとスティックは「倒している強さ」が届く
        // 後者だけ Time.deltaTime を掛けないと、フレームレートで回る速さが変わってしまう
        bool isPointer = lookAction.activeControl != null && lookAction.activeControl.device is Pointer;

        if (isPointer)
        {
            // カーソルが出ている間は、画面外の物を触っているのでカメラを回さない
            if (Cursor.lockState != CursorLockMode.Locked) return;
            look *= mouseSensitivity;
        }

        else
        {
            look *= stickSpeed * Time.deltaTime;
        }

        if (look != Vector2.zero) isTurningToView = false;
        if (isTurningToView) UpdateView();

        yaw += look.x;
        pitch = Mathf.Clamp(pitch - look.y, minPitch, maxPitch);
    }

    /// <summary> 角度と主人公の位置からカメラの位置が決まる。間に壁があれば、その手前まで近づく </summary>
    private void UpdatePosition()
    {
        // 飛射機などで速く上下している時は、置いていかれないように、すばやく追う
        float verticalSpeed = playerMove != null ? Mathf.Abs(playerMove.VerticalSpeed) : 0f;
        float smoothTime = Mathf.Lerp(heightSmoothTime, Mathf.Min(heightSmoothTime, 0.03f), Mathf.InverseLerp(10f, 25f, verticalSpeed));
        smoothedHeight = Mathf.SmoothDamp(smoothedHeight, target.position.y, ref heightVelocity, smoothTime);

        // 復帰などで一気に移動した時は、なめらかに追うと置いていかれるため即座に合わせる
        if (Mathf.Abs(smoothedHeight - target.position.y) > 5f) smoothedHeight = target.position.y;

        bool isFlying = playerMove != null && (playerMove.State == PlayerMoveState.Glide || playerMove.State == PlayerMoveState.Launch);
        currentDistance = Mathf.SmoothDamp(currentDistance, isFlying ? glideDistance : distance, ref distanceVelocity, 0.35f);

        Vector3 pivot = new Vector3(target.position.x, smoothedHeight + lookHeight, target.position.z) + talkOffset * talkRate;
        Quaternion rotation = Quaternion.Euler(pitch, yaw, 0f);
        Vector3 backward = rotation * Vector3.back;

        transform.SetPositionAndRotation(pivot + backward * GetSafeDistance(pivot, backward, Mathf.Lerp(currentDistance, talkDistance, talkRate)), rotation);
    }

    /// <summary> 壁や地面に埋まらずに離れられる距離を、maxDistance までで返す。主人公と会話の相手には反応しない </summary>
    private float GetSafeDistance(Vector3 pivot, Vector3 backward, float maxDistance)
    {
        float safeDistance = maxDistance;
        RaycastHit[] hits = Physics.SphereCastAll(pivot, collisionRadius, backward, maxDistance, collisionMask, QueryTriggerInteraction.Ignore);

        foreach (RaycastHit hit in hits)
        {
            if (hit.transform.IsChildOf(target)) continue;
            // 敵が後ろを通るたびに、カメラが前へ飛び出すのを防ぐ
            if (hit.collider is CharacterController) continue;
            if (talkPartner != null && hit.transform.IsChildOf(talkPartner)) continue;
            // 開始地点で既に触れている物は distance が 0 で返り、カメラが主人公に埋まるため無視する
            if (hit.distance <= 0f) continue;
            safeDistance = Mathf.Min(safeDistance, hit.distance);
        }

        return safeDistance;
    }

    private void SetCursorLock(bool isLocked)
    {
        Cursor.lockState = isLocked ? CursorLockMode.Locked : CursorLockMode.None;
        Cursor.visible = !isLocked;
    }
}
