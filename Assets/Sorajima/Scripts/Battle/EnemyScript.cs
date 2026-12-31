using System.Collections.Generic;
using UnityEngine;

/// <summary> 敵が今どんな動きをしているか </summary>
public enum EnemyState
{
    Idle,       // 縄張りの真ん中でくつろいでいる
    Chase,      // 主人公を追いかけている
    Windup,     // 体当たりの前に、身をかがめて力をためている
    Lunge,      // 体当たりしている
    Rest,       // 体当たりの後で、休んでいる
    Hurt,       // 剣が当たって、ひるんでいる
    Back,       // 縄張りへ帰っている
    Dead,       // 倒された。しばらくすると、また現れる
}

/// <summary> 平原や山にいる、嵐の雲のかけら。近づくと追いかけてきて、力をためてから体当たりする </summary>
[RequireComponent(typeof(CharacterController))]
public class EnemyScript : MonoBehaviour
{
    [Header("何回剣が当たると倒れるか")]
    [SerializeField] private int maxHealth = 3;

    [Header("体当たりで減るハートの数")]
    [SerializeField] private int damage = 1;

    // 縄張りの設定
    [Header("主人公が何mまで近づくと気付くか")]
    [SerializeField] private float noticeDistance = 9f;

    [Header("元の場所から何mまで追いかけるか")]
    [SerializeField] private float territoryRadius = 15f;

    // 動きの設定
    [Header("追いかける速さ（1秒に何m進むか）。主人公の歩く速さより遅くすると、逃げやすい")]
    [SerializeField] private float chaseSpeed = 3.2f;

    [Header("体当たりの速さ（1秒に何m進むか）")]
    [SerializeField] private float lungeSpeed = 9f;

    [Header("何mまで近づくと、体当たりの準備を始めるか")]
    [SerializeField] private float attackDistance = 3.6f;

    [Header("体当たりの前に、何秒間力をためるか。長いほど、よけやすい")]
    [SerializeField] private float windupTime = 0.75f;

    [Header("体当たりが続く時間（秒）")]
    [SerializeField] private float lungeTime = 0.45f;

    [Header("体当たりの後、何秒間休むか。ここが攻撃のチャンスになる")]
    [SerializeField] private float restTime = 1.3f;

    [Header("倒された後、何秒でまた現れるか")]
    [SerializeField] private float respawnTime = 150f;

    [Header("倒された時に飛び散る煙をアタッチ")]
    [SerializeField] private ParticleSystem burst;

    private const float Gravity = -20f;
    private const float HurtTime = 0.35f;
    private const float SleepDistance = 70f;        // 主人公がこれより遠い間は、軽くするために動きを止める

    private static readonly List<EnemyScript> All = new List<EnemyScript>();

    private CharacterController controller;
    private PlayerMoveScript player;
    private int health;
    private Vector3 home;               // 元の場所
    private Vector3 velocity;           // 横方向の速度
    private float fallSpeed;            // 縦方向の速さ（上が＋）
    private float stateTime;            // 今の状態になってからの時間
    private bool hasHit;                // 今の体当たりが、もう当たったか

    public EnemyState State { get; private set; } = EnemyState.Idle;

    /// <summary> 今の状態になってからの時間（秒） </summary>
    public float StateTime => stateTime;

    /// <summary> 力をためる動きが、どこまで進んだか（0〜1） </summary>
    public float WindupRate => State == EnemyState.Windup ? Mathf.Clamp01(stateTime / windupTime) : 0f;

    private void Awake()
    {
        controller = GetComponent<CharacterController>();
        health = maxHealth;
        home = transform.position;
    }

    private void Start()
    {
        player = FindAnyObjectByType<PlayerMoveScript>();
        if (player != null && burst != null) return;

        Debug.LogError("[Unassigned] burst が割り当てられていないか、主人公がシーンにいません。", this);
        enabled = false;
    }

    private void OnEnable() => All.Add(this);

    private void OnDisable() => All.Remove(this);

