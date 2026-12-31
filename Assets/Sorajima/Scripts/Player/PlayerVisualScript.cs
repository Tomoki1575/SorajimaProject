using UnityEngine;

/// <summary>
/// 主人公の骨を計算で動かし、立つ・歩く・走る・跳ぶ・落ちる・滑空の見た目を付ける。<br/>
/// [Memo] : 市販のモデルと Animator に入れ替えたら、このスクリプトは外してよい
/// </summary>
public class PlayerVisualScript : MonoBehaviour
{
    [Header("PlayerMoveScript をアタッチ")]
    [SerializeField] private PlayerMoveScript playerMove;

    [Header("骨とグライダーをまとめた、体全体をアタッチ")]
    [SerializeField] private Transform body;

    // 骨の設定。「主人公の見た目だけ作り直す」を実行すると、自動で入る
    [Header("腰の骨をアタッチ")]
    [SerializeField] private Transform hips;

    [Header("背骨をアタッチ")]
    [SerializeField] private Transform spine;

    [Header("胸の骨をアタッチ")]
    [SerializeField] private Transform chest;

    [Header("首の骨をアタッチ")]
    [SerializeField] private Transform neck;

    [Header("頭の骨をアタッチ")]
    [SerializeField] private Transform head;

    [Header("右のまぶたの骨をアタッチ")]
    [SerializeField] private Transform rightEyelid;

    [Header("左のまぶたの骨をアタッチ")]
    [SerializeField] private Transform leftEyelid;

    [Header("右の二の腕の骨をアタッチ")]
    [SerializeField] private Transform rightUpperArm;

    [Header("左の二の腕の骨をアタッチ")]
    [SerializeField] private Transform leftUpperArm;

    [Header("右のひじから先の骨をアタッチ")]
    [SerializeField] private Transform rightLowerArm;

    [Header("左のひじから先の骨をアタッチ")]
    [SerializeField] private Transform leftLowerArm;

    [Header("右手の骨をアタッチ")]
    [SerializeField] private Transform rightHand;

    [Header("左手の骨をアタッチ")]
    [SerializeField] private Transform leftHand;

    [Header("右手の指の骨をアタッチ")]
    [SerializeField] private Transform rightFingers;

    [Header("左手の指の骨をアタッチ")]
    [SerializeField] private Transform leftFingers;

    [Header("右の太ももの骨をアタッチ")]
    [SerializeField] private Transform rightUpperLeg;

    [Header("左の太ももの骨をアタッチ")]
    [SerializeField] private Transform leftUpperLeg;

    [Header("右のすねの骨をアタッチ")]
    [SerializeField] private Transform rightLowerLeg;

    [Header("左のすねの骨をアタッチ")]
    [SerializeField] private Transform leftLowerLeg;

    [Header("右足の骨をアタッチ")]
    [SerializeField] private Transform rightFoot;

    [Header("左足の骨をアタッチ")]
    [SerializeField] private Transform leftFoot;

    [Header("マフラーの付け根の骨をアタッチ")]
    [SerializeField] private Transform scarfUpper;

    [Header("マフラーの先の骨をアタッチ")]
    [SerializeField] private Transform scarfLower;

    // グライダーの設定
    [Header("グライダー全体をアタッチ")]
    [SerializeField] private Transform glider;

    [Header("翼の先に引く、風の線をアタッチ")]
    [SerializeField] private TrailRenderer[] windTrails;

    [Header("グライダーが開く・閉じるまでの時間（秒）")]
    [SerializeField] private float gliderOpenTime = 0.18f;

    [Header("滑空中に体を前へ何度倒すか")]
    [SerializeField] private float glideLeanAngle = 14f;

    [Header("滑空中に曲がる時、体を横へ最大で何度傾けるか")]
    [SerializeField] private float glideMaxRollAngle = 24f;

    // 動きの設定
    [Header("歩いている時、1m進むごとに手足の動きがどれだけ進むか（一周で約6.28）")]
    [SerializeField] private float walkStrideRate = 1.95f;

    [Header("歩いている時に、太ももを前後へ何度まで振るか")]
    [SerializeField] private float walkLegAngle = 48f;

    [Header("歩いている時に、腕を前後へ何度まで振るか")]
    [SerializeField] private float walkArmAngle = 46f;

    [Header("走っている時、1m進むごとに手足の動きがどれだけ進むか。小さいほど歩幅が広く、足の回転がゆっくりになる")]
    [SerializeField] private float runStrideRate = 1.7f;

    [Header("走っている時に、腕を前後へ何度まで振るか")]
    [SerializeField] private float runArmAngle = 54f;

    [Header("走っている時に、体を前へ何度倒すか")]
    [SerializeField] private float runLeanAngle = 19f;

    [Header("走っている時に、体が上下する幅（m）")]
    [SerializeField] private float runBounceHeight = 0.055f;

    // 足を地面に合わせる設定
    [Header("坂や段差に合わせて、足を最大で何m上げ下げするか")]
    [SerializeField] private float maxFootOffset = 0.35f;

    [Header("足の裏を、地面の傾きに最大で何度まで合わせるか")]
    [SerializeField] private float maxFootTilt = 40f;

    [Header("地面の高さが変わった時に、足が合うまでの速さ。大きいほど早く合う")]
    [SerializeField] private float footFollowSpeed = 22f;

    [Header("まばたきの間隔（秒）。最短と最長の間で、毎回変わる")]
    [SerializeField] private Vector2 blinkInterval = new Vector2(1.8f, 5f);

    [Header("1回のまばたきにかける時間（秒）")]
    [SerializeField] private float blinkTime = 0.18f;

    [Header("別の動きの姿勢へ、何秒かけて変わるか")]
    [SerializeField] private float poseBlendTime = 0.16f;

    /// <summary> 1フレーム分の姿勢。角度は x が前後で、＋にすると手足は後ろへ、胴は前へ傾く </summary>
    private struct Pose
    {
        public Vector3 Hips, Spine, Chest, Neck, Head;
        public Vector3 RightUpperArm, LeftUpperArm, RightUpperLeg, LeftUpperLeg;
        public float RightElbow, LeftElbow;     // ひじを曲げる角度
        public float RightKnee, LeftKnee;       // ひざを曲げる角度
        public float RightFoot, LeftFoot;       // つま先を下げる角度
        public float HandTwist;                 // 手のひらを、内向きから前向きへ回す角度
        public float FingerCurl;                // 指を握る角度
        public float RightPlant, LeftPlant;     // 足の裏を地面に付ける強さ（0〜1）。0でも、地面にめり込む分は持ち上がる
        public float RunLowering;               // 走っている時に、まっすぐ立った高さから腰を下げる量（m）
        public float RunRate;                   // 走りの動きの割合（0で歩き、1で走り）
    }

