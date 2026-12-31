using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary> 主人公が今どんな動きをしているか </summary>
public enum PlayerMoveState
{
    Ground,     // 地面に立っている・歩いている・走っている
    Air,        // ジャンプ中・落下中
    Glide,      // グライダーで滑空中
    Return,     // 島から落ちて、足場へ戻されている途中
    Attack,     // 剣を振っている
    Dodge,      // すばやく動いて、攻撃をかわしている
    Ride,       // 飛射機に乗って、飛び出すのを待っている
    Launch,     // 飛射機で飛ばされている
}

// CharacterController がないと移動も当たり判定もできないため
[RequireComponent(typeof(CharacterController))]
// 走る・滑空するとスタミナが減り、島から落ちるとハートが減るため
[RequireComponent(typeof(PlayerStaminaScript), typeof(PlayerHealthScript))]
public class PlayerMoveScript : MonoBehaviour
{
    // 移動の設定
    [Header("歩く速さ（1秒に何m進むか）")]
    [SerializeField] private float walkSpeed = 5f;

    [Header("走る速さ（1秒に何m進むか）")]
    [SerializeField] private float runSpeed = 9f;

    [Header("地上での加速の強さ。大きいほどキビキビ動く")]
    [SerializeField] private float groundAcceleration = 45f;

    [Header("空中での加速の強さ。小さいほど空中で曲がりにくい")]
    [SerializeField] private float airAcceleration = 14f;

    [Header("進む方向へ振り向く速さ（1秒に何度回るか）")]
    [SerializeField] private float turnSpeed = 720f;

    // ジャンプの設定
    [Header("ジャンプで何mの高さまで届くか")]
    [SerializeField] private float jumpHeight = 1.8f;

    [Header("重力の強さ。現実は -9.81。強めにするとふわふわしない")]
    [SerializeField] private float gravity = -22f;

    [Header("落ちる速さの上限（1秒に何m落ちるか）")]
    [SerializeField] private float maxFallSpeed = 45f;

    [Header("足場から離れた後、何秒までジャンプを受け付けるか")]
    [SerializeField] private float coyoteTime = 0.12f;

    [Header("着地の何秒前からジャンプの入力を受け付けるか")]
    [SerializeField] private float jumpBufferTime = 0.12f;

    // グライダーの設定
    [Header("滑空で進む速さ（1秒に何m進むか）")]
    [SerializeField] private float glideSpeed = 11f;

    [Header("滑空中に落ちる速さ（1秒に何m落ちるか）。小さいほど遠くまで飛べる")]
    [SerializeField] private float glideFallSpeed = 2.4f;

    [Header("滑空中の加速の強さ。小さいほど、ゆったり曲がる")]
    [SerializeField] private float glideAcceleration = 9f;

    [Header("滑空中に進む方向へ振り向く速さ（1秒に何度回るか）")]
    [SerializeField] private float glideTurnSpeed = 150f;

    [Header("速く飛んでいる時にグライダーを開いた直後の、勢いを抑える強さ。大きいほど、すぐに操作が効く")]
    [SerializeField] private float glideOpenBrake = 60f;

    [Header("足元の地面まで何m以上あれば、グライダーを開けるか")]
    [SerializeField] private float glideMinHeight = 1.85f;

    // スタミナの設定
    [Header("走っている間、1秒にどれだけスタミナが減るか")]
    [SerializeField] private float runStaminaCost = 15f;

    [Header("走りながらジャンプした瞬間に、まとめて減るスタミナ")]
    [SerializeField] private float runJumpStaminaCost = 15f;

    [Header("滑空している間、1秒にどれだけスタミナが減るか")]
    [SerializeField] private float glideStaminaCost = 7f;

    // 戦いの設定
    [Header("剣を1回振るのにかかる時間（秒）")]
    [SerializeField] private float attackTime = 0.42f;

    [Header("剣を振りながら踏み込む速さ（1秒に何m進むか）")]
    [SerializeField] private float attackStepSpeed = 4.5f;

    [Header("回避で動く速さ（1秒に何m進むか）")]
    [SerializeField] private float dodgeSpeed = 11f;

    [Header("回避が続く時間（秒）。この間は攻撃が当たらない")]
    [SerializeField] private float dodgeTime = 0.38f;

    [Header("回避1回で減るスタミナ")]
    [SerializeField] private float dodgeStaminaCost = 18f;

