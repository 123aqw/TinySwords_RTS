using System.Collections;
using UnityEngine;

/// <summary>
/// 单位行为状态：描述单位当前正在执行的底层动作。
/// 与 UnitTask（高层目标）正交——例如 Moving 状态下可能在执行 Attack 任务。
/// </summary>
public enum UnitState
{
    /// <summary>空闲：无移动、无攻击、无工作</summary>
    Idle,
    /// <summary>移动中</summary>
    Moving,
    /// <summary>正在攻击</summary>
    Attacking,
    /// <summary>正在砍树</summary>
    Chopping,
    /// <summary>正在矿洞中采矿（隐藏状态）</summary>
    Minig,
    /// <summary>正在建造建筑</summary>
    Building,
    /// <summary>已死亡</summary>
    Dead
}

/// <summary>
/// 单位高层任务目标：描述单位当前"为什么要做这件事"。
/// 与 UnitState（底层动作）正交，用于驱动行为决策。
/// </summary>
public enum UnitTask
{
    /// <summary>无任务</summary>
    None,
    /// <summary>建造任务</summary>
    Build,
    /// <summary>伐木任务</summary>
    Chop,
    /// <summary>采矿任务</summary>
    Mine,
    /// <summary>攻击任务</summary>
    Attack,
    /// <summary>返回资源任务</summary>
    ReturnResource
}

/// <summary>
/// 移动指令来源枚举，用于区分玩家操作和代码自动行为，触发不同的音效反馈。
/// </summary>
public enum DestinationSource
{
    /// <summary>代码触发的移动（自动寻敌、搬运资源等），不播放交互音效</summary>
    CodeTriggered,
    /// <summary>玩家点击触发的移动，播放交互音效</summary>
    PlayerClick
}

/// <summary>
/// 所有游戏单位的抽象基类。
/// 提供单位的通用属性和行为：移动、攻击、受伤、死亡、选中、姿态切换。
/// 子类通过重写虚方法实现特定单位类型的行为差异（策略模式）。
/// </summary>
public abstract class Unit : MonoBehaviour
{
    /// <summary>是否为核心单位（国王），死亡的玩家单位会触发游戏失败</summary>
    [SerializeField] private bool m_IsKingUnit = false;
    /// <summary>该单位可执行的操作列表（建造/训练/姿态切换等 ScriptableObject）</summary>
    [SerializeField] private ActionSO[] m_Actions;
    /// <summary>物体探测半径：自动索敌、检测建造目标的视野范围</summary>
    [SerializeField] protected float m_ObjectDetectionRadius = 3f;
    /// <summary>索敌检测频率（秒），避免每帧检测以节省性能</summary>
    [SerializeField] protected float m_UnitDetectionCheckRate = 0.5f;
    /// <summary>攻击范围（世界单位），近战 1.0 / 远程可更大</summary>
    [SerializeField] protected float m_AttackRange = 1.0f;
    /// <summary>自动攻击冷却时间（秒），两次攻击的最小间隔</summary>
    [SerializeField] protected float m_AutoAttackFrequency = 1.5f;
    /// <summary>攻击伤害延迟（秒</summary>
    [SerializeField] protected float m_AutoAttackDamageDelay = 0.5f;
    /// <summary>每次普通攻击的基础伤害值</summary>
    [SerializeField] protected int m_AutoAttackDamage = 7;
    /// <summary>最大生命值</summary>
    [SerializeField] protected int m_Health = 100;
    /// <summary>受伤时闪烁的颜色</summary>
    [SerializeField] protected Color m_DamageFlashColor = new Color(1f, 0.65f, 0.65f, 1f);

    [Header("音频")]
    [SerializeField] protected AudioSettings m_InteractionAudioSettings;
    [SerializeField] protected AudioSettings m_AttackAudioSettings;
    [SerializeField] protected AudioSettings m_TerminationAudioSettings;

    /// <summary>当前是否被玩家选中</summary>
    public bool IsTargeted;
    /// <summary>AI 移动组件引用</summary>
    protected AIPawn m_AIPawn;
    /// <summary>Sprite 渲染器引用</summary>
    protected SpriteRenderer m_SpriteRenderer;
    /// <summary>原始材质（选中高亮前）</summary>
    protected Material m_OriginalMaterial;
    /// <summary>选中高亮材质（Outline）</summary>
    protected Material m_HighlightMaterial;
    /// <summary>2D 胶囊碰撞体引用</summary>
    protected CapsuleCollider2D m_Collider;
    /// <summary>下次索敌检测的时间戳</summary>
    protected float m_NextUnitDetectionTime;
    /// <summary>下次可攻击的时间戳</summary>
    protected float m_NextAutoAttackTime;
    /// <summary>当前生命值</summary>
    protected int m_CurrentHealth;
    /// <summary>当前战斗姿态（进攻/防御）</summary>
    protected UnitStance m_CurrentStance = UnitStance.Offensive;
    /// <summary>动画控制器引用</summary>
    protected TroopsAnimator m_TroopsAnimator;

