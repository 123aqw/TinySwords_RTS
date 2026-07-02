using UnityEngine;

/// <summary>
/// 敌方近战单位，继承自 HumanoidUnit。
/// 具备自动索敌、追击、近战攻击，以及攻击承诺机制（目标短暂脱离范围时不立即放弃）。
/// 无攻击目标时优先向玩家的国王单位移动并攻击。
/// </summary>
public class EnemyUnit : HumanoidUnit
{
    /// <summary>攻击承诺时间（秒）：目标离开攻击范围后仍维持攻击状态的缓冲期</summary>
    private float m_AttackCommitmentTime = 1f;
    /// <summary>当前攻击承诺剩余时间</summary>
    private float m_CurrentAttackCommitmentTime = 0;

    public override bool IsPlayer => false;
    /// <summary>玩家的国王单位引用（优先攻击目标）</summary>
    public Unit KingUnit => GameManager.Instance.KingUnit;

    /// <summary>
    /// 敌人行为状态机（每帧执行）。
    ///
    /// Idle/Moving 状态：
    ///   有目标 → 在范围内则进入 Attacking
    ///             范围外则追击目标
    ///   无目标 → 搜索最近敌人 → 找到了则追击
    ///             → 没找到敌人则向国王移动，近距离时将国王设为攻击目标
    ///
    /// Attacking 状态：
    ///   有目标 → 在范围内则刷新承诺时间 + 尝试攻击
    ///             范围外则扣减承诺缓冲时间 → 耗尽后转为追击（Moving）
    ///   无目标 → 回到 Idle
    /// </summary>
    protected override void UpdateBehaviour()
    {
        switch (CurrentState)
        {
            case UnitState.Idle:
            case UnitState.Moving:
                if (HasTarget)
                {
                    if (IsTargetInRange(Target))
                    {
                        SetState(UnitState.Attacking);
                        StopMovement();
                    }
                    else
                    {
                        MoveTo(Target.transform.position);
                    }
                }
                else
                {
                    if (TryFindClosestFoe(out var foe))
                    {
                        SetTarget(foe);
                        MoveTo(foe.transform.position);
                    }
                    else if (KingUnit != null && KingUnit.CurrentState != UnitState.Dead)
                    {
                        // 无战斗目标时向国王移动
                        var distance = Vector3.Distance(transform.position, KingUnit.transform.position);

                        if (distance < m_ObjectDetectionRadius)
                            SetTarget(KingUnit);

                        MoveTo(KingUnit.transform.position);
                    }
                }
                break;

            case UnitState.Attacking:
                if (HasTarget)
                {
                    if (IsTargetInRange(Target))
                    {
                        m_CurrentAttackCommitmentTime = m_AttackCommitmentTime;
                        TryAttackCurrentTarget();
                    }
                    else
                    {
                        m_CurrentAttackCommitmentTime -= Time.deltaTime;
                        // 承诺时间耗尽后退出攻击状态转为追击
                        if (m_CurrentAttackCommitmentTime <= 0)
                            SetState(UnitState.Moving);
                    }
                }
                else
                {
                    SetState(UnitState.Idle);
                }
                break;
        }
    }
}