    [Header("攻撃を受けた後、何秒間は次の攻撃が当たらないか")]
    [SerializeField] private float hitInvincibleTime = 1.2f;

    [Header("攻撃を受けた時に、押し戻される速さ（1秒に何m進むか）")]
    [SerializeField] private float knockbackSpeed = 9f;

    // 落下ダメージの設定
    [Header("何m以上落ちて着地すると、ハートが減るか")]
    [SerializeField] private float landingDamageHeight = 6f;

    [Header("上の高さから、さらに何m落ちるごとにハートがもう1つ減るか")]
    [SerializeField] private float landingDamageInterval = 6f;

    // 落下からの復帰の設定
    [Header("この高さより下に落ちたら、直前の足場に戻す")]
    [SerializeField] private float fallLimitY = -40f;

    [Header("島から落ちた時に減るハートの数")]
    [SerializeField] private int fallDamage = 1;

    [Header("戻る場所として記録しない、離れた小島の親をアタッチ")]
    [SerializeField] private Transform farIslets;

    [Header("カメラをアタッチ")]
    [SerializeField] private Transform cameraTransform;

    private const float StickToGroundSpeed = -4f;       // 接地中も少し下へ押し続ける速さ
    private const float MaxLandingAngle = 60f;          // これより急な崖に触れても、着地ではなく、まだ落ちている途中とみなす
    private const float SafePointInterval = 0.5f;       // 何秒ごとに戻る場所を記録するか
    private const float GlideBrake = 60f;               // グライダーを開いた時に、落ちる速さをどれだけ強く抑えるか
    private const float SafePointCheckRadius = 1.5f;    // 戻る場所の周り何mに地面があれば安全とするか

    private CharacterController controller;
    private PlayerStaminaScript stamina;
    private PlayerHealthScript health;
    private InputAction moveAction;
    private InputAction jumpAction;
    private InputAction sprintAction;
    private InputAction attackAction;
    private InputAction dodgeAction;

    private Vector3 horizontalVelocity;     // 横方向の速度（y は常に 0）
    private float verticalSpeed;            // 縦方向の速さ（上が＋）
    private float lastGroundedTime = -1f;   // 最後に地面にいた時刻
    private float lastJumpPressedTime = -1f;// 最後にジャンプが押された時刻
    private bool isRunningInAir;            // 空中で、走る速さを保っているか
    private float fallTopY;                 // 落ち始めてから、一番高かった所の高さ
    private float safePointTimer;           // 戻る場所を記録するまでの残り時間
    private Vector3 safePoint;              // 落下した時に戻る場所
    private Vector3 startPoint;             // ハートがなくなった時に戻る、最初の場所
    private Vector3 groundNormal = Vector3.up;      // 今触れている足元の面の向き
    private bool isControllable = true;     // 操作を受け付けるか。会話の間は false になる
    private float actionTime;               // 剣や回避の動きが始まってからの時間
    private bool isNextAttackQueued;        // 剣を振っている間に、次の攻撃のボタンが押されたか
    private Vector3 dodgeDirection;         // 回避で進む向き
    private float invincibleUntil = -1f;    // この時刻までは、攻撃が当たらない
    private bool isGlideSettling;           // グライダーを開いた直後で、飛ばされた勢いを抑えている途中か
    private float launchGravity;            // 飛射機で飛ばされている間の、重力の強さ
    private float glideFallReduction;       // 風の羽根で、滑空の落ちる速さがどれだけ遅くなっているか

    public PlayerMoveState State { get; private set; } = PlayerMoveState.Ground;

    /// <summary> 落ちた時に戻る、最後に立っていた安全な場所 </summary>
    public Vector3 SafePoint => safePoint;

    // 遅くしすぎて浮き続けないように、下限を付ける
    private float GlideFallSpeed => Mathf.Max(0.5f, glideFallSpeed - glideFallReduction);

    /// <summary> 横方向の速さ（m/秒）。見た目の動きやUIから読む </summary>
    public float HorizontalSpeed => horizontalVelocity.magnitude;

    /// <summary> 剣を振る動きや回避の動きが、どこまで進んだか（0〜1） </summary>
    public float ActionRate => Mathf.Clamp01(actionTime / (State == PlayerMoveState.Dodge ? dodgeTime : attackTime));

    /// <summary> 剣を振った回数。奇数回目と偶数回目で、振る向きを変えるために使う </summary>
    public int AttackCount { get; private set; }