    /// <summary>当前行为状态</summary>
    public UnitState CurrentState { get; protected set; } = UnitState.Idle;
    /// <summary>当前任务目标</summary>
    public UnitTask CurrentTask { get; protected set; } = UnitTask.None;
    /// <summary>当前攻击/交互目标</summary>
    public Unit Target { get; protected set; }

    /// <summary>是否为玩家阵营单位</summary>
    public virtual bool IsPlayer => true;
    /// <summary>是否为建筑类型单位</summary>
    public virtual bool IsBuilding => false;

    public ActionSO[] Actions => m_Actions;
    public SpriteRenderer Renderer => m_SpriteRenderer;
    public bool HasTarget => Target != null;
    public int CurrentHealth => m_CurrentHealth;
    public UnitStance CurrentStance => m_CurrentStance;
    public CapsuleCollider2D Collider => m_Collider;
    public bool IsKingUnit => m_IsKingUnit;

    /// <summary>
    /// 注册单位到 GameManager 的单位列表中（玩家/敌人/建筑分类）。
    /// 子类可重写以改变注册时机。
    /// </summary>
    protected virtual void Start()
    {
        RegisterUnit();
    }

    /// <summary>
    /// 初始化组件引用：AI 移动组件、碰撞体、渲染器、材质。
    /// 绑定 AIPawn 的路径点事件到转向逻辑。
    /// </summary>
    protected void Awake()
    {
        if (TryGetComponent<AIPawn>(out var aiPawn))
        {
            m_AIPawn = aiPawn;
            m_AIPawn.OnNewPositionSelected += TurnToPosition;
            m_AIPawn.OnDestinationReached += OnDestinationReached;
        }
        m_TroopsAnimator = GetComponent<TroopsAnimator>();
        m_Collider = GetComponent<CapsuleCollider2D>();
        m_SpriteRenderer = GetComponent<SpriteRenderer>();
        m_OriginalMaterial = m_SpriteRenderer.material;
        m_HighlightMaterial = Resources.Load<Material>("Materials/Outline");
        m_CurrentHealth = m_Health;
    }

    /// <summary>销毁时解绑事件，防止内存泄漏</summary>
    private void OnDestroy()
    {
        if (m_AIPawn != null)
        {
            m_AIPawn.OnNewPositionSelected -= TurnToPosition;
            m_AIPawn.OnDestinationReached -= OnDestinationReached;
        }
    }

    /// <summary>设置当前任务目标</summary>
    public void SetTask(UnitTask task) => OnSetTask(CurrentTask, task);

    /// <summary>设置当前行为状态</summary>
    public void SetState(UnitState state) => OnSetState(CurrentState, state);

    /// <summary>
    /// 设置攻击/交互目标。
    /// 如果是玩家点击触发，播放交互音效反馈。
    /// </summary>
    public void SetTarget(Unit target, DestinationSource destinationSource = DestinationSource.CodeTriggered)
    {
        if (destinationSource == DestinationSource.PlayerClick)
        {
            OnPlayInteractionSound();
        }
        Target = target;
    }

    /// <summary>
    /// 切换战斗姿态（进攻/防御）。
    /// 同步更新 UI 操作栏中对应姿态按钮的高亮状态。
    /// </summary>
    public virtual void SetStance(UnitStanceActionSO stanceActionSO)
    {
        m_CurrentStance = stanceActionSO.UnitStance;

        for (int i = 0; i < m_Actions.Length; i++)
        {
            if (m_Actions[i] == stanceActionSO)
            {
                GameManager.Instance.FocusActionUI(i);
                return;
            }
        }
    }

    /// <summary>隐藏单位（采矿时）</summary>
    public void Hide()
    {
        m_SpriteRenderer.enabled = false;
        m_Collider.enabled = false;
    }

    /// <summary>显示单位（采矿结束后）</summary>
    public void Show()
    {
        m_SpriteRenderer.enabled = true;
        m_Collider.enabled = true;
    }

