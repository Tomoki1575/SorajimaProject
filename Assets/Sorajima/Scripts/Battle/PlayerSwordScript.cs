using System.Collections.Generic;
using UnityEngine;

/// <summary> 主人公の剣。振っている間に当たった敵を1回ずつ傷つける。使わない時は、腰のさやに収まる </summary>
[RequireComponent(typeof(PlayerMoveScript))]
public class PlayerSwordScript : MonoBehaviour
{
    [Header("手に持っている剣をアタッチ")]
    [SerializeField] private GameObject handSword;

    [Header("腰のさやに入った剣の、持ち手をアタッチ")]
    [SerializeField] private GameObject sheathedSword;

    [Header("剣の軌跡をアタッチ")]
    [SerializeField] private TrailRenderer trail;

    [Header("剣が何m先まで届くか")]
    [SerializeField] private float reach = 1.35f;

    [Header("剣が当たる範囲の広さ（半径 m）")]
    [SerializeField] private float hitRadius = 1.25f;

    [Header("最後に振ってから、何秒で剣をしまうか")]
    [SerializeField] private float sheathTime = 3f;

    private const float HitStartRate = 0.16f;       // 剣を振る動きの、どこから当たるか
    private const float HitEndRate = 0.55f;         // どこまで当たるか

    private readonly HashSet<EnemyScript> hitEnemies = new HashSet<EnemyScript>();     // 今の1振りで、もう当たった敵
    private PlayerMoveScript move;
    private int lastAttackCount;
    private float lastAttackTime = float.MinValue;

    private void Start()
    {
        move = GetComponent<PlayerMoveScript>();
        if (handSword != null && sheathedSword != null && trail != null) return;

        Debug.LogError("[Unassigned] PlayerSwordScript に未割り当ての項目があります。", this);
        enabled = false;
    }

    private void Update()
    {
        bool isAttacking = move.State == PlayerMoveState.Attack;
        if (isAttacking) lastAttackTime = Time.time;

        // 滑空中は、両手でグライダーを持つためすぐにしまう
        bool isDrawn = Time.time - lastAttackTime < sheathTime && move.State != PlayerMoveState.Glide && move.IsControllable;
        handSword.SetActive(isDrawn);
        sheathedSword.SetActive(!isDrawn);

        bool isSwinging = isAttacking && move.ActionRate >= HitStartRate && move.ActionRate <= HitEndRate;
        trail.emitting = isSwinging;

        if (lastAttackCount != move.AttackCount)
        {
            lastAttackCount = move.AttackCount;
            hitEnemies.Clear();
        }

        if (isSwinging) HitEnemies();
    }

    /// <summary> 目の前の範囲にいる敵に、1振りにつき1回だけ剣が当たる </summary>
    private void HitEnemies()
    {
        Vector3 center = transform.position + Vector3.up * 0.8f + transform.forward * reach;
        foreach (Collider hit in Physics.OverlapSphere(center, hitRadius, ~0, QueryTriggerInteraction.Ignore))
        {
            if (hit.TryGetComponent<EnemyScript>(out var enemy) && hitEnemies.Add(enemy)) enemy.TakeHit(transform.position);
        }
    }

#if UNITY_EDITOR
    private void OnDrawGizmosSelected()
    {
        // 赤 ＝ 剣が当たる範囲
        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(transform.position + Vector3.up * 0.8f + transform.forward * reach, hitRadius);
    }
#endif
}