    /// <summary> 攻撃を受けた直後で、体が点滅している間か </summary>
    public bool IsRecovering => Time.time < invincibleUntil;

    /// <summary> 縦方向の速さ（m/秒）。上昇中は＋、落下中は− </summary>
    public float VerticalSpeed => verticalSpeed;

    /// <summary> 走る速さに対する、今の速さの割合（0〜1） </summary>
    public float SpeedRate => Mathf.Clamp01(HorizontalSpeed / runSpeed);

    // 息切れしている間は、走るボタンを押していても歩く。ボタンを押していても、移動の入力がなければ走りに数えない
    private bool IsRunning => isControllable && sprintAction.IsPressed() && !stamina.IsExhausted && moveAction.ReadValue<Vector2>().sqrMagnitude > 0.01f;

    private bool IsOnSteepSlope => Vector3.Angle(groundNormal, Vector3.up) > controller.slopeLimit;

    private void Awake()
    {
        controller = GetComponent<CharacterController>();
        stamina = GetComponent<PlayerStaminaScript>();
        health = GetComponent<PlayerHealthScript>();
        safePoint = transform.position;
        startPoint = transform.position;
        fallTopY = transform.position.y;

        // Project Settings > Input System Package に登録された操作を使う
        // キーを変えたい時は InputSystem_Actions をダブルクリックして編集する
        moveAction = InputSystem.actions.FindAction("Player/Move");
        jumpAction = InputSystem.actions.FindAction("Player/Jump");
        sprintAction = InputSystem.actions.FindAction("Player/Sprint");
        attackAction = InputSystem.actions.FindAction("Player/Attack");
        // [Memo] : 最初から登録されている「しゃがむ」の操作を、回避に使う
        dodgeAction = InputSystem.actions.FindAction("Player/Crouch");
    }

    private void Start()
    {
        if (cameraTransform == null) Debug.LogError("[Unassigned] cameraTransform が割り当てられていません。", this);
        if (farIslets == null) Debug.LogWarning("[Unassigned] farIslets が割り当てられていません。離れた小島も、戻る場所として記録されます。", this);
    }

    private void Update()
    {
        if (cameraTransform == null) return;

        if (isControllable && jumpAction.WasPressedThisFrame()) lastJumpPressedTime = Time.time;

        switch (State)
        {
            case PlayerMoveState.Ground:
            {
                UpdateGround();
                break;
            }
            case PlayerMoveState.Air:
            {
                UpdateAir();
                break;
            }
            case PlayerMoveState.Glide:
            {
                UpdateGlide();
                break;
            }
            case PlayerMoveState.Attack:
            {
                UpdateAttack();
                break;
            }
            case PlayerMoveState.Dodge:
            {
                UpdateDodge();
                break;
            }
            case PlayerMoveState.Launch:
            {
                UpdateLaunch();
                break;
            }
            case PlayerMoveState.Return:
            {
                // 画面が白くなるまでは、そのまま落ち続けて見せる
                MoveCharacter();
                break;
            }
        }

        if (transform.position.y < fallLimitY && State != PlayerMoveState.Return) StartCoroutine(ReturnCoroutine(fallDamage));
    }

    /// <summary> 地上の1フレーム分だけ動く。ジャンプするか足場がなくなると Air に変わる </summary>
    private void UpdateGround()
    {
        lastGroundedTime = Time.time;
        UpdateHorizontalVelocity(IsRunning ? runSpeed : walkSpeed, groundAcceleration, turnSpeed);

        // 空中の速さは、足が地面を離れる時に決まる。空中で走るボタンを押しても、速くはならない
        isRunningInAir = IsRunning;

        if (IsRunning) stamina.Use(runStaminaCost);

        else stamina.Recover();

        // 0 にすると、下り坂で1フレームごとに浮いて Air と Ground を行き来してしまうため、少し下へ押し続ける
        verticalSpeed = StickToGroundSpeed;

        if (TryJump()) return;
        if (TryDodge() || TryAttack()) return;

        MoveCharacter();

        if (!controller.isGrounded)
        {
            // 押し付けていた分の速さが残っていると、崖から出た瞬間にガクッと落ちるため消す
            verticalSpeed = 0f;
            ChangeState(PlayerMoveState.Air);
            return;
        }

        if (TryTakeLandingDamage()) return;

        UpdateSafePoint();
    }

