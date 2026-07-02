using UnityEngine;

/// <summary>
/// 工人单位，继承自 HumanoidUnit。
/// 游戏中唯一的资源采集与建造执行者，负责伐木、采矿、搬运资源以及建造建筑。
/// 具备完整的工作状态机：移动到目标资源 → 采集 → 满载后搬运至仓库 → 循环。
/// </summary>
public class WorkerUnit : HumanoidUnit
{
    /// <summary>木材采集间隔（秒），每次Tick增加一个单位的木材</summary>
    [SerializeField] private float m_WoodGatherTickTime = 1f;
    /// <summary>每次木材采集Tick获得的木材数量</summary>
    [SerializeField] private int m_WoodPerTick = 4;
    /// <summary>斧头击中树的动画间隔（秒）</summary>
    [SerializeField] private float m_HitTreeFrequency = 0.5f;

    /// <summary>手持木材的精灵渲染器（显示/隐藏采集状态）</summary>
    [SerializeField] private SpriteRenderer m_HoldingWoodSprite;
    /// <summary>手持金块的精灵渲染器</summary>
    [SerializeField] private SpriteRenderer m_HoldingGoldSprite;
    /// <summary>砍树音效配置</summary>
    [SerializeField] private AudioSettings m_ChopAudioSettings;
    /// <summary>建造音效配置</summary>
    [SerializeField] private AudioSettings m_BuildAudioSettings;

    /// <summary>伐木进度计时器</summary>
    private float m_ChoppingTimer;
    /// <summary>斧头击中动画计时器</summary>
    private float m_HitTreeTimer;
    /// <summary>当前已采集的木材数量</summary>
    private int m_WoodCollected;
    /// <summary>当前已采集的金币数量</summary>
    private int m_GoldCollected;
    /// <summary>木材背包容量上限</summary>
    private int m_WoodCapacity = 20;
    /// <summary>金币背包容量上限</summary>
    private int m_GoldCapacity = 10;

    /// <summary>当前分配的目标树木</summary>
    private Tree m_AssignedTree;
    /// <summary>当前分配的目标金矿</summary>
    private GoldMine m_AssignedMine;
    /// <summary>指定的木材存储建筑</summary>
    private StructureUnit m_AssignedWoodStorage;
    /// <summary>指定的金币存储建筑</summary>
    private StructureUnit m_AssignedGoldStorage;

    /// <summary>是否持有木材（背包中有木材）</summary>
    public bool IsHoldingWood => m_WoodCollected > 0;
    /// <summary>是否持有金币（背包中有金币）</summary>
    public bool IsHoldingGold => m_GoldCollected > 0;
    /// <summary>是否持有任何资源</summary>
    public bool IsHoldingResource => IsHoldingWood || IsHoldingGold;

    /// <summary>
    /// 工人行为状态机（每帧执行）。
    ///
    /// 优先级顺序：
    ///   1. Task == Build → 检查是否到达建筑，到达后开始建造
    ///   2. Task == Chop  → 到达树旁后开始砍伐
    ///   3. Task == Mine  → 到达金矿后进入采矿
    ///   4. Task == ReturnResource → 搬运至对应仓库后上交
    ///   5. State == Chopping → 继续砍树直到背包满
    ///
    /// 同时处理手持资源的精灵显示/隐藏。
    /// </summary>
    protected override void UpdateBehaviour()
    {
        // ---- 任务状态机 ----
        if (CurrentTask == UnitTask.Build && HasTarget)
        {
            CheckForConstruction();
        }
        else if (CurrentTask == UnitTask.Chop && m_AssignedTree != null && m_WoodCollected < m_WoodCapacity)
        {
            HandleChoppingTask();
        }
        else if (CurrentTask == UnitTask.Mine && m_AssignedMine != null && !IsHoldingGold)
        {
            HandleMinningTask();
        }
        else if (CurrentTask == UnitTask.ReturnResource)
        {
            // 到达金库：上交金币，自动返回金矿继续采矿
            if (IsHoldingGold && TryToReturnResources(m_AssignedGoldStorage))
            {
                GameManager.Instance.ShowTextPopup(m_GoldCollected.ToString(), GetTopPosition(), Color.yellow);
                GameManager.Instance.AddResources(m_GoldCollected, 0);
                m_GoldCollected = 0;
                MoveTo(GameManager.Instance.ActiveGoldMine.GetBottomPosition());
                SetTask(UnitTask.Mine);
            }
            // 到达木库：上交木材，自动寻找下一个未认领的树
            else if (IsHoldingWood && TryToReturnResources(m_AssignedWoodStorage, 1f))
            {
                GameManager.Instance.ShowTextPopup(m_WoodCollected.ToString(), GetTopPosition(), Color.green);
                GameManager.Instance.AddResources(0, m_WoodCollected);
                m_WoodCollected = 0;
                TryMoveToClosestTree();
            }
        }

        // Chopping 状态持续时继续砍树
        if (CurrentState == UnitState.Chopping && m_WoodCollected < m_WoodCapacity)
        {
            StartChopping();
        }

        // 更新手持资源精灵显示
        HandleResourceDisplay();
    }