    /// <summary>
    /// 移动单位到指定位置。
    /// 根据移动方向自动翻转精灵（flipX），委托给 AIPawn 进行寻路。
    /// </summary>
    /// <param name="destination">目标世界坐标</param>
    /// <param name="source">指令来源（玩家点击 / 代码触发）</param>
    public void MoveTo(Vector3 destination, DestinationSource source = DestinationSource.CodeTriggered)
    {
        var direction = (destination - transform.position).normalized;
        m_SpriteRenderer.flipX = direction.x < 0;
        m_AIPawn.SetDestination(destination);
        OnSetDestination(source);
    }

    /// <summary>
    /// 选中单位：播放交互音效、高亮轮廓材质、同步 UI 姿态按钮。
    /// </summary>
    public void Select()
    {
        OnPlayInteractionSound();
        Highlight();
        IsTargeted = true;

        for (int i = 0; i < m_Actions.Length; i++)
        {
            if (m_Actions[i] is UnitStanceActionSO stanceAction && stanceAction.UnitStance == m_CurrentStance)
            {
                GameManager.Instance.FocusActionUI(i);
                return;
            }
        }
    }

    /// <summary>取消选中：恢复原始材质</summary>
    public void Deselect()
    {
        UnHighlight();
        IsTargeted = false;
    }

    /// <summary>立即停止移动</summary>
    public void StopMovement()
    {
        if (m_AIPawn != null) m_AIPawn.Stop();
    }

    /// <summary>获取单位顶部世界坐标（用于伤害数字等 UI 定位）</summary>
    public Vector3 GetTopPosition()
    {
        if (m_Collider == null) return transform.position;
        return transform.position + Vector3.up * m_Collider.size.y / 2;
    }

    #region 虚方法（子类重写点） 

    protected virtual void OnSetDestination(DestinationSource source)
    {
        if (source == DestinationSource.PlayerClick)
            OnPlayInteractionSound();
    }

    protected virtual void OnSetTask(UnitTask oldTask, UnitTask newTask)
    {
        CurrentTask = newTask;
    }

    protected virtual void OnSetState(UnitState oldState, UnitState newState)
    {
        CurrentState = newState;
    }

    /// <summary>
    /// 到达目的地回调（子类可重写以处理到达后的逻辑）
    /// </summary>
    protected virtual void OnDestinationReached() { }
    #endregion

    #region 音频 
    protected virtual void OnPlayAttackSound()
        => AudioManager.Instance.PlaySound(m_AttackAudioSettings, transform.position);

    protected virtual void OnPlayInteractionSound()
        => AudioManager.Instance.PlaySound(m_InteractionAudioSettings, transform.position);

    protected virtual void OnPlayTerminationSound()
        => AudioManager.Instance.PlaySound(m_TerminationAudioSettings, transform.position);
    #endregion

    #region 单位注册 / 注销
    protected virtual void RegisterUnit() => GameManager.Instance.RegisterUnit(this);
    protected virtual void UnregisterUnit() => GameManager.Instance.UnregisterUnit(this);
    #endregion

    #region 战斗相关 

    /// <summary>
    /// 尝试寻找最近敌方单位。
    /// 按 m_UnitDetectionCheckRate 频率检测，避免每帧进行全量距离计算。
    /// </summary>
    /// <returns>找到返回 true + foe 引用；未到检测周期或无目标返回 false</returns>
    protected virtual bool TryFindClosestFoe(out Unit foe)
    {
        if (Time.time >= m_NextUnitDetectionTime)
        {
            m_NextUnitDetectionTime = Time.time + m_UnitDetectionCheckRate;
            foe = GameManager.Instance.FindClosestUnit(transform.position, m_ObjectDetectionRadius, !IsPlayer);
            return foe != null;
        }
        foe = null;
        return false;
    }

    /// <summary>
    /// 攻击就绪：播放音效、播放动画、延迟造成伤害。
    /// 近战在延迟后直接扣血；远程子类重写此方法以发射弹射物。
    /// </summary>
    protected virtual void OnAttackReady(Unit target)
    {
        OnPlayAttackSound();
        PerformAttackAnimation();
        StartCoroutine(DelayDamage(m_AutoAttackDamageDelay, m_AutoAttackDamage, Target));
    }

    /// <summary>
    /// 尝试对当前目标执行一次攻击。
    /// 受 m_AutoAttackFrequency 冷却限制；目标已死亡则返回 false。
    /// </summary>
    protected virtual bool TryAttackCurrentTarget()
    {
        if (Target.CurrentState == UnitState.Dead) return false;
        if (Time.time >= m_NextAutoAttackTime)
        {
            m_NextAutoAttackTime = Time.time + m_AutoAttackFrequency;
            OnAttackReady(Target);
            return true;
        }
        return false;
    }