    /// <summary> 剣を振る1フレーム分だけ動く。前半だけ少し踏み込む。振り終わると、次の攻撃か Ground に変わる </summary>
    private void UpdateAttack()
    {
        const float StepRate = 0.45f;       // 動きの、最初のどれだけの間、踏み込むか
        const float CancelRate = 0.5f;      // ここまで進むと、残りの動きをやめて回避できる

        actionTime += Time.deltaTime;
        if (isControllable && attackAction.WasPressedThisFrame()) isNextAttackQueued = true;

        horizontalVelocity = ActionRate < StepRate ? transform.forward * attackStepSpeed : Vector3.MoveTowards(horizontalVelocity, Vector3.zero, groundAcceleration * Time.deltaTime);
        if (!MoveOnGround()) return;
        if (ActionRate >= CancelRate && TryDodge()) return;
        if (ActionRate < 1f) return;

        if (isNextAttackQueued && isControllable) StartAttack();

        else ChangeState(PlayerMoveState.Ground);
    }

    /// <summary> 回避の1フレーム分だけ動く。終わりに近づくほど遅くなり、終わると Ground に変わる </summary>
    private void UpdateDodge()
    {
        actionTime += Time.deltaTime;
        horizontalVelocity = dodgeDirection * Mathf.Lerp(dodgeSpeed, walkSpeed, ActionRate * ActionRate);
        if (!MoveOnGround()) return;

        if (ActionRate >= 1f) ChangeState(PlayerMoveState.Ground);
    }

    /// <summary> 剣や回避の途中で、地面に沿って移動する。足場がなくなった時は Air に変わり、false を返す </summary>
    private bool MoveOnGround()
    {
        lastGroundedTime = Time.time;
        fallTopY = transform.position.y;
        isRunningInAir = false;
        verticalSpeed = StickToGroundSpeed;
        MoveCharacter();
        if (controller.isGrounded) return true;

        verticalSpeed = 0f;
        ChangeState(PlayerMoveState.Air);
        return false;
    }

    /// <summary> 攻撃のボタンが押されていれば、Attack に変わって true を返す </summary>
    private bool TryAttack()
    {
        if (!isControllable || !attackAction.WasPressedThisFrame()) return false;

        StartAttack();
        return true;
    }

    private void StartAttack()
    {
        actionTime = 0f;
        isNextAttackQueued = false;
        AttackCount++;

        // 近くに敵がいればそちらへ、いなければ入力した方へ向く
        Vector3 direction = GetInputDirection();
        if (direction.sqrMagnitude < 0.01f) direction = transform.forward;
        EnemyScript enemy = EnemyScript.FindNearest(transform.position, direction);
        if (enemy != null) direction = Vector3.ProjectOnPlane(enemy.transform.position - transform.position, Vector3.up);
        if (direction.sqrMagnitude > 0.01f) transform.rotation = Quaternion.LookRotation(direction);

        ChangeState(PlayerMoveState.Attack);
    }

    /// <summary> 回避のボタンが押され、息切れしていなければ、Dodge に変わって true を返す。スタミナがまとめて減る </summary>
    private bool TryDodge()
    {
        if (!isControllable || stamina.IsExhausted) return false;

        // マウスで剣を振る時に押しやすいように、右クリックでも回避できるようにする
        bool isRightClicked = Mouse.current != null && Mouse.current.rightButton.wasPressedThisFrame;
        if (!dodgeAction.WasPressedThisFrame() && !isRightClicked) return false;

        dodgeDirection = GetInputDirection();
        if (dodgeDirection.sqrMagnitude < 0.01f) dodgeDirection = transform.forward;
        dodgeDirection.Normalize();
        transform.rotation = Quaternion.LookRotation(dodgeDirection);

        actionTime = 0f;
        stamina.UseAtOnce(dodgeStaminaCost);
        ChangeState(PlayerMoveState.Dodge);
        return true;
    }

    /// <summary>
    /// 敵の攻撃を受ける。ハートが damage 個減り、from から離れる向きへ押し戻されて true を返す。<br/>
    /// 回避中・会話中・攻撃を受けた直後は、何も起きずに false を返す。
    /// </summary>
    public bool TryTakeHit(int damage, Vector3 from)
    {
        if (IsRecovering || !isControllable || State == PlayerMoveState.Dodge || State == PlayerMoveState.Return) return false;
        if (State == PlayerMoveState.Ride || State == PlayerMoveState.Launch) return false;

        invincibleUntil = Time.time + hitInvincibleTime;
        health.TakeDamage(damage);
        horizontalVelocity = Vector3.ProjectOnPlane(transform.position - from, Vector3.up).normalized * knockbackSpeed;
        if (State == PlayerMoveState.Attack) ChangeState(PlayerMoveState.Ground);
        if (health.IsDead) StartCoroutine(ReturnCoroutine(damage: 0));
        return true;
    }