    /// <summary> position から見て direction の方にいる、剣が届きそうな一番近い敵を返す。いなければ null </summary>
    public static EnemyScript FindNearest(Vector3 position, Vector3 direction)
    {
        const float MaxDistance = 3.6f;
        const float MaxAngle = 80f;
        EnemyScript nearest = null;
        float nearestDistance = MaxDistance;
        foreach (EnemyScript enemy in All)
        {
            if (enemy.State == EnemyState.Dead) continue;

            Vector3 toEnemy = enemy.transform.position - position;
            if (toEnemy.magnitude > nearestDistance || Vector3.Angle(Vector3.ProjectOnPlane(toEnemy, Vector3.up), direction) > MaxAngle) continue;

            nearest = enemy;
            nearestDistance = toEnemy.magnitude;
        }

        return nearest;
    }

    private void Update()
    {
        stateTime += Time.deltaTime;
        Vector3 toPlayer = player.transform.position - transform.position;
        if (State != EnemyState.Dead && toPlayer.magnitude > SleepDistance) return;

        switch (State)
        {
            case EnemyState.Idle:
            {
                Move(Vector3.zero);
                if (CanSeePlayer(toPlayer, noticeDistance)) ChangeState(EnemyState.Chase);
                break;
            }
            case EnemyState.Chase:
            {
                UpdateChase(toPlayer);
                break;
            }
            case EnemyState.Windup:
            {
                // ためている間も向きは変えるが、最後の少しの間は変えない。見てからよけられるようにするため
                if (WindupRate < 0.7f) Face(toPlayer);
                Move(Vector3.zero);
                if (WindupRate >= 1f) ChangeState(EnemyState.Lunge);
                break;
            }
            case EnemyState.Lunge:
            {
                Move(transform.forward * lungeSpeed);
                HitPlayer(toPlayer);
                if (stateTime >= lungeTime) ChangeState(EnemyState.Rest);
                break;
            }
            case EnemyState.Rest:
            {
                Move(Vector3.zero);
                if (stateTime >= restTime) ChangeState(EnemyState.Chase);
                break;
            }
            case EnemyState.Hurt:
            {
                Move(Vector3.MoveTowards(velocity, Vector3.zero, 24f * Time.deltaTime));
                if (stateTime >= HurtTime) ChangeState(EnemyState.Chase);
                break;
            }
            case EnemyState.Back:
            {
                UpdateBack();
                break;
            }
            case EnemyState.Dead:
            {
                // 目の前に急に現れないように、主人公が離れるまで待つ
                if (stateTime >= respawnTime && toPlayer.magnitude > noticeDistance * 4f) Respawn();
                break;
            }
        }
    }

    private void UpdateChase(Vector3 toPlayer)
    {
        bool isTooFar = Vector3.Distance(transform.position, home) > territoryRadius;
        if (isTooFar || !CanSeePlayer(toPlayer, noticeDistance * 1.6f))
        {
            ChangeState(EnemyState.Back);
            return;
        }

        Face(toPlayer);
        if (Vector3.ProjectOnPlane(toPlayer, Vector3.up).magnitude < attackDistance)
        {
            ChangeState(EnemyState.Windup);
            return;
        }

        Move(transform.forward * chaseSpeed);
    }

    /// <summary> 縄張りへ帰る。着くと、受けた傷が治る。道をふさがれて帰れない時は、少しして元の場所に戻る </summary>
    private void UpdateBack()
    {
        const float GiveUpTime = 12f;
        Vector3 toHome = Vector3.ProjectOnPlane(home - transform.position, Vector3.up);
        if (toHome.magnitude > 1f && stateTime < GiveUpTime)
        {
            Face(toHome);
            Move(transform.forward * chaseSpeed);
            return;
        }

        if (toHome.magnitude > 1f) Teleport(home);
        health = maxHealth;
        ChangeState(EnemyState.Idle);
    }