    #region 公共接口 

    /// <summary>建造完成回调：重置所有工作状态</summary>
    public void OnBuildingFinished() => ResetState();

    public void SetWoodStorage(StructureUnit storage) => m_AssignedWoodStorage = storage;
    public void SetGoldStorage(StructureUnit storage) => m_AssignedGoldStorage = storage;

    /// <summary>派遣工人前往建造指定建筑</summary>
    public void SendToBuild(StructureUnit structure, DestinationSource destinationSource = DestinationSource.CodeTriggered)
    {
        MoveTo(structure.transform.position, destinationSource);
        SetTarget(structure);
        SetTask(UnitTask.Build);
    }

    /// <summary>派遣工人前往砍伐指定树木。先尝试认领（Claim），成功后再去</summary>
    public void SendToChop(Tree tree, DestinationSource destinationSource = DestinationSource.CodeTriggered)
    {
        if (tree.TryToClaim())
        {
            MoveTo(tree.GetBottomPosition(), destinationSource);
            SetTask(UnitTask.Chop);
            m_AssignedTree = tree;
        }
    }

    /// <summary>派遣工人前往指定金矿</summary>
    public void SendToMine(GoldMine mine, DestinationSource destinationSource = DestinationSource.CodeTriggered)
    {
        MoveTo(mine.GetBottomPosition(), destinationSource);
        SetTask(UnitTask.Mine);
        m_AssignedMine = mine;
    }

    /// <summary>进入矿洞时调用：隐藏工人模型</summary>
    public void OnEnterMine() => Hide();

    /// <summary>离开矿洞时调用：显示模型 + 自动装填满金币 + 自动寻找最近金库存放</summary>
    public void OnLeaveMine()
    {
        Show();
        m_GoldCollected = m_GoldCapacity;
        SetState(UnitState.Idle);

        m_AssignedGoldStorage = GameManager.Instance.FindClosestGoldStorage(transform.position);

        if (m_AssignedGoldStorage != null)
        {
            MoveTo(m_AssignedGoldStorage.transform.position);
            SetTask(UnitTask.ReturnResource);
        }
    }

    /// <summary>播放建造音效（由 BuildingProcess 按频率调用）</summary>
    public void PlayBuildSound() => AudioManager.Instance.PlaySound(m_BuildAudioSettings, transform.position);
    #endregion

    #region 虚方法重写
    protected override void OnSetDestination(DestinationSource source)
    {
        base.OnSetDestination(source);
        if (CurrentState == UnitState.Minig) return;
        SetState(UnitState.Moving);
        ResetState(); // 移动时清空当前工作状态
    }

    protected override void Die()
    {
        base.Die();
        if (m_AssignedTree != null) m_AssignedTree.Release(); // 死亡时释放认领的树
    }
    #endregion

    #region 内部辅助方法

    /// <summary>检测是否已到达存储建筑，距离小于阈值则返回 true</summary>
    private bool TryToReturnResources(StructureUnit storage, float distanceThreshold = 0.5f)
    {
        if (storage != null)
        {
            var closestPoint = storage.Collider.ClosestPoint(transform.position);
            var distance = Vector3.Distance(closestPoint, transform.position);
            return distance < distanceThreshold;
        }
        return false;
    }

    /// <summary>根据背包中资源类型切换手持精灵的显示/隐藏</summary>
    private void HandleResourceDisplay()
    {
        if (IsHoldingResource)
        {
            if (IsHoldingGold)
            {
                m_HoldingGoldSprite.gameObject.SetActive(true);
                m_HoldingWoodSprite.gameObject.SetActive(false);
            }
            else
            {
                m_HoldingGoldSprite.gameObject.SetActive(false);
                m_HoldingWoodSprite.gameObject.SetActive(true);
            }
            m_TroopsAnimator.SetIsHoldingResourceFloat(1f);
        }
        else
        {
            m_HoldingGoldSprite.gameObject.SetActive(false);
            m_HoldingWoodSprite.gameObject.SetActive(false);
            m_TroopsAnimator.SetIsHoldingResourceFloat(0f);
        }
    }