    /// <summary> 空中の1フレーム分だけ動く。歩ける足場に着くと Ground に変わる </summary>
    private void UpdateAir()
    {
        // [Memo] : 空中ではスタミナが減りも回復もしない。走りジャンプの分は、踏み切った時に TryJump がまとめて減らしている
        UpdateHorizontalVelocity(isRunningInAir ? runSpeed : walkSpeed, airAcceleration, turnSpeed);
        verticalSpeed = Mathf.Max(verticalSpeed + gravity * Time.deltaTime, -maxFallSpeed);
        fallTopY = Mathf.Max(fallTopY, transform.position.y);

        if (TryJump()) return;
        if (TryStartGlide()) return;

        MoveInAir();
    }

    /// <summary> 滑空の1フレーム分だけ動き、スタミナが減る。もう一度ジャンプを押すか息切れすると Air、着地すると Ground に変わる </summary>
    private void UpdateGlide()
    {
        stamina.Use(glideStaminaCost);
        // 滑空中はゆっくり下りるため、落ちた高さに数えない。途中で閉じると、そこから数え始める
        fallTopY = transform.position.y;

        if (jumpAction.WasPressedThisFrame() || stamina.IsExhausted)
        {
            // 閉じるために押した分が残っていると、着地した瞬間に勝手にジャンプしてしまうため消す
            lastJumpPressedTime = -1f;
            // 滑空の勢いを残す。歩く速さにすると、閉じた瞬間に空中で急に止まって見えるため
            isRunningInAir = true;
            ChangeState(PlayerMoveState.Air);
            return;
        }

        if (isGlideSettling) SettleGlide();

        else UpdateHorizontalVelocity(glideSpeed, glideAcceleration, glideTurnSpeed);

        // 上昇中は重力で自然に下降へ移し、速く落ちている時だけ強くブレーキをかける
        if (verticalSpeed > -GlideFallSpeed) verticalSpeed = Mathf.Max(verticalSpeed + gravity * Time.deltaTime, -GlideFallSpeed);

        else verticalSpeed = Mathf.MoveTowards(verticalSpeed, -GlideFallSpeed, GlideBrake * Time.deltaTime);

        MoveInAir();
    }

    /// <summary>
    /// グライダーを開いた直後の、飛ばされた勢いが抑えられ、入力した方へすぐに進み始める。<br/>
    /// 滑空の速さになるまで続く。入力がなければ、今飛んでいる方へそのまま滑空する
    /// </summary>
    private void SettleGlide()
    {
        // [重要] : 普段の滑空の加速だけだと、体は入力した方を向くのに勢いが数秒残り、横へ流されて見えてしまう
        Vector3 direction = GetInputDirection();
        if (direction.sqrMagnitude < 0.01f) direction = horizontalVelocity.normalized;

        Vector3 targetVelocity = direction * glideSpeed;
        float brake = glideOpenBrake * Time.deltaTime;
        horizontalVelocity = Vector3.MoveTowards(horizontalVelocity, targetVelocity, brake);
        if (verticalSpeed > 0f) verticalSpeed = Mathf.Max(verticalSpeed - brake, 0f);

        // 体は、入力した方ではなく実際に進んでいる方へ向ける
        if (horizontalVelocity.sqrMagnitude > 1f)
        {
            Quaternion targetRotation = Quaternion.LookRotation(horizontalVelocity);
            transform.rotation = Quaternion.RotateTowards(transform.rotation, targetRotation, turnSpeed * Time.deltaTime);
        }

        if (horizontalVelocity == targetVelocity) isGlideSettling = false;
    }

    /// <summary> 飛射機に乗り、yaw（度）の方を向いて動かなくなる。この後は SetRidePosition で動かし、Launch で飛ばす </summary>
    public void BeginRide(float yaw)
    {
        // 乗り込む途中で、飛射機の台に引っかからないようにする
        controller.enabled = false;
        transform.rotation = Quaternion.Euler(0f, yaw, 0f);
        horizontalVelocity = Vector3.zero;
        verticalSpeed = 0f;
        lastJumpPressedTime = -1f;
        lastGroundedTime = -1f;
        ChangeState(PlayerMoveState.Ride);
    }