    /// <summary> 主人公が range より近くにいて、会話や復帰の途中でなければ true を返す。高さが大きく違う時は気付かない </summary>
    private bool CanSeePlayer(Vector3 toPlayer, float range)
    {
        const float MaxHeight = 4f;
        if (!player.IsControllable || player.State == PlayerMoveState.Return) return false;
        return toPlayer.magnitude < range && Mathf.Abs(toPlayer.y) < MaxHeight;
    }

    private void Face(Vector3 direction)
    {
        direction.y = 0f;
        if (direction.sqrMagnitude < 0.01f) return;
        transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(direction), 300f * Time.deltaTime);
    }

    /// <summary> target の速度で、地面に沿って動く。先に足場がない時は、その場で止まる </summary>
    private void Move(Vector3 target)
    {
        velocity = target;
        if (velocity.sqrMagnitude > 0.01f && !HasGroundAhead(velocity.normalized)) velocity = Vector3.zero;

        fallSpeed = controller.isGrounded ? -3f : fallSpeed + Gravity * Time.deltaTime;
        controller.Move((velocity + Vector3.up * fallSpeed) * Time.deltaTime);
    }

    private bool HasGroundAhead(Vector3 direction)
    {
        const float MaxSlope = 42f;
        Vector3 origin = transform.position + direction * 1.1f + Vector3.up * 1.6f;
        if (!Physics.Raycast(origin, Vector3.down, out RaycastHit hit, 3.6f)) return false;

        // 主人公の頭を急な坂とまちがえると、体当たりが手前で止まってしまう
        if (hit.collider is CharacterController) return true;
        return Vector3.Angle(hit.normal, Vector3.up) < MaxSlope;
    }

    /// <summary> 体当たりが主人公に届いていれば、1回だけハートを減らす </summary>
    private void HitPlayer(Vector3 toPlayer)
    {
        const float HitDistance = 1.25f;
        if (hasHit || Mathf.Abs(toPlayer.y) > 1.4f || Vector3.ProjectOnPlane(toPlayer, Vector3.up).magnitude > HitDistance) return;

        hasHit = player.TryTakeHit(damage, transform.position);
    }

    /// <summary> 剣が当たった時に呼ばれる。from から離れる向きへ押されてひるみ、maxHealth 回目で倒れる </summary>
    public void TakeHit(Vector3 from)
    {
        if (State == EnemyState.Dead) return;

        health--;
        velocity = Vector3.ProjectOnPlane(transform.position - from, Vector3.up).normalized * 7f;
        if (health > 0)
        {
            ChangeState(EnemyState.Hurt);
            return;
        }

        burst.Play();
        controller.enabled = false;
        // 倒すと、嵐に巻き込まれていた優しい風が戻って、ハートが少し回復する
        if (player.TryGetComponent<PlayerHealthScript>(out var playerHealth)) playerHealth.Recover(1);
        ChangeState(EnemyState.Dead);
    }

    private void Respawn()
    {
        health = maxHealth;
        Teleport(home);
        ChangeState(EnemyState.Idle);
    }

    private void Teleport(Vector3 position)
    {
        // [重要] : CharacterController は有効なままだと transform.position の変更を打ち消すことがある
        controller.enabled = false;
        transform.position = position;
        controller.enabled = true;
        velocity = Vector3.zero;
        fallSpeed = 0f;
    }

    /// <summary> 動きの状態を切り替える。状態を変える時は、必ずこれを通す </summary>
    private void ChangeState(EnemyState next)
    {
        // 続けて剣が当たった時は、ひるむ時間を最初から数え直す
        if (State == next && next != EnemyState.Hurt) return;

        State = next;
        stateTime = 0f;
        hasHit = false;
    }

#if UNITY_EDITOR
    private void OnDrawGizmosSelected()
    {
        // 赤 ＝ 気付く範囲、黄色 ＝ 縄張り
        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(transform.position, noticeDistance);
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(Application.isPlaying ? home : transform.position, territoryRadius);
    }
#endif
}
