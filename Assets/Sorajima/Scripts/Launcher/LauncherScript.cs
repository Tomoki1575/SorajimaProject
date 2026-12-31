using System.Collections;
using UnityEngine;

/// <summary> 飛射機。乗ってボタンを押すと、決まった向きと強さで主人公を飛ばす。壊れている間は、調べることしかできない </summary>
public class LauncherScript : InteractableScript
{
    // 飛ばし方の設定。横の向きは、このオブジェクトを回して決める（青い矢印の方へ飛ぶ）
    [Header("飛ばす角度（度）。大きいほど真上へ飛ぶ")]
    [Range(10f, 80f)] [SerializeField] private float angle = 45f;

    [Header("飛ばす強さ（飛び出す時の速さ。1秒に何m進むか）")]
    [SerializeField] private float power = 40f;

    // 使えるようになる条件の設定
    [Header("いくつ配達を終えると直るか。0 なら、最初から使える")]
    [SerializeField] private int repairDeliveries;

    [Header("飛び先の名前。ボタンの横に出る")]
    [SerializeField] private string destination = "風車の丘";

    [Header("この飛射機がある場所の名前。直った時の知らせに出る")]
    [SerializeField] private string placeName = "町はずれ";

    [Header("壊れている時に調べた言葉")]
    [TextArea(2, 4)] [SerializeField] private string[] brokenLines = { "壊れていて、動かない。" };

    // 見た目の設定
    [Header("動く時の見た目をアタッチ")]
    [SerializeField] private GameObject workingModel;

    [Header("壊れている時の見た目をアタッチ。なければ空のままにする")]
    [SerializeField] private GameObject brokenModel;

    [Header("飛ばす向きに傾くレールをアタッチ")]
    [SerializeField] private Transform rail;

    [Header("レールの上を滑る、足場をアタッチ")]
    [SerializeField] private Transform sled;

    [Header("力をためる間に回る、羽根車をアタッチ")]
    [SerializeField] private Transform wheel;

    [Header("飛び出す時の煙をアタッチ")]
    [SerializeField] private ParticleSystem burst;

    [Header("飛んだ後ろに残る、風の軌跡をアタッチ")]
    [SerializeField] private TrailRenderer trail;

    /// <summary> 飛んでいる間の重力の強さ。普段より弱くして、ふわっと遠くへ飛ばす </summary>
    public const float Gravity = 14f;

    public const float SledStart = -1.15f;      // レールの上での、足場の最初の位置（m）
    public const float SledEnd = 2.1f;          // 飛び出す位置（m）
    private const float ChargeTime = 1f;        // 乗ってから飛び出すまでの時間（秒）

    private bool isBusy;            // 飛ばしている途中か
    private bool wasWorking;        // 1フレーム前に、使える状態だったか
    private float wheelSpeed;       // 羽根車が1秒に何度回るか

    /// <summary> 今、飛ばせる状態か </summary>
    protected virtual bool IsWorking => QuestManagerScript.Instance != null && QuestManagerScript.Instance.DoneCount >= repairDeliveries;

    public override string ActionName
    {
        get
        {
            if (isBusy) return "";
            return IsWorking ? $"飛び立つ（{destination}へ）" : "調べる";
        }
    }

    private Vector3 LaunchDirection => transform.rotation * Quaternion.Euler(-angle, 0f, 0f) * Vector3.forward;

    /// <summary> 飛び出す時の速度 </summary>
    public Vector3 LaunchVelocity => LaunchDirection * power;

    /// <summary> 主人公の足元が、レールから離れる位置 </summary>
    public Vector3 LaunchPoint => GetSledPosition(SledEnd);

    protected virtual void Start()
    {
        if (workingModel == null || rail == null || sled == null || wheel == null || burst == null || trail == null)
        {
            Debug.LogError("[Unassigned] LauncherScript に未割り当ての項目があります。メニュー「空島/飛射機だけ置き直す」で直せます。", this);
            enabled = false;
            return;
        }

        wasWorking = IsWorking;
        AlignRail();
        UpdateModel();
    }

    private void OnValidate()
    {
        // Inspector で角度を変えた時に、レールの傾きもすぐに変わるようにする
        if (rail != null && sled != null) AlignRail();
    }

    protected virtual void Update()
    {
        // 飛ばさない間も、風を受けてゆっくり回る
        const float IdleSpeed = 40f;
        if (!isBusy) wheelSpeed = Mathf.MoveTowards(wheelSpeed, IsWorking ? IdleSpeed : 0f, 500f * Time.deltaTime);
        wheel.Rotate(wheelSpeed * Time.deltaTime, 0f, 0f, Space.Self);

        if (wasWorking == IsWorking) return;

        wasWorking = IsWorking;
        UpdateModel();
        if (IsWorking) ShowRepairedMessage();
    }

    /// <summary> 使えるかどうかに合わせて、見た目が切り替わる </summary>
    protected virtual void UpdateModel()
    {
        if (brokenModel == null) return;

        workingModel.SetActive(IsWorking);
        brokenModel.SetActive(!IsWorking);
    }