    /// <summary> 飛射機に乗っている間、足元の位置を動かす </summary>
    public void SetRidePosition(Vector3 position) => transform.position = position;

    /// <summary> velocity の速度で飛び出す。グライダーを開かなければ、決まった道筋を通って、傷を負わずに着地する </summary>
    public void Launch(Vector3 velocity, float gravityStrength)
    {
        controller.enabled = true;
        horizontalVelocity = new Vector3(velocity.x, 0f, velocity.z);
        verticalSpeed = velocity.y;
        launchGravity = gravityStrength;
        // 走って息切れしたまま乗ると、グライダーを開けず、着地するまで何も操作できなくなってしまうため
        stamina.RecoverAll();
        ChangeState(PlayerMoveState.Launch);
    }

    /// <summary> 飛射機で飛ばされる1フレーム分だけ動く。途中でグライダーを開くと Glide、何かにぶつかると Air、着地すると Ground に変わる </summary>
    private void UpdateLaunch()
    {
        // 風に包まれて飛んでいる間は、落ちた高さに数えない
        fallTopY = transform.position.y;
        if (isControllable && TryStartGlide()) return;

        // [重要] : 重力を動く前と後に半分ずつ掛ける。まとめて掛けると、フレームレートによって着地する所がずれてしまう
        verticalSpeed -= launchGravity * Time.deltaTime / 2f;
        CollisionFlags hitFlags = MoveCharacter();
        verticalSpeed = Mathf.Max(verticalSpeed - launchGravity * Time.deltaTime / 2f, -maxFallSpeed);

        if (controller.isGrounded && verticalSpeed <= 0f)
        {
            horizontalVelocity = Vector3.ClampMagnitude(horizontalVelocity, walkSpeed);
            ChangeState(PlayerMoveState.Ground);
            return;
        }

        if ((hitFlags & (CollisionFlags.Sides | CollisionFlags.Above)) == 0) return;

        // 壁や天井にぶつかった時は勢いをなくし、普通の落下に戻す
        horizontalVelocity = Vector3.zero;
        verticalSpeed = Mathf.Min(verticalSpeed, 0f);
        isRunningInAir = false;
        ChangeState(PlayerMoveState.Air);
    }

    /// <summary> 空中で1フレーム分だけ移動する。歩ける足場に着くと Ground に変わる </summary>
    private void MoveInAir()
    {
        CollisionFlags hitFlags = MoveCharacter();

        // 天井に頭をぶつけたら上昇をやめる。これをしないと天井に張り付いて見える
        if ((hitFlags & CollisionFlags.Above) != 0 && verticalSpeed > 0f) verticalSpeed = 0f;

        if (controller.isGrounded && verticalSpeed <= 0f) ChangeState(PlayerMoveState.Ground);
    }

    /// <summary> 着地した時に、落ちた高さに合わせてハートが減る。ハートがなくなって、最初の場所へ戻り始めたら true を返す </summary>
    private bool TryTakeLandingDamage()
    {
        // 切り立った崖をこすりながら落ちた時に、無傷にならないようにする
        if (Vector3.Angle(groundNormal, Vector3.up) > MaxLandingAngle) return false;

        float height = fallTopY - transform.position.y;
        fallTopY = transform.position.y;
        if (height < landingDamageHeight) return false;

        int damage = 1 + Mathf.FloorToInt((height - landingDamageHeight) / Mathf.Max(0.1f, landingDamageInterval));
        Debug.Log($"[Player] {height:F1}m 落ちて着地しました。");
        horizontalVelocity = Vector3.zero;
        health.TakeDamage(damage);
        if (!health.IsDead) return false;

        StartCoroutine(ReturnCoroutine(damage: 0));
        return true;
    }

    /// <summary> 空中でジャンプが押され、スタミナと高さが足りていれば、Glide に変わって true を返す </summary>
    private bool TryStartGlide()
    {
        if (!jumpAction.WasPressedThisFrame()) return false;
        if (stamina.IsExhausted) return false;

        // 地面のすぐ上では開かない。着地の直前に押した分は、次のジャンプの先行入力として使うため
        if (Physics.Raycast(transform.position + Vector3.up * 0.1f, Vector3.down, glideMinHeight + 0.1f)) return false;

        lastJumpPressedTime = -1f;
        isGlideSettling = HorizontalSpeed > glideSpeed;
        ChangeState(PlayerMoveState.Glide);
        return true;
    }