    /// <summary>采矿任务处理：到达金矿底部后尝试进入矿洞（受矿洞容量和冷却限制）</summary>
    private void HandleMinningTask()
    {
        var mineBottomPosition = m_AssignedMine.GetBottomPosition();
        var workerClosestPoint = Collider.ClosestPoint(mineBottomPosition);
        var distance = Vector3.Distance(mineBottomPosition, workerClosestPoint);

        if (distance <= 0.20f)
        {
            if (m_AssignedMine.TryToEnterMine(this))
            {
                m_WoodCollected = 0;
                StopMovement();
                SetState(UnitState.Minig);
            }
        }
    }

    /// <summary>伐木任务处理：到达树底部后进入 Chopping 状态</summary>
    private void HandleChoppingTask()
    {
        var treeBottomPosition = m_AssignedTree.GetBottomPosition();
        var workerClosestPoint = Collider.ClosestPoint(treeBottomPosition);
        var distance = Vector3.Distance(treeBottomPosition, workerClosestPoint);

        if (distance <= 0.1f)
        {
            m_GoldCollected = 0;
            StopMovement();
            SetState(UnitState.Chopping);
        }
    }

    /// <summary>
    /// 砍树循环：
    ///   每次 Tick 累积木材 → 按频率播放砍树动画和音效 → 背包满后自动寻找木库存放。
    /// </summary>
    private void StartChopping()
    {
        m_TroopsAnimator.IsChopping(true);
        m_ChoppingTimer += Time.deltaTime;
        m_HitTreeTimer += Time.deltaTime;

        // 砍树动画 + 音效
        if (m_HitTreeTimer >= m_HitTreeFrequency)
        {
            m_HitTreeTimer = 0;
            m_AssignedTree.Hit();
            AudioManager.Instance.PlaySound(m_ChopAudioSettings, transform.position);
        }

        // 积累木材
        if (m_ChoppingTimer >= m_WoodGatherTickTime)
        {
            m_WoodCollected += m_WoodPerTick;
            m_ChoppingTimer = 0;

            if (m_WoodCollected >= m_WoodCapacity)
            {
                HandleChoppingFinished();
            }
        }
    }

    /// <summary>伐木完成：停止砍树动画 → 寻找最近木库 → 切换到搬运状态</summary>
    private void HandleChoppingFinished()
    {
        m_TroopsAnimator.IsChopping(false);

        m_AssignedWoodStorage = GameManager.Instance.FindClosestWoodStorage(transform.position);

        if (m_AssignedWoodStorage != null)
        {
            var closestPointOnStorage = m_AssignedWoodStorage.Collider.ClosestPoint(transform.position);
            MoveTo(closestPointOnStorage);
        }

        SetState(UnitState.Idle);
        SetTask(UnitTask.ReturnResource);
    }

    /// <summary>检查是否到达建筑附近，到达后开始建造</summary>
    private void CheckForConstruction()
    {
        var distanceToConstruction = Vector3.Distance(transform.position, Target.transform.position);
        if (distanceToConstruction <= m_ObjectDetectionRadius && CurrentState == UnitState.Idle)
        {
            StartBuilding(Target as StructureUnit);
        }
    }

    /// <summary>开始建造：切换建造状态 + 播放建造动画 + 将工人注册到 BuildingProcess</summary>
    private void StartBuilding(StructureUnit structure)
    {
        SetState(UnitState.Building);
        m_TroopsAnimator.IsBuilding(true);
        structure.AssignWorkerToBuildProcess(this);
    }

    /// <summary>寻找最近的未被认领的树并去砍伐</summary>
    private void TryMoveToClosestTree()
    {
        var closestTree = GameManager.Instance.FindClosestUnclaimedTree(transform.position);
        if (closestTree != null) SendToChop(closestTree);
    }

    /// <summary>
    /// 重置所有工作状态：清除任务、停止建造/砍树动画、
    /// 释放已认领的树、重置计时器。
    /// </summary>
    private void ResetState()
    {
        SetTask(UnitTask.None);

        if (HasTarget) CleanupTarget();

        m_TroopsAnimator.IsBuilding(false);
        m_TroopsAnimator.IsChopping(false);
        m_ChoppingTimer = 0;

        if (m_AssignedTree != null)
        {
            m_AssignedTree.Release();
            m_AssignedTree = null;
        }
    }

    /// <summary>清理当前目标：如果是建筑则解除建造关联</summary>
    private void CleanupTarget()
    {
        if (Target is StructureUnit structure)
            structure.UnassignWorkerFromBuildProcess();
        SetTarget(null);
    }
    #endregion
}