    protected virtual void PerformAttackAnimation() { }

    /// <summary>死亡特效（子类重写）</summary>
    protected virtual void RunDeadEffect() { }

    /// <summary>
    /// 死亡处理：切换死亡状态、播放音效、停止移动、播放死亡特效、注销单位。
    /// </summary>
    protected virtual void Die()
    {
        SetState(UnitState.Dead);
        OnPlayTerminationSound();
        if (m_AIPawn != null) StopMovement();
        RunDeadEffect();
        UnregisterUnit();
    }
    #endregion

    #region 伤害系统 

    private Coroutine m_FlashCoroutine;

    /// <summary>
    /// 受到伤害。
    /// 已死亡则忽略；扣血后显示伤害数字 + 播放闪烁特效；
    /// 若当前无目标则会自动将攻击者设为目标（自动反击）。
    /// </summary>
    /// <param name="damage">伤害值</param>
    /// <param name="damager">伤害来源单位</param>
    public virtual void TakeDamage(int damage, Unit damager)
    {
        if (CurrentState == UnitState.Dead) return;

        m_CurrentHealth -= damage;

        if (!HasTarget) { 
            SetTarget(damager); // 受击自动反击
        } 

        GameManager.Instance.ShowTextPopup(damage.ToString(), GetTopPosition(), Color.red);

        // 防止多个 FlashEffect 协程叠加
        if (m_FlashCoroutine == null)
        {
            m_FlashCoroutine = StartCoroutine(FlashEffect(0.2f, 2, m_DamageFlashColor));
        }

        if (m_CurrentHealth <= 0)
        {
            Die();
        }
    }

    /// <summary>受伤闪烁协程：在指定持续时间内以指定颜色交替闪烁</summary>
    protected IEnumerator FlashEffect(float duration, int flashCount, Color color)
    {
        Color originalColor = m_SpriteRenderer.color;

        for (int i = 0; i < flashCount; i++)
        {
            m_SpriteRenderer.color = color;
            yield return new WaitForSeconds(duration / 2f);
            m_SpriteRenderer.color = originalColor;
            yield return new WaitForSeconds(duration / 2f);
        }

        m_SpriteRenderer.color = originalColor;
        m_FlashCoroutine = null;
    }

    /// <summary>延迟伤害协程：等待动画前摇完成后才造成实际伤害</summary>
    protected IEnumerator DelayDamage(float delay, int damage, Unit target)
    {
        yield return new WaitForSeconds(delay);

        if (target != null)
        {
            if (target.CurrentState == UnitState.Dead)
            {
                SetTarget(null);
            }
            else
            {
                target.TakeDamage(damage, this);
            }  
        }
    }
    #endregion

    #region 工具方法 

    /// <summary>
    /// 目标是否在攻击范围内（基于碰撞体表面距离判定，大体积单位更准确）
    /// </summary>
    protected bool IsTargetInRange(Unit target)
    {
        var targetCollider = target.Collider;
        var targetClosestPoint = targetCollider.ClosestPoint(transform.position);
        return Vector3.Distance(targetClosestPoint, transform.position) <= m_AttackRange;
    }

    /// <summary>
    /// 在探测半径内检测所有碰撞体（用于资源/敌人探测）
    /// </summary>
    protected Collider2D[] RunProximityObjectDetection()
    {
        return Physics2D.OverlapCircleAll(transform.position, m_ObjectDetectionRadius);
    }

    #endregion

    #region 内部方法 

    /// <summary>
    /// AIPawn 到达新路径点时触发：根据移动方向翻转精灵
    /// </summary>
    private void TurnToPosition(Vector3 newPosition)
    {
        if (HasTarget && !IsPlayer) return;
        var direction = (newPosition - transform.position).normalized;
        m_SpriteRenderer.flipX = direction.x < 0;
    }

    private void Highlight() => m_SpriteRenderer.material = m_HighlightMaterial;
    private void UnHighlight() => m_SpriteRenderer.material = m_OriginalMaterial;

    /// <summary>
    /// 编辑器中绘制探测范围和攻击范围的 Gizmo 辅助线
    /// </summary>
    private void OnDrawGizmos()
    {
        Gizmos.color = new Color(0, 0, 1, 0.3f);
        Gizmos.DrawSphere(transform.position, m_ObjectDetectionRadius);

        Gizmos.color = new Color(1, 0, 0, 0.4f);
        Gizmos.DrawSphere(transform.position, m_AttackRange);
    }
    #endregion
}