    /// <summary> 片足の真下にある地面の様子 </summary>
    private struct FootGround
    {
        public float Offset;        // 主人公の足元の高さと比べて、地面が何m高いか（低ければ−）
        public Vector3 Normal;      // 地面の向き
    }

    private const float AnkleHeight = 0.085f;   // 足首から足の裏までの高さ

    private FootGround rightGround = new FootGround { Normal = Vector3.up };
    private FootGround leftGround = new FootGround { Normal = Vector3.up };
    private float plantRate;                    // 足を地面に合わせる強さ（0で合わせない、1で完全に合わせる）

    private Transform[] bones;                  // 姿勢を付ける全ての骨
    private Quaternion[] blendRotations;        // 動きが変わった瞬間の、それぞれの骨の向き
    private float blendRate = 1f;               // 新しい姿勢への変わり具合（1で変わりきった）
    private PlayerMoveState lastState;
    private int lastAttackCount;                // 1フレーム前の、剣を振った回数
    private Renderer model;                     // 体のメッシュ。攻撃を受けた後に点滅させる

    private float stride;               // 手足の動きの進み具合
    private Vector3 hipsStartPosition;  // 腰の骨の元の位置
    private Vector3 hipsPosePosition;   // 地面の傾きに合わせて下げる前の、腰の位置
    private float legLength;            // 腰から足の裏までの、まっすぐ立った時の長さ
    private Quaternion eyelidOpenRotation;      // 目を開けている時の、まぶたの向き
    private float blinkTimer = 2f;      // 次のまばたきまでの残り時間。0 より小さい間は、まばたきの最中
    private float scarfLift;            // 今、マフラーが何度なびいているか
    private float gliderOpenRate;       // グライダーの開き具合（0で閉じている、1で開ききっている）
    private float lastYaw;              // 1フレーム前に向いていた角度
    private float turnLean;             // 曲がる方へ体を傾ける強さ（-1〜1）

    private void Start()
    {
        bones = new[]
        {
            hips, spine, chest, neck, head, rightUpperArm, leftUpperArm, rightLowerArm, leftLowerArm, rightHand, leftHand, rightFingers, leftFingers,
            rightUpperLeg, leftUpperLeg, rightLowerLeg, leftLowerLeg, rightFoot, leftFoot,
        };

        bool isAssigned = playerMove != null && body != null && glider != null && scarfUpper != null && scarfLower != null && rightEyelid != null && leftEyelid != null;
        if (!isAssigned || System.Array.Exists(bones, bone => bone == null))
        {
            Debug.LogError("[Unassigned] PlayerVisualScript に未割り当ての項目があります。メニュー「空島/主人公の見た目だけ作り直す」で直せます。", this);
            enabled = false;
            return;
        }

        blendRotations = new Quaternion[bones.Length];
        hipsStartPosition = hips.localPosition;
        hipsPosePosition = hipsStartPosition;
        eyelidOpenRotation = rightEyelid.localRotation;
        legLength = GetFootDepth(rightUpperLeg, rightLowerLeg, rightFoot);
        lastYaw = transform.eulerAngles.y;
        lastState = playerMove.State;
        model = body.GetComponentInChildren<SkinnedMeshRenderer>();
    }

    /// <summary> 足が地面に付いている動きの途中か </summary>
    private bool IsOnFoot => playerMove.State == PlayerMoveState.Ground || playerMove.State == PlayerMoveState.Attack || playerMove.State == PlayerMoveState.Dodge;

    // 移動が終わった後の位置で地面を調べるため、LateUpdate で動かす。Update だと、足が1フレーム前の地面に合ってしまう
    private void LateUpdate()
    {
        bool isGliding = playerMove.State == PlayerMoveState.Glide;
        UpdateTurnLean();
        UpdateGlider(isGliding);
        UpdateBodyTilt(isGliding);

        // 続けて剣を振った時は、状態が同じままなので、振った回数でも見分ける
        if (playerMove.State != lastState || playerMove.AttackCount != lastAttackCount) StartBlend();

        Pose pose = GetPose();
        ApplyPose(pose);
        PlantFeet(pose);
        UpdateScarf(isGliding);
        UpdateBlink();

        // 攻撃を受けた後は、次の攻撃が当たらない間だけ点滅させる
        const float FlickerInterval = 0.09f;
        model.enabled = !playerMove.IsRecovering || Mathf.Repeat(Time.time, FlickerInterval * 2f) < FlickerInterval;
    }

    /// <summary> 今の姿勢を覚える。この後 poseBlendTime の間、ここから新しい動きの姿勢へなめらかに変わる </summary>
    private void StartBlend()
    {
        lastState = playerMove.State;
        lastAttackCount = playerMove.AttackCount;
        blendRate = 0f;
        for (int i = 0; i < bones.Length; i++) blendRotations[i] = bones[i].localRotation;
    }

    private Pose GetPose()
    {
        switch (playerMove.State)
        {
            case PlayerMoveState.Ground:
            {
                return GetGroundPose();
            }
            case PlayerMoveState.Glide:
            {
                return GetGlidePose();
            }
            case PlayerMoveState.Attack:
            {
                return GetAttackPose(playerMove.ActionRate, isBackhand: playerMove.AttackCount % 2 == 0);
            }
            case PlayerMoveState.Dodge:
            {
                return GetDodgePose(playerMove.ActionRate);
            }
            case PlayerMoveState.Ride:
            {
                return GetRidePose();
            }
            case PlayerMoveState.Launch:
            {
                return GetLaunchPose();
            }
            default:
            {
                return GetAirPose();
            }
        }
    }

    /// <summary> 歩きと走りの姿勢を、今の速さの割合で混ぜて返す </summary>
    private Pose GetGroundPose()
    {
        const float WalkSpeedRate = 0.64f;      // ここまでは歩き。走る速さを 1 とした割合。PlayerMoveScript の 歩く速さ÷走る速さ より大きくする
        const float RunSpeedRate = 0.9f;        // ここからは完全に走り

        float speedRate = playerMove.SpeedRate;
        float runRate = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(WalkSpeedRate, RunSpeedRate, speedRate));