    /// <summary>
    /// ジャンプの条件がそろっていれば飛び上がり、Air に変わって true を返す。<br/>
    /// 足場から離れた直後や着地の直前に押した分も、受付時間内なら成功する。<br/>
    /// 走りながら飛ぶと、スタミナがまとめて減る。
    /// </summary>
    private bool TryJump()
    {
        bool isPressedRecently = lastJumpPressedTime >= 0f && Time.time - lastJumpPressedTime <= jumpBufferTime;
        bool wasGroundedRecently = lastGroundedTime >= 0f && Time.time - lastGroundedTime <= coyoteTime;
        if (!isPressedRecently || !wasGroundedRecently) return false;

        // 急斜面でジャンプを連打すると、登れないはずの崖を登れてしまうため禁止する
        if (IsOnSteepSlope) return false;

        // 1回の入力で2回飛ばないように、両方の記録を消す
        lastJumpPressedTime = -1f;
        lastGroundedTime = -1f;

        // 空中で少しずつ減らす代わりに、踏み切った時にまとめて減らす。減らさないと、走りジャンプの繰り返しが走るより得になってしまう
        if (isRunningInAir) stamina.UseAtOnce(runJumpStaminaCost);

        // 初速 ＝ √(2 × 重力 × 高さ) より。例: 重力22、高さ1.8m なら 約8.9m/秒
        verticalSpeed = Mathf.Sqrt(2f * -gravity * jumpHeight);
        MoveCharacter();
        ChangeState(PlayerMoveState.Air);
        return true;
    }

    /// <summary> 入力に合わせて horizontalVelocity を近づけ、進む方向へ体を向ける </summary>
    private void UpdateHorizontalVelocity(float speed, float acceleration, float rotateSpeed)
    {
        Vector3 direction = GetInputDirection();
        horizontalVelocity = Vector3.MoveTowards(horizontalVelocity, direction * speed, acceleration * Time.deltaTime);

        if (direction.sqrMagnitude < 0.01f) return;

        Quaternion targetRotation = Quaternion.LookRotation(direction);
        transform.rotation = Quaternion.RotateTowards(transform.rotation, targetRotation, rotateSpeed * Time.deltaTime);
    }

    /// <summary> 入力した向きを返す。長さは、倒した強さ（0〜1）になる </summary>
    private Vector3 GetInputDirection()
    {
        Vector2 input = isControllable ? Vector2.ClampMagnitude(moveAction.ReadValue<Vector2>(), 1f) : Vector2.zero;

        // カメラが見ている方向を「前」にする。上下の傾きは移動に関係ないため消す
        Vector3 forward = Vector3.ProjectOnPlane(cameraTransform.forward, Vector3.up).normalized;
        Vector3 right = Vector3.ProjectOnPlane(cameraTransform.right, Vector3.up).normalized;
        return forward * input.y + right * input.x;
    }

    /// <summary> 今の速度で実際に移動し、どこかにぶつかったかを返す。急斜面の上では下へ滑らせる </summary>
    private CollisionFlags MoveCharacter()
    {
        Vector3 velocity = horizontalVelocity;

        if (State == PlayerMoveState.Ground && IsOnSteepSlope)
        {
            // 斜面に沿った下向きの方向 ＝ 重力の向きを斜面に投影したもの
            Vector3 slideDirection = Vector3.ProjectOnPlane(Vector3.down, groundNormal).normalized;
            velocity = slideDirection * runSpeed;
        }

        velocity.y += verticalSpeed;

        // OnControllerColliderHit で上書きされる。何にも触れなければ平らな扱いに戻る
        groundNormal = Vector3.up;
        return controller.Move(velocity * Time.deltaTime);
    }

    /// <summary> controller.Move 中に何かへ触れると Unity から呼ばれ、足元の面の向きが groundNormal に残る </summary>
    private void OnControllerColliderHit(ControllerColliderHit hit)
    {
        // 横の壁や天井は足元ではないため無視する
        if (hit.normal.y < 0.1f) return;
        groundNormal = hit.normal;
    }

