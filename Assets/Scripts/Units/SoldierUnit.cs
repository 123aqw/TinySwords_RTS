using UnityEngine;

/// <summary>
/// 近战士兵单位，继承自 HumanoidUnit。
/// 具备自动索敌、近战攻击、进攻/防御姿态切换以及玩家手动撤退机制。
/// 核心行为由 UpdateBehaviour() 实现的状态机驱动。
/// </summary>
public class SoldierUnit : HumanoidUnit
{
    /// <summary>是否处于玩家手动撤退状态（撤退期间停止自动索敌）</summary>
    private bool m_IsRetreating = false;

    /// <summary>
    /// 切换战斗姿态。
    /// 切换到防御姿态时立即停止移动并重置撤退标记。
    /// </summary>
    public override void SetStance(UnitStanceActionSO stanceActionSO)
    {
        base.SetStance(stanceActionSO);

        if (CurrentStance == UnitStance.Defensive)
        {
            SetState(UnitState.Idle);
            StopMovement();
            m_IsRetreating = false;
        }
    }

    /// <summary>
    /// 进入攻击状态时立即减少首次攻击的冷却时间（先手优势）
    /// </summary>
    protected override void OnSetState(UnitState oldState, UnitState newState)
    {
        if (newState == UnitState.Attacking)
        {
            m_NextAutoAttackTime = Time.time + m_AutoAttackFrequency / 2f;
        }
           
        base.OnSetState(oldState, newState);
    }

    /// <summary>
    /// 设置攻击任务后立即朝目标移动（追击）
    /// </summary>
    protected override void OnSetTask(UnitTask oldTask, UnitTask newTask)
    {
        if (newTask == UnitTask.Attack && HasTarget)
        {
            MoveTo(Target.transform.position);
        }
           
        base.OnSetTask(oldTask, newTask);
    }

    /// <summary>
    /// 玩家点击地面设置新目标时检测撤退条件：
    /// 当前正在战斗中 → 进入撤退模式：清除目标、清除攻击任务、朝新位置移动。
    /// </summary>
    protected override void OnSetDestination(DestinationSource source)
    {
        base.OnSetDestination(source);

        if (HasTarget && source == DestinationSource.PlayerClick
            && (CurrentTask == UnitTask.Attack || CurrentState == UnitState.Attacking))
        {
            m_IsRetreating = true;
            SetTarget(null);
            SetTask(UnitTask.None);
        }
    }

    /// <summary>
    /// 到达撤退目的地后退出撤退模式，恢复自动索敌
    /// </summary>
    protected override void OnDestinationReached()
    {
        if (m_IsRetreating)
        {
            m_IsRetreating = false;
        }
    }

    /// <summary>
    /// 士兵行为状态机（每帧由 HumanoidUnit.Update 调用）。
    ///
    /// Idle/Moving 状态：
    ///   有目标 → 在攻击范围内则停止并进入 Attacking
    ///             范围外 → 进攻姿态下追击目标
    ///   无目标 → 进攻姿态 + 非撤退中 → 自动搜索最近敌人
    ///
    /// Attacking 状态：
    ///   有目标 → 在范围内则尝试攻击
    ///             范围外 → 防御姿态下放弃目标
    ///                      进攻姿态下追击目标
    ///   无目标 → 回到 Idle
    /// </summary>
    protected override void UpdateBehaviour()
    {
        if (CurrentState == UnitState.Idle || CurrentState == UnitState.Moving)
        {
            if (HasTarget)
            {
                if (IsTargetInRange(Target))
                {
                    StopMovement();
                    SetState(UnitState.Attacking);
                }
                else if (CurrentStance == UnitStance.Offensive)
                {
                    MoveTo(Target.transform.position);
                }
            }
            else
            {
                if (CurrentStance == UnitStance.Offensive)
                {
                    if (!m_IsRetreating && TryFindClosestFoe(out var foe))
                    {
                        SetTarget(foe);
                        SetTask(UnitTask.Attack);
                    }
                }
            }
        }
        else if (CurrentState == UnitState.Attacking)
        {
            if (HasTarget)
            {
                if (IsTargetInRange(Target))
                {
                    TryAttackCurrentTarget();
                    StopMovement();
                }
                else
                {
                    if (CurrentStance == UnitStance.Defensive)
                    {
                        SetTarget(null);
                        SetState(UnitState.Idle);
                    }
                    else
                    {
                        MoveTo(Target.transform.position);
                    }
                }
            }
            else
            {
                SetState(UnitState.Idle);
            }
        }
    }
}
