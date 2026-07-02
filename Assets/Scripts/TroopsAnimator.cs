using UnityEngine;

/// <summary>
/// 角色动画控制器，封装 Animator 参数的设置接口。
/// 使用 Animator.StringToHash 预计算所有参数哈希值以提高性能。
/// 支持：移动速度、建造、砍伐、死亡、多方向攻击（上/下/水平）、通用攻击、手持资源等动画状态。
/// </summary>
public class TroopsAnimator : MonoBehaviour
{
    /// <summary>Unity Animator 组件引用</summary>
    private Animator animator;

    /// <summary>移动速度参数哈希（控制 Idle/Run 混合）</summary>
    private readonly int SpeedHash = Animator.StringToHash("Speed");
    /// <summary>建造动画参数哈希</summary>
    private readonly int isBuilding = Animator.StringToHash("isBuilding");
    /// <summary>死亡动画参数哈希</summary>
    private readonly int Dead = Animator.StringToHash("Dead");
    /// <summary>水平攻击动画参数哈希</summary>
    private readonly int AttackHorizontal = Animator.StringToHash("AttackHorizontal");
    /// <summary>砍伐动画参数哈希</summary>
    private readonly int isChopping = Animator.StringToHash("IsChopping");
    /// <summary>手持资源动画参数哈希</summary>
    private readonly int IsHoldingResourceHash = Animator.StringToHash("IsHoldingResource");
    /// <summary>通用攻击动画参数哈希（非方向性）</summary>
    private readonly int Attack = Animator.StringToHash("Attack");
    /// <summary>向上攻击动画参数哈希</summary>
    private readonly int AttackUpHash = Animator.StringToHash("AttackUp");
    /// <summary>向下攻击动画参数哈希</summary>
    private readonly int AttackDownHash = Animator.StringToHash("AttackDown");

    private readonly int Hit = Animator.StringToHash("Hit");

    /// <summary>初始化：获取 Animator 组件，若缺失则报错</summary>
    private void Awake()
    {
        animator = GetComponent<Animator>();
        if (animator == null)
        {
            Debug.LogError($"TroopsAnimator: 未找到 Animator 组件 on {gameObject.name}");
        }
    }

    /// <summary>
    /// 设置移动速度动画参数（0~1），控制 Idle/Walk/Run 混合。
    /// </summary>
    /// <param name="currentSpeed">当前速度值（0~1 范围）</param>
    public void SetRun(float currentSpeed)
    {
        if (animator == null) return;
        animator.SetFloat(SpeedHash, currentSpeed);
    }

    /// <summary>设置建造动画状态</summary>
    public void IsBuilding(bool value)
    {
        animator.SetBool(isBuilding, value);
    }

    /// <summary>设置砍伐动画状态</summary>
    public void IsChopping(bool value)
    {
        animator.SetBool(isChopping, value);
    }

    /// <summary>触发水平方向攻击动画（一次性 Trigger）</summary>
    public void TriggerAttackHorizontal()
    {
        animator.SetTrigger(AttackHorizontal);
    }

    /// <summary>触发死亡动画</summary>
    public void TriggerDead()
    {
        animator.SetTrigger(Dead);
    }

    /// <summary>触发通用攻击动画（非方向性，用于敌人等单位）</summary>
    public void TriggerAttack()
    {
        animator.SetTrigger(Attack);
    }

    /// <summary>
    /// 设置手持资源动画混合参数（0=无，1=持有）。
    /// </summary>
    public void SetIsHoldingResourceFloat(float value)
    {
        if (animator == null) return;
        animator.SetFloat(IsHoldingResourceHash, value);
    }

    /// <summary>
    /// 根据攻击方向触发对应的方向性攻击动画。
    /// y > 0 时触发向上攻击，否则触发向下攻击。
    /// </summary>
    /// <param name="direction">攻击方向向量</param>
    public void TriggerAttackDirectional(Vector2 direction)
    {
        if (animator == null) return;

        // y > 0 表示目标在自身之上，播放向上攻击
        if (direction.y > 0)
        {
            animator.SetTrigger(AttackUpHash);
        }
        else
        {
            animator.SetTrigger(AttackDownHash);
        }
    }

    /// <summary>
    /// 砍树动画
    /// </summary>
    public void TriggerHit()
    {
        animator.SetTrigger(Hit);
    }
}