    protected virtual void ShowRepairedMessage()
    {
        if (MessageUIScript.Instance != null) MessageUIScript.Instance.Show("飛射機が直った", $"{placeName}の飛射機で、{destination}へ飛べる");
    }

    public override void Interact(Transform player)
    {
        if (isBusy) return;

        if (!IsWorking)
        {
            if (DialogueUIScript.Instance != null) DialogueUIScript.Instance.Talk("", brokenLines);
            return;
        }

        if (player.TryGetComponent<PlayerMoveScript>(out var move)) StartCoroutine(LaunchCoroutine(move));
    }

    /// <summary> 主人公が足場に乗り、力をためてから飛び出す。飛び出した後は OnLaunched が呼ばれる </summary>
    private IEnumerator LaunchCoroutine(PlayerMoveScript player)
    {
        const float RideTime = 0.35f;       // 足場に乗り移る時間（秒）
        const float SlideTime = 0.14f;      // レールを滑る時間（秒）
        const float MaxWheelSpeed = 1500f;

        isBusy = true;
        player.BeginRide(transform.eulerAngles.y);
        Vector3 from = player.transform.position;
        for (float time = 0f; time < ChargeTime; time += Time.deltaTime)
        {
            // ためている間は、羽根車が速くなり、足場が細かく震える
            float charge = time / ChargeTime;
            wheelSpeed = Mathf.Lerp(0f, MaxWheelSpeed, charge * charge);
            sled.localPosition = Vector3.forward * (SledStart + Mathf.Sin(Time.time * 70f) * 0.012f * charge);
            player.SetRidePosition(Vector3.Lerp(from, sled.position, Mathf.SmoothStep(0f, 1f, time / RideTime)));
            yield return null;
        }

        for (float time = 0f; time < SlideTime; time += Time.deltaTime)
        {
            sled.localPosition = Vector3.forward * Mathf.Lerp(SledStart, SledEnd, time * time / (SlideTime * SlideTime));
            player.SetRidePosition(sled.position);
            yield return null;
        }

        sled.localPosition = Vector3.forward * SledEnd;
        player.SetRidePosition(LaunchPoint);
        player.Launch(LaunchVelocity, Gravity);
        burst.Play();
        OnLaunched(player);
        yield return FollowCoroutine(player);

        for (float position = SledEnd; position > SledStart; position -= 2.5f * Time.deltaTime)
        {
            sled.localPosition = Vector3.forward * position;
            yield return null;
        }

        sled.localPosition = Vector3.forward * SledStart;
        isBusy = false;
    }

    /// <summary> 主人公が飛び出した瞬間に呼ばれる </summary>
    protected virtual void OnLaunched(PlayerMoveScript player)
    {
    }

    /// <summary> 上っている間だけ、主人公の後ろに風の軌跡が残る </summary>
    private IEnumerator FollowCoroutine(PlayerMoveScript player)
    {
        trail.transform.position = GetTrailPosition(player);
        trail.Clear();
        trail.emitting = true;
        while (player.State == PlayerMoveState.Launch && player.VerticalSpeed > 0f)
        {
            trail.transform.position = GetTrailPosition(player);
            yield return null;
        }

        trail.emitting = false;
    }

    // 主人公と同じ場所に出すと、後ろから見た時に体が隠れてしまうため、足の後ろから出す
    private Vector3 GetTrailPosition(PlayerMoveScript player) => player.transform.position + Vector3.up * 0.2f - LaunchDirection * 1.6f;

    private void AlignRail()
    {
        rail.localRotation = Quaternion.Euler(-angle, 0f, 0f);
        // 足場は、レールが傾いても水平のままにする
        sled.localRotation = Quaternion.Euler(angle, 0f, 0f);
    }

    private Vector3 GetSledPosition(float along) => rail.position + LaunchDirection * (along * transform.lossyScale.z);

#if UNITY_EDITOR
    protected override void OnDrawGizmosSelected()
    {
        base.OnDrawGizmosSelected();
        if (rail == null) return;

        // 水色 ＝ グライダーを開かなかった時に飛ぶ道筋、赤 ＝ 着地する所
        Gizmos.color = Color.cyan;
        Vector3 point = LaunchPoint;
        Vector3 velocity = LaunchVelocity;
        const float Step = 0.05f;
        for (float time = 0f; time < 15f; time += Step)
        {
            Vector3 next = point + velocity * Step + Vector3.down * (Gravity * Step * Step / 2f);
            velocity += Vector3.down * (Gravity * Step);
            if (Physics.Linecast(point, next, out RaycastHit hit, ~0, QueryTriggerInteraction.Ignore) && time > 0.3f)
            {
                Gizmos.color = Color.red;
                Gizmos.DrawWireSphere(hit.point, 1.5f);
                return;
            }

            Gizmos.DrawLine(point, next);
            point = next;
        }
    }
#endif
}
