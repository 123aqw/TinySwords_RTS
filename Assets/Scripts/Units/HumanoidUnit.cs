using System.Collections;
using UnityEngine;

/// <summary>
/// 人形单位中间层，继承自 Unit。
/// 为所有可自主移动的"人形"单位（士兵、工人、敌人）提供：
/// 速度计算与平滑、移动动画驱动、脚步声播放、攻击动画处理以及死亡延迟销毁。
/// </summary>
public class HumanoidUnit : Unit
{
    /// <summary>脚步声的音频配置</summary>
    [SerializeField] private AudioSettings m_FootstepAudioSettings;
    /// <summary>脚步声最小间隔（秒）</summary>
    [SerializeField] private float m_FootstepFrequency = 0.3f;

    /// <summary>当前速度向量（通过位置差计算，不受 timeScale 影响）</summary>
    protected Vector2 m_Velocity;
    /// <summary>上一帧的位置（用于速度差计算）</summary>
    protected Vector3 m_LastPosition;

    /// <summary>速度平滑插值因子</summary>
    protected float m_SmoothFactor = 50;
    /// <summary>平滑后的速度值（用于动画混合）</summary>
    protected float m_SmoothedSpeed;

    /// <summary>当前速度大小</summary>
    public float CurrentSpeed => m_Velocity.magnitude;

    /// <summary>上次播放脚步声的时间戳</summary>
    private float m_LastFootStepTime;

    protected override void Start()
    {
        base.Start();
        m_LastPosition = transform.position;
    }

    /// <summary>
    /// 每帧更新主循环：计算速度 → 子类行为逻辑 → 同步动画参数。
    /// 死亡或采矿状态时跳过。
    /// </summary>
    protected void Update()
    {
        if (CurrentState == UnitState.Dead || CurrentState == UnitState.Minig) return;

        UpdateVelocity();
        UpdateBehaviour();
        UpdateMovementAnimation();
    }

    /// <summary>子类重写以定义各自的 AI 行为逻辑</summary>
    protected virtual void UpdateBehaviour() { }

    /// <summary>
    /// 通过每帧位置差计算速度向量（除以 unscaledDeltaTime 使 Time.timeScale 不影响动画速度）。
    /// 自动根据平滑速度切换 Idle/Moving 状态。
    /// 被选中移动时按频率播放脚步声。
    /// </summary>
    protected virtual void UpdateVelocity()
    {
        m_Velocity = new Vector2(
            (transform.position.x - m_LastPosition.x),
            (transform.position.y - m_LastPosition.y)
        ) / Time.unscaledDeltaTime;

        m_LastPosition = transform.position;

        // 平滑速度值，防止动画因瞬时速度尖峰而抖动
        m_SmoothedSpeed = Mathf.Lerp(m_SmoothedSpeed, CurrentSpeed, Time.unscaledDeltaTime * m_SmoothFactor);

        // 非攻击状态下自动切换 Idle/Moving
        if (CurrentState != UnitState.Attacking)
        {
            var state = m_SmoothedSpeed > 0.1f ? UnitState.Moving : UnitState.Idle;
            SetState(state);
        }

        // 被选中 + 移动中 + 满足脚步声间隔 → 播放脚步声
        if (IsTargeted && CurrentState == UnitState.Moving && Time.time >= m_LastFootStepTime + m_FootstepFrequency)
        {
            AudioManager.Instance.PlaySound(m_FootstepAudioSettings, transform.position);
            m_LastFootStepTime = Time.time;
        }
    }

    /// <summary>同步速度参数到动画控制器（Run 混合树）</summary>
    protected virtual void UpdateMovementAnimation()
    {
        m_TroopsAnimator.SetRun(Mathf.Clamp01(m_SmoothedSpeed));
    }

    /// <summary>
    /// 攻击动画：根据目标方向判断攻击方位。
    /// X 轴偏移 > Y 轴偏移 → 水平攻击（flipX 控制方向）；
    /// 否则 → 上/下方向动画。
    /// </summary>
    protected override void PerformAttackAnimation()
    {
        Vector3 direction = (Target.transform.position - transform.position).normalized;

        if (Mathf.Abs(direction.x) > Mathf.Abs(direction.y))
        {
            m_SpriteRenderer.flipX = direction.x < 0;
            m_TroopsAnimator.TriggerAttackHorizontal();
        }
        else
        {
            m_TroopsAnimator.TriggerAttackDirectional(direction);
        }
    }

    /// <summary>
    /// 死亡效果：播放死亡动画 → 延迟 1.2 秒后销毁 GameObject。
    /// 若该单位是国王，延迟销毁前触发游戏失败。
    /// </summary>
    protected override void RunDeadEffect()
    {
        m_TroopsAnimator.TriggerDead();
        StartCoroutine(LateObjectDestroy(1.2f));
    }

    private IEnumerator LateObjectDestroy(float delay)
    {
        yield return new WaitForSeconds(delay);
        Destroy(gameObject);

        if (IsKingUnit) GameManager.Instance.HandleGameOver(false);
    }
}