    /// <summary> 一定時間ごとに、今いる場所を「落ちた時に戻る場所」として記録する </summary>
    private void UpdateSafePoint()
    {
        safePointTimer -= Time.deltaTime;
        if (safePointTimer > 0f) return;

        safePointTimer = SafePointInterval;

        // 崖のふちを記録すると、戻った直後にまた落ちてしまうため、前後左右にも地面がある時だけ記録する
        if (IsOnSteepSlope) return;
        if (!HasGroundAt(Vector3.forward) || !HasGroundAt(Vector3.back)) return;
        if (!HasGroundAt(Vector3.left) || !HasGroundAt(Vector3.right)) return;
        if (IsOnFarIslet()) return;

        safePoint = transform.position;
    }

    private bool HasGroundAt(Vector3 direction)
    {
        Vector3 origin = transform.position + direction * SafePointCheckRadius + Vector3.up * 1.5f;
        return Physics.Raycast(origin, Vector3.down, 3.5f);
    }

    /// <summary>
    /// 滑空でしか行けない、離れた小島に立っているかを返す。<br/>
    /// 小島を戻る場所にすると、本島へ飛んで帰れない低い島から出られなくなるため、区別する。
    /// </summary>
    private bool IsOnFarIslet()
    {
        if (farIslets == null) return false;
        if (!Physics.Raycast(transform.position + Vector3.up * 0.5f, Vector3.down, out RaycastHit hit, 2f)) return false;
        return hit.transform.IsChildOf(farIslets);
    }

    /// <summary>
    /// ハートが damage 個減り、画面が白くなった後、最後に記録した安全な場所に戻る。<br/>
    /// ハートがなくなった時は、最初の場所に戻ってハートが全て回復する。
    /// </summary>
    private IEnumerator ReturnCoroutine(int damage)
    {
        ChangeState(PlayerMoveState.Return);
        health.TakeDamage(damage);

        ScreenFadeScript fade = ScreenFadeScript.Instance;
        if (fade != null) yield return fade.FadeCoroutine(isCovered: true);

        if (health.IsDead)
        {
            Debug.Log("[Player] ハートがなくなったため、最初の場所に戻します。");
            health.RecoverAll();
            safePoint = startPoint;
        }

        Teleport(safePoint + Vector3.up * 0.5f);
        stamina.RecoverAll();
        ChangeState(PlayerMoveState.Air);

        if (fade != null) yield return fade.FadeCoroutine(isCovered: false);
    }

    /// <summary> 操作を受け付けているか。会話や終わりの画面の間は false になる </summary>
    public bool IsControllable => isControllable;

    /// <summary> false にすると、移動やジャンプの操作を受け付けなくなる。会話や終わりの画面の間に使う </summary>
    public void SetControllable(bool canControl)
    {
        isControllable = canControl;
        // 会話を閉じたボタンで、そのままジャンプしないようにする
        lastJumpPressedTime = -1f;
    }

    /// <summary> 滑空中に落ちる速さが、元の設定より amount（m/秒）だけ遅くなる。前に遅くした分は置きかわる </summary>
    public void SetGlideFallReduction(float amount) => glideFallReduction = amount;

    /// <summary> 今の動きをやめて position に立ち、yaw（度）の方を向く。落ちた時に戻る場所も、ここになる。セーブデータの続きから始める時などに使う </summary>
    public void RestoreAt(Vector3 position, float yaw)
    {
        safePoint = position;
        transform.rotation = Quaternion.Euler(0f, yaw, 0f);
        Teleport(position + Vector3.up * 0.1f);
        // 滑空や飛射機で飛んでいる途中に移しても、その場で立てるようにする
        ChangeState(PlayerMoveState.Air);
    }

    /// <summary> 当たり判定を無視して position へ一気に移り、速度が 0 になる </summary>
    private void Teleport(Vector3 position)
    {
        // [重要] : CharacterController は有効なままだと transform.position の変更を打ち消すことがある
        controller.enabled = false;
        transform.position = position;
        controller.enabled = true;

        horizontalVelocity = Vector3.zero;
        verticalSpeed = 0f;
        isRunningInAir = false;
        fallTopY = position.y;
    }

    /// <summary> 動きの状態を切り替える。状態を変える時は、必ずこれを通す </summary>
    private void ChangeState(PlayerMoveState next)
    {
        // 多重判定の対策
        if (State == next) return;

        State = next;
    }

#if UNITY_EDITOR
    private void OnDrawGizmosSelected()
    {
        // 黄色 ＝ 落ちた時に戻る場所
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(safePoint, 0.5f);
    }
#endif
}