        // 時間ではなく進んだ距離で動かす。時間で動かすと、速さが変わった時に足が滑って見えるため
        // ゆっくり歩く時は歩幅が狭くなるため、同じ距離でも多めに進める
        float strideRate = Mathf.Lerp(walkStrideRate * 1.7f, walkStrideRate, speedRate * 1.6f);
        strideRate = Mathf.Lerp(strideRate, runStrideRate, runRate);
        stride = Mathf.Repeat(stride + playerMove.HorizontalSpeed * strideRate * Time.deltaTime, Mathf.PI * 2f);

        if (runRate <= 0f) return GetWalkPose(speedRate);

        return LerpPose(GetWalkPose(Mathf.Min(speedRate, WalkSpeedRate)), GetRunPose(), runRate);
    }

    /// <summary> 立ち姿と歩き姿を、speedRate の割合で混ぜて返す </summary>
    private Pose GetWalkPose(float speedRate)
    {
        // 歩き始めの一歩目から、しっかり振る
        float moveRate = Mathf.Sqrt(speedRate);
        float swing = Mathf.Sin(stride);
        float breath = Mathf.Sin(Time.time * 1.9f);

        var pose = new Pose();
        SetWalkLeg(stride, moveRate, speedRate, out pose.RightUpperLeg, out pose.RightKnee, out pose.RightFoot);
        SetWalkLeg(stride + Mathf.PI, moveRate, speedRate, out pose.LeftUpperLeg, out pose.LeftKnee, out pose.LeftFoot);

        // 立っている時は、足を少し開いて片ひざをゆるめる
        float idleRate = 1f - Mathf.Clamp01(speedRate * 4f);
        pose.RightUpperLeg += new Vector3(-3f, 6f, 3.5f) * idleRate;
        pose.LeftUpperLeg += new Vector3(-7f, -16f, -5f) * idleRate;
        pose.RightKnee += 3f * idleRate;
        pose.LeftKnee += 13f * idleRate;
        pose.LeftFoot -= 6f * idleRate;

        // 腕は、同じ側の足と逆に振る。速く歩くほど、ひじを曲げる
        float armSwing = swing * walkArmAngle * moveRate;
        float elbow = Mathf.Lerp(12f, 82f, Mathf.InverseLerp(0.1f, 0.9f, speedRate));
        pose.RightUpperArm = new Vector3(-armSwing + 4f * moveRate, 0f, 7f + breath * 0.7f);
        pose.LeftUpperArm = new Vector3(armSwing + 4f * moveRate, 0f, -7f - breath * 0.7f);
        pose.RightElbow = elbow + swing * 14f * moveRate;
        pose.LeftElbow = elbow - swing * 14f * moveRate;
        pose.FingerCurl = Mathf.Lerp(12f, 62f, speedRate);

        // 胴は前へ傾き、腰と胸は互いに逆へひねる。頭は前を向いたままにする
        float lean = Mathf.Lerp(0f, 13f, speedRate);
        pose.Hips = new Vector3(lean * 0.45f, swing * 7f * moveRate, -turnLean * 5f * moveRate);
        pose.Spine = new Vector3(lean * 0.35f + breath * 0.5f * idleRate, -swing * 7f * moveRate, -turnLean * 4f * moveRate);
        pose.Chest = new Vector3(lean * 0.2f - breath * 1.1f * idleRate, -swing * 8f * moveRate, 0f);
        pose.Neck = new Vector3(-lean * 0.45f + breath * 0.4f * idleRate, swing * 4f * moveRate, 0f);
        pose.Head = new Vector3(-lean * 0.4f, swing * 4f * moveRate + Mathf.Sin(Time.time * 0.43f) * 9f * idleRate, turnLean * 5f * moveRate);
        return pose;
    }

    /// <summary> 全力で走る姿勢を返す。歩きと違い、足を蹴り出してから次の足が着くまでの間、両足が地面から離れる </summary>
    private Pose GetRunPose()
    {
        // 右足が着地した瞬間を 0、次に右足が着地するまでを 1 とする。歩きで右足が一番前に出る時と、着地がそろう
        float phase = Mathf.Repeat(stride / (Mathf.PI * 2f) + 0.25f, 1f);
        // 右のひざが一番高い時に 1、左のひざが一番高い時に -1
        float drive = Mathf.Cos((phase - 0.72f) * Mathf.PI * 2f);

        var pose = new Pose { RunRate = 1f, FingerCurl = 72f };

        // 腰は、足が踏ん張っている時に一番低く、両足が浮いている時に一番高い
        const float AirPhase = 0.36f;
        const float AverageLowering = 0.066f;
        pose.RunLowering = AverageLowering - Mathf.Cos((phase - AirPhase) * Mathf.PI * 4f) * runBounceHeight * 0.5f;

        // 腰は、前に出す足の側を前へひねる。胸はその逆へひねり、頭は前を向いたままにする
        float hipsLean = runLeanAngle * 0.45f;
        float hipsTwist = -drive * 9f;
        float chestTwist = drive * 11f;
        pose.Hips = new Vector3(hipsLean, hipsTwist, -turnLean * 7f);
        pose.Spine = new Vector3(runLeanAngle * 0.33f, (chestTwist - hipsTwist) * 0.5f, -turnLean * 5f);
        pose.Chest = new Vector3(runLeanAngle * 0.22f, (chestTwist - hipsTwist) * 0.5f, 0f);
        pose.Neck = new Vector3(-runLeanAngle * 0.42f, -chestTwist * 0.5f, 0f);
        pose.Head = new Vector3(-runLeanAngle * 0.40f, -chestTwist * 0.5f, turnLean * 7f);

        SetRunLeg(phase, pose.Hips, 1f, out pose.RightUpperLeg, out pose.RightKnee, out pose.RightFoot, out pose.RightPlant);
        SetRunLeg(phase + 0.5f, pose.Hips, -1f, out pose.LeftUpperLeg, out pose.LeftKnee, out pose.LeftFoot, out pose.LeftPlant);

        // 腕は、ひじを直角に曲げたまま肩から振る。前では手があごの近くへ、後ろではひじが背中より高く上がる
        const float ArmCenter = 10f;
        const float ArmInward = 16f;            // 前に振った手を、体の中心へ寄せる角度
        pose.RightUpperArm = new Vector3(ArmCenter + drive * runArmAngle, -ArmInward, 9f);
        pose.LeftUpperArm = new Vector3(ArmCenter - drive * runArmAngle, ArmInward, -9f);
        pose.RightElbow = 94f - drive * 16f;
        pose.LeftElbow = 94f + drive * 16f;
        return pose;
    }

    /// <summary> 走る時の、1歩の間の片足の角度。値は 時期（0〜1）、太もも、ひざ、足の裏 の順。太ももと足の裏は、地面から見た角度 </summary>
    // 太ももは − で前、足の裏は ＋ でつま先が下がる。時期の小さい順に並べる
    private static readonly Vector4[] RunLegKeys =
    {
        new Vector4(0.00f, -33f, 17f, -3f),     // 着地
        new Vector4(0.07f, -17f, 35f, 0f),      // ひざを曲げて受け止める
        new Vector4(0.13f, 2f, 36f, 8f),        // 体が足を追い越す
        new Vector4(0.21f, 27f, 13f, 50f),      // 蹴り出す
        new Vector4(0.32f, 26f, 50f, 88f),      // 両足が浮く
        new Vector4(0.45f, 0f, 106f, 116f),     // かかとをおしりへ引き付ける
        new Vector4(0.58f, -40f, 118f, 84f),
        new Vector4(0.72f, -68f, 95f, 28f),     // ひざを高く上げる
        new Vector4(0.86f, -57f, 42f, -12f),    // すねを前へ振り出す
        new Vector4(0.94f, -43f, 20f, -9f),     // 足を引き戻しながら、着地に向かう
    };

    private const float RunLiftOffPhase = 0.21f;    // 足が地面から離れる時期

    /// <summary> 走る時の片足の角度が入る。phase は、その足が着地した瞬間が 0。side は右足が 1、左足が -1 </summary>
    private static void SetRunLeg(float phase, Vector3 hipsAngle, float side, out Vector3 upperLeg, out float knee, out float foot, out float plant)
    {
        const float Inward = 2.5f;              // 走ると、足は体の中心の真下近くに着く

        phase = Mathf.Repeat(phase, 1f);
        Vector4 key = EvaluateRunLeg(phase);
        // 太ももは腰の子なので、腰の傾きとひねりを打ち消す
        upperLeg = new Vector3(key.y - hipsAngle.x, -hipsAngle.y, -side * Inward);
        knee = key.z;
        foot = key.w - key.y - key.z;

        const float FadeIn = 0.03f;
        const float FadeOut = 0.05f;
        plant = phase < 0.5f ? 1f - Mathf.InverseLerp(RunLiftOffPhase, RunLiftOffPhase + FadeOut, phase) : Mathf.InverseLerp(1f - FadeIn, 1f, phase);
    }

    /// <summary> RunLegKeys の間を、なめらかな曲線でつないだ値を返す </summary>
    private static Vector4 EvaluateRunLeg(float phase)
    {
        int index = RunLegKeys.Length - 1;
        while (RunLegKeys[index].x > phase) index--;

        Vector4 from = GetRunLegKey(index);
        Vector4 to = GetRunLegKey(index + 1);
        Vector4 before = GetRunLegKey(index - 1);
        Vector4 after = GetRunLegKey(index + 2);

        // 前後の値を結ぶ傾きを、それぞれの点を通る時の勢いにする（エルミート曲線）
        float length = to.x - from.x;
        Vector4 fromSlope = (to - before) / (to.x - before.x) * length;
        Vector4 toSlope = (after - from) / (after.x - from.x) * length;
        float t = (phase - from.x) / length;
        float t2 = t * t;
        float t3 = t2 * t;
        return from * (2f * t3 - 3f * t2 + 1f) + fromSlope * (t3 - 2f * t2 + t) + to * (3f * t2 - 2f * t3) + toSlope * (t3 - t2);
    }

    /// <summary> 範囲の外の番号なら、1歩前や1歩後の値を返す </summary>
    private static Vector4 GetRunLegKey(int index)
    {
        int count = RunLegKeys.Length;
        int loop = Mathf.FloorToInt((float)index / count);
        return RunLegKeys[index - loop * count] + new Vector4(loop, 0f, 0f, 0f);
    }

    /// <summary> 2つの姿勢を混ぜて返す。t が 0 なら a、1 なら b になる </summary>
    private static Pose LerpPose(in Pose a, in Pose b, float t)
    {
        return new Pose
        {
            Hips = Vector3.Lerp(a.Hips, b.Hips, t),
            Spine = Vector3.Lerp(a.Spine, b.Spine, t),
            Chest = Vector3.Lerp(a.Chest, b.Chest, t),
            Neck = Vector3.Lerp(a.Neck, b.Neck, t),
            Head = Vector3.Lerp(a.Head, b.Head, t),
            RightUpperArm = Vector3.Lerp(a.RightUpperArm, b.RightUpperArm, t),
            LeftUpperArm = Vector3.Lerp(a.LeftUpperArm, b.LeftUpperArm, t),
            RightUpperLeg = Vector3.Lerp(a.RightUpperLeg, b.RightUpperLeg, t),
            LeftUpperLeg = Vector3.Lerp(a.LeftUpperLeg, b.LeftUpperLeg, t),
            RightElbow = Mathf.Lerp(a.RightElbow, b.RightElbow, t),
            LeftElbow = Mathf.Lerp(a.LeftElbow, b.LeftElbow, t),
            RightKnee = Mathf.Lerp(a.RightKnee, b.RightKnee, t),
            LeftKnee = Mathf.Lerp(a.LeftKnee, b.LeftKnee, t),
            RightFoot = Mathf.Lerp(a.RightFoot, b.RightFoot, t),
            LeftFoot = Mathf.Lerp(a.LeftFoot, b.LeftFoot, t),
            HandTwist = Mathf.Lerp(a.HandTwist, b.HandTwist, t),
            FingerCurl = Mathf.Lerp(a.FingerCurl, b.FingerCurl, t),
            RightPlant = Mathf.Lerp(a.RightPlant, b.RightPlant, t),
            LeftPlant = Mathf.Lerp(a.LeftPlant, b.LeftPlant, t),
            RunLowering = Mathf.Lerp(a.RunLowering, b.RunLowering, t),
            RunRate = Mathf.Lerp(a.RunRate, b.RunRate, t),
        };
    }

    /// <summary> 歩く時の片足の角度が入る。phase が半周ずれると、反対の足の動きになる </summary>
    private void SetWalkLeg(float phase, float moveRate, float speedRate, out Vector3 upperLeg, out float knee, out float foot)
    {
        // sin が＋の時は足が後ろにあり、cos が−の間は、足を前へ運んでいる
        float swing = Mathf.Sin(phase);
        float carry = Mathf.Clamp01(-Mathf.Cos(phase - 0.35f));

        upperLeg = new Vector3((swing * walkLegAngle - 9f * speedRate) * moveRate, 0f, 0f);
        // 前へ運ぶ間だけ、ひざを深く曲げる。曲げないと、棒のような足で歩いて見える
        knee = Mathf.Lerp(8f, 14f, speedRate) * moveRate + carry * Mathf.Lerp(42f, 98f, speedRate) * moveRate;
        // 後ろへ蹴り出す時は、つま先を下げる
        foot = (Mathf.Max(0f, swing) * 34f - Mathf.Max(0f, -swing) * 14f) * moveRate;
    }

    /// <summary> 上昇中はひざを引き上げ、落下中は手足を広げてバランスを取る姿勢を返す </summary>
    private Pose GetAirPose()
    {
        // 上昇で 0、落ち始めから少しずつ 1 に近づく
        float fallRate = Mathf.InverseLerp(4f, -9f, playerMove.VerticalSpeed);
        float flutter = Mathf.Sin(Time.time * 11f) * 5f * Mathf.InverseLerp(-10f, -25f, playerMove.VerticalSpeed);

        return new Pose
        {
            Hips = new Vector3(6f, 0f, 0f),
            Spine = new Vector3(4f, 0f, 0f),
            Chest = new Vector3(Mathf.Lerp(4f, -5f, fallRate), 0f, 0f),
            Neck = new Vector3(Mathf.Lerp(-6f, 6f, fallRate), 0f, 0f),
            Head = new Vector3(Mathf.Lerp(-5f, 8f, fallRate), 0f, 0f),
            RightUpperLeg = new Vector3(Mathf.Lerp(-58f, -30f, fallRate) + flutter, 0f, 5f),
            LeftUpperLeg = new Vector3(Mathf.Lerp(18f, 6f, fallRate) - flutter, 0f, -5f),
            RightKnee = Mathf.Lerp(82f, 46f, fallRate),
            LeftKnee = Mathf.Lerp(38f, 28f, fallRate),
            RightFoot = 18f,
            LeftFoot = 28f,
            RightUpperArm = new Vector3(Mathf.Lerp(24f, -14f, fallRate), 0f, Mathf.Lerp(30f, 78f, fallRate) + flutter),
            LeftUpperArm = new Vector3(Mathf.Lerp(-42f, -14f, fallRate), 0f, -Mathf.Lerp(26f, 78f, fallRate) + flutter),
            RightElbow = Mathf.Lerp(52f, 26f, fallRate),
            LeftElbow = Mathf.Lerp(58f, 26f, fallRate),
            FingerCurl = Mathf.Lerp(45f, 8f, fallRate),
        };
    }

    /// <summary> 剣を振る姿勢を返す。1回目は右上から左下へ、2回目（isBackhand）は左から右へ振り抜く </summary>
    private static Pose GetAttackPose(float rate, bool isBackhand)
    {
        const float SwingStart = 0.16f;     // ここまでは振りかぶり
        const float SwingEnd = 0.46f;       // ここで振り終わる
        float swing = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(SwingStart, SwingEnd, rate));
        float twist = isBackhand ? Mathf.Lerp(-34f, 34f, swing) : Mathf.Lerp(34f, -38f, swing);

        Vector3 armFrom = isBackhand ? new Vector3(-78f, -72f, 0f) : new Vector3(-152f, 30f, 22f);
        Vector3 armTo = isBackhand ? new Vector3(-74f, 48f, 16f) : new Vector3(-42f, -58f, 0f);
        return new Pose
        {
            Hips = new Vector3(6f, twist * 0.25f, 0f),
            Spine = new Vector3(Mathf.Lerp(-2f, 9f, swing), twist * 0.4f, 0f),
            Chest = new Vector3(Mathf.Lerp(-4f, 8f, swing), twist * 0.6f, 0f),
            Neck = new Vector3(-6f, -twist * 0.5f, 0f),
            Head = new Vector3(-6f, -twist * 0.5f, 0f),
            RightUpperArm = Vector3.Lerp(armFrom, armTo, swing),
            RightElbow = Mathf.Lerp(isBackhand ? 74f : 84f, 14f, Mathf.Clamp01(swing * 1.6f)),
            LeftUpperArm = new Vector3(Mathf.Lerp(-24f, 34f, swing), 0f, -26f),
            LeftElbow = 58f,
            FingerCurl = 82f,
            LeftUpperLeg = new Vector3(Mathf.Lerp(-18f, -40f, swing), 0f, -5f),
            LeftKnee = Mathf.Lerp(22f, 42f, swing),
            RightUpperLeg = new Vector3(Mathf.Lerp(8f, 26f, swing), 0f, 6f),
            RightKnee = 16f,
            RightFoot = Mathf.Lerp(0f, 22f, swing),
        };
    }

    /// <summary> 低い姿勢で、地面をすべるように飛び込む姿勢を返す </summary>
    private static Pose GetDodgePose(float rate)
    {
        // 真ん中で一番低くなり、終わりには立ち上がる
        float low = Mathf.Sin(Mathf.Clamp01(rate * 1.1f) * Mathf.PI);
        return new Pose
        {
            Hips = new Vector3(20f * low, 0f, 0f),
            Spine = new Vector3(16f * low, 0f, 0f),
            Chest = new Vector3(10f * low, 0f, 0f),
            Neck = new Vector3(-18f * low, 0f, 0f),
            Head = new Vector3(-16f * low, 0f, 0f),
            RightUpperArm = new Vector3(58f * low, 0f, 14f),
            LeftUpperArm = new Vector3(46f * low, 0f, -14f),
            RightElbow = 34f,
            LeftElbow = 42f,
            FingerCurl = 60f,
            LeftUpperLeg = new Vector3(-86f * low, 0f, -4f),
            LeftKnee = 88f * low,
            RightUpperLeg = new Vector3(18f * low, 0f, 4f),
            RightKnee = 46f * low,
            RightFoot = 34f * low,
        };
    }

    /// <summary> 飛射機の上で、ひざを曲げて飛び出すのに備える姿勢を返す </summary>
    private static Pose GetRidePose()
    {
        return new Pose
        {
            Hips = new Vector3(22f, 0f, 0f),
            Spine = new Vector3(10f, 0f, 0f),
            Neck = new Vector3(-14f, 0f, 0f),
            Head = new Vector3(-22f, 0f, 0f),
            RightUpperArm = new Vector3(34f, 0f, 20f),
            LeftUpperArm = new Vector3(34f, 0f, -20f),
            RightElbow = 38f,
            LeftElbow = 38f,
            FingerCurl = 70f,
            RightUpperLeg = new Vector3(-72f, 0f, 6f),
            LeftUpperLeg = new Vector3(-50f, 0f, -6f),
            RightKnee = 78f,
            LeftKnee = 74f,
            LeftFoot = 14f,
        };
    }

    /// <summary> 飛射機で飛んでいる姿勢を返す。上っている間は体をまっすぐ前へ伸ばし、下り始めると手足を広げる </summary>
    private Pose GetLaunchPose()
    {
        float fallRate = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(8f, -12f, playerMove.VerticalSpeed));
        float flutter = Mathf.Sin(Time.time * 13f) * 4f;
        return new Pose
        {
            Hips = new Vector3(Mathf.Lerp(42f, 8f, fallRate), 0f, 0f),
            Spine = new Vector3(Mathf.Lerp(6f, 4f, fallRate), 0f, 0f),
            Chest = new Vector3(Mathf.Lerp(-4f, -5f, fallRate), 0f, 0f),
            Neck = new Vector3(Mathf.Lerp(-18f, 4f, fallRate), 0f, 0f),
            Head = new Vector3(Mathf.Lerp(-22f, 8f, fallRate), 0f, 0f),
            RightUpperArm = new Vector3(Mathf.Lerp(38f, -14f, fallRate), 0f, Mathf.Lerp(18f, 78f, fallRate) + flutter),
            LeftUpperArm = new Vector3(Mathf.Lerp(38f, -14f, fallRate), 0f, -Mathf.Lerp(18f, 78f, fallRate) + flutter),
            RightElbow = Mathf.Lerp(10f, 26f, fallRate),
            LeftElbow = Mathf.Lerp(10f, 26f, fallRate),
            FingerCurl = Mathf.Lerp(20f, 8f, fallRate),
            RightUpperLeg = new Vector3(Mathf.Lerp(8f, -30f, fallRate) + flutter, 0f, 4f),
            LeftUpperLeg = new Vector3(Mathf.Lerp(-6f, 6f, fallRate) - flutter, 0f, -4f),
            RightKnee = Mathf.Lerp(12f, 46f, fallRate),
            LeftKnee = Mathf.Lerp(30f, 28f, fallRate),
            RightFoot = Mathf.Lerp(38f, 18f, fallRate),
            LeftFoot = Mathf.Lerp(38f, 28f, fallRate),
        };
    }

    /// <summary> 両手でグライダーの持ち手を握り、足を後ろへ流す姿勢を返す </summary>
    private Pose GetGlidePose()
    {
        float sway = Mathf.Sin(Time.time * 2.6f) * 4f;
        return new Pose
        {
            Hips = new Vector3(4f, 0f, 0f),
            Spine = new Vector3(3f, 0f, 0f),
            Chest = new Vector3(-6f, 0f, 0f),
            Neck = new Vector3(-6f, 0f, 0f),
            Head = new Vector3(-6f, 0f, turnLean * 6f),
            RightUpperArm = new Vector3(-170f, 0f, -3f),
            LeftUpperArm = new Vector3(-170f, 0f, 3f),
            RightElbow = 9f,
            LeftElbow = 9f,
            HandTwist = 90f,
            FingerCurl = 78f,
            RightUpperLeg = new Vector3(20f + sway, 0f, 3f + turnLean * 4f),
            LeftUpperLeg = new Vector3(8f - sway, 0f, -3f + turnLean * 4f),
            RightKnee = 20f - sway,
            LeftKnee = 34f + sway,
            RightFoot = 32f,
            LeftFoot = 30f,
        };
    }

    /// <summary> 骨の向きが pose の通りになる。歩いている時は低い方の足の裏が地面に付く高さまで、走っている時は pose の高さまで、腰が上下する </summary>
    private void ApplyPose(Pose pose)
    {
        hips.localRotation = Quaternion.Euler(pose.Hips);
        spine.localRotation = Quaternion.Euler(pose.Spine);
        chest.localRotation = Quaternion.Euler(pose.Chest);
        neck.localRotation = Quaternion.Euler(pose.Neck);
        head.localRotation = Quaternion.Euler(pose.Head);

        rightUpperArm.localRotation = Quaternion.Euler(pose.RightUpperArm);
        leftUpperArm.localRotation = Quaternion.Euler(pose.LeftUpperArm);
        // ひじは前へ、ひざは後ろへしか曲がらない
        rightLowerArm.localRotation = Quaternion.Euler(-pose.RightElbow, 0f, 0f);
        leftLowerArm.localRotation = Quaternion.Euler(-pose.LeftElbow, 0f, 0f);
        rightHand.localRotation = Quaternion.Euler(0f, pose.HandTwist, 0f);
        leftHand.localRotation = Quaternion.Euler(0f, -pose.HandTwist, 0f);
        rightFingers.localRotation = Quaternion.Euler(0f, 0f, -pose.FingerCurl);
        leftFingers.localRotation = Quaternion.Euler(0f, 0f, pose.FingerCurl);

        rightUpperLeg.localRotation = Quaternion.Euler(pose.RightUpperLeg);
        leftUpperLeg.localRotation = Quaternion.Euler(pose.LeftUpperLeg);
        rightLowerLeg.localRotation = Quaternion.Euler(pose.RightKnee, 0f, 0f);
        leftLowerLeg.localRotation = Quaternion.Euler(pose.LeftKnee, 0f, 0f);
        rightFoot.localRotation = Quaternion.Euler(pose.RightFoot, 0f, 0f);
        leftFoot.localRotation = Quaternion.Euler(pose.LeftFoot, 0f, 0f);

        if (blendRate < 1f)
        {
            // 剣と回避は動きが速いため、早く姿勢を変えないと、振りかぶる前に終わってしまう
            const float ActionBlendTime = 0.07f;
            bool isAction = playerMove.State == PlayerMoveState.Attack || playerMove.State == PlayerMoveState.Dodge;
            blendRate = Mathf.MoveTowards(blendRate, 1f, Time.deltaTime / Mathf.Max(isAction ? ActionBlendTime : poseBlendTime, 0.001f));
            float t = Mathf.SmoothStep(0f, 1f, blendRate);
            for (int i = 0; i < bones.Length; i++) bones[i].localRotation = Quaternion.Slerp(blendRotations[i], bones[i].localRotation, t);
        }

        // ひざを曲げると足が短くなり、体が浮いて見える。短くなった分だけ腰を下げる
        float lowering = 0f;
        if (IsOnFoot || playerMove.State == PlayerMoveState.Ride)
        {
            float depth = Mathf.Max(GetFootDepth(rightUpperLeg, rightLowerLeg, rightFoot), GetFootDepth(leftUpperLeg, leftLowerLeg, leftFoot));
            lowering = Mathf.Lerp(legLength - depth, pose.RunLowering, pose.RunRate);
        }

        Vector3 hipsPosition = hipsStartPosition + Vector3.down * lowering;
        // 着地や飛び上がりの瞬間に、体がカクッと上下しないようにする
        // [重要] : hips.localPosition から補間すると、PlantFeet が下げた分が毎フレーム重なり、体が地面に沈んでいく
        // 走っている時は上下が速いため、遅れないように強く追いかける
        float followSpeed = Mathf.Lerp(40f, 150f, pose.RunRate);
        hipsPosePosition = Vector3.Lerp(hipsPosePosition, hipsPosition, 1f - Mathf.Exp(-followSpeed * Time.deltaTime));
        hips.localPosition = hipsPosePosition;
    }

    /// <summary> 腰の骨から、足の裏の一番低い所までの深さを返す </summary>
    private float GetFootDepth(Transform upperLeg, Transform lowerLeg, Transform foot)
    {
        const float ToeLength = 0.13f;          // 足首からつま先までの長さ
        const float HeelLength = 0.05f;

        Quaternion footRotation = Quaternion.Inverse(body.rotation) * foot.rotation;
        Vector3 ankle = body.InverseTransformPoint(foot.position);
        float toe = (ankle + footRotation * new Vector3(0f, -AnkleHeight, ToeLength)).y;
        float heel = (ankle + footRotation * new Vector3(0f, -AnkleHeight, -HeelLength)).y;
        return body.InverseTransformPoint(hips.position).y - Mathf.Min(toe, heel);
    }

    /// <summary> 地上にいる間、坂や段差に合わせて腰の高さとひざの曲がりを変え、足の裏を地面に付ける。ApplyPose の後に呼ぶ </summary>
    private void PlantFeet(in Pose pose)
    {
        plantRate = Mathf.MoveTowards(plantRate, IsOnFoot ? 1f : 0f, Time.deltaTime / 0.12f);
        if (plantRate <= 0f) return;

        UpdateFootGround(ref rightGround, rightFoot);
        UpdateFootGround(ref leftGround, leftFoot);

        // [重要] : 腰を動かすと足も一緒に動くため、先に足首の目標の位置を決めておく
        Vector3 rightTarget = GetAnkleTarget(rightGround, rightUpperLeg, rightLowerLeg, rightFoot, pose.RightPlant);
        Vector3 leftTarget = GetAnkleTarget(leftGround, leftUpperLeg, leftLowerLeg, leftFoot, pose.LeftPlant);

        // 低い方の足が地面に届くように、腰を下げる。高い方の足は、ひざを曲げて合わせる
        // 走っている時は両足が前後に大きく離れるため、低い方に合わせると坂で体が沈む。間の高さに合わせる
        float lower = Mathf.Min(rightGround.Offset, leftGround.Offset);
        float middle = (rightGround.Offset + leftGround.Offset) * 0.5f;
        hips.position += Vector3.up * (Mathf.Lerp(lower, middle, pose.RunRate) * plantRate);

        PlantFoot(rightUpperLeg, rightLowerLeg, rightFoot, rightTarget, rightGround.Normal);
        PlantFoot(leftUpperLeg, leftLowerLeg, leftFoot, leftTarget, leftGround.Normal);
    }

    /// <summary> 足の真下の地面を調べ、ground がその高さと向きへなめらかに近づく。地面がなければ、平らな所に立っている扱いになる </summary>
    private void UpdateFootGround(ref FootGround ground, Transform foot)
    {
        const float StartHeight = 0.5f;
        float offset = 0f;
        Vector3 normal = Vector3.up;

        var origin = new Vector3(foot.position.x, transform.position.y + StartHeight, foot.position.z);
        if (Physics.Raycast(origin, Vector3.down, out RaycastHit hit, StartHeight + maxFootOffset, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
        {
            offset = Mathf.Clamp(hit.point.y - transform.position.y, -maxFootOffset, maxFootOffset);
            normal = Vector3.RotateTowards(Vector3.up, hit.normal, maxFootTilt * Mathf.Deg2Rad, 0f);
        }

        // 速く進むほど、足の下の地面も速く変わる。同じ速さで追うと、上り坂で足が浮き、下り坂でめり込む
        const float FollowPerSpeed = 20f;
        float followSpeed = footFollowSpeed + playerMove.HorizontalSpeed * FollowPerSpeed;
        float t = 1f - Mathf.Exp(-followSpeed * Time.deltaTime);
        ground.Offset = Mathf.Lerp(ground.Offset, offset, t);
        ground.Normal = Vector3.Slerp(ground.Normal, normal, t).normalized;
    }

    /// <summary> 足首の目標の位置を返す。plant が 1 なら足の裏が地面に付き、0 なら地面にめり込む分だけ持ち上がる </summary>
    private Vector3 GetAnkleTarget(FootGround ground, Transform upperLeg, Transform lowerLeg, Transform foot, float plant)
    {
        // 平らな地面だった場合の、足の裏の高さ
        float soleHeight = body.InverseTransformPoint(hips.position).y - GetFootDepth(upperLeg, lowerLeg, foot);
        float correction = soleHeight < 0f ? -soleHeight : -soleHeight * plant;

        // 足を傾けると、足首から真下の地面までの距離が少し長くなる。その分も足す
        float tiltHeight = AnkleHeight * (1f / Mathf.Max(ground.Normal.y, 0.5f) - 1f);
        return foot.position + Vector3.up * ((ground.Offset + tiltHeight + correction) * plantRate);
    }

    /// <summary> 足首が target に来るように太ももとひざを曲げ、足の裏を地面の向きに合わせる </summary>
    private void PlantFoot(Transform upperLeg, Transform lowerLeg, Transform foot, Vector3 target, Vector3 groundNormal)
    {
        Quaternion footRotation = Quaternion.FromToRotation(Vector3.up, Vector3.Slerp(Vector3.up, groundNormal, plantRate)) * foot.rotation;

        float upperLength = Vector3.Distance(upperLeg.position, lowerLeg.position);
        float lowerLength = Vector3.Distance(lowerLeg.position, foot.position);
        // 伸びきる手前で止める。伸びきると、ひざがカクッと震えるため
        float distance = Mathf.Clamp(Vector3.Distance(upperLeg.position, target), 0.2f, (upperLength + lowerLength) * 0.9995f);

        // ① ひざの角度。3辺の長さが決まれば、余弦定理で角度が決まる
        float cosine = (upperLength * upperLength + lowerLength * lowerLength - distance * distance) / (2f * upperLength * lowerLength);
        float targetAngle = Mathf.Acos(Mathf.Clamp(cosine, -1f, 1f)) * Mathf.Rad2Deg;
        float angle = Vector3.Angle(upperLeg.position - lowerLeg.position, foot.position - lowerLeg.position);
        lowerLeg.rotation = Quaternion.AngleAxis(angle - targetAngle, upperLeg.right) * lowerLeg.rotation;

        // ② 足首が target の方を向くように、足全体を回す
        upperLeg.rotation = Quaternion.FromToRotation(foot.position - upperLeg.position, target - upperLeg.position) * upperLeg.rotation;
        foot.rotation = footRotation;
    }

    /// <summary> 滑空の間だけグライダーが広がり、翼の先から風の線が出る </summary>
    private void UpdateGlider(bool isGliding)
    {
        gliderOpenRate = Mathf.MoveTowards(gliderOpenRate, isGliding ? 1f : 0f, Time.deltaTime / gliderOpenTime);
        glider.gameObject.SetActive(gliderOpenRate > 0f);

        // 横幅を先に小さくして、布をたたむように見せる
        float size = Mathf.SmoothStep(0f, 1f, gliderOpenRate);
        glider.localScale = new Vector3(size, Mathf.Lerp(0.5f, 1f, size), Mathf.Lerp(0.5f, 1f, size));

        // 開いている途中から線を出すと、翼が広がる動きまで線になって残るため、開ききるまで待つ
        foreach (TrailRenderer trail in windTrails) trail.emitting = isGliding && gliderOpenRate >= 1f;
    }

    /// <summary> 振り向く速さに合わせて、turnLean が -1（左）〜1（右）へなめらかに近づく </summary>
    private void UpdateTurnLean()
    {
        float yaw = transform.eulerAngles.y;
        float yawSpeed = Mathf.DeltaAngle(lastYaw, yaw) / Mathf.Max(Time.deltaTime, 0.0001f);
        lastYaw = yaw;

        // 1秒に120度以上の速さで曲がると、最大まで傾く
        turnLean = Mathf.Lerp(turnLean, Mathf.Clamp(yawSpeed / 120f, -1f, 1f), 1f - Mathf.Exp(-6f * Time.deltaTime));
    }

    /// <summary> 滑空中は、グライダーごと前のめりになり、曲がる側へ傾く。それ以外の間は、まっすぐに戻る </summary>
    private void UpdateBodyTilt(bool isGliding)
    {
        Quaternion targetRotation = isGliding ? Quaternion.Euler(glideLeanAngle, 0f, -turnLean * glideMaxRollAngle) : Quaternion.identity;
        body.localRotation = Quaternion.Slerp(body.localRotation, targetRotation, 1f - Mathf.Exp(-10f * Time.deltaTime));
    }

    /// <summary> 不規則な間隔で、両目のまぶたが一瞬だけ閉じる </summary>
    private void UpdateBlink()
    {
        blinkTimer -= Time.deltaTime;

        // 0 → 1 → 0 と変わる、まぶたの閉じ具合
        float closeRate = blinkTimer < 0f ? Mathf.Sin(Mathf.Clamp01(-blinkTimer / blinkTime) * Mathf.PI) : 0f;
        Quaternion rotation = Quaternion.Slerp(eyelidOpenRotation, Quaternion.identity, Mathf.Clamp01(closeRate * 1.3f));
        rightEyelid.localRotation = rotation;
        leftEyelid.localRotation = rotation;

        if (blinkTimer < -blinkTime) blinkTimer = Random.Range(blinkInterval.x, blinkInterval.y);
    }

    /// <summary> 速く動くほど、マフラーが後ろへなびく。落ちている間は、上へめくれる </summary>
    private void UpdateScarf(bool isGliding)
    {
        float fallSpeed = isGliding ? 0f : Mathf.Max(0f, -playerMove.VerticalSpeed - 5f);
        float targetLift = Mathf.Clamp(playerMove.HorizontalSpeed * 6f + fallSpeed * 5f, 0f, 105f);
        scarfLift = Mathf.Lerp(scarfLift, targetLift, 1f - Mathf.Exp(-5f * Time.deltaTime));

        // 速いほど、細かく大きくはためく。立っている時も、風で少しだけ揺れる
        float wave = Mathf.Lerp(2.5f, 10f, scarfLift / 70f);
        float time = Time.time * Mathf.Lerp(2f, 13f, scarfLift / 70f);
        scarfUpper.localRotation = Quaternion.Euler(scarfLift * 0.72f + Mathf.Sin(time) * wave, Mathf.Sin(time * 0.61f) * wave, 0f);
        scarfLower.localRotation = Quaternion.Euler(scarfLift * 0.22f + Mathf.Sin(time - 1.3f) * wave * 1.7f, 0f, Mathf.Sin(time * 0.7f - 1f) * wave);
    }
}
