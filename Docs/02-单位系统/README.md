# 02 - 单位系统 (Unit System)

## 继承体系

```
Unit (abstract)                     ← 所有单位基类
├── HumanoidUnit                    ← 人形单位（移动/动画/脚步声）
│   ├── SoldierUnit                 ← 近战士兵（自动索敌/攻击/姿态切换）
│   │   └── RangerUnit              ← 远程士兵（发射弹射物）
│   ├── WorkerUnit                  ← 工人（伐木/采矿/建造/搬运）
│   ├── EnemyUnit                   ← 敌方近战单位（攻击国王优先）
│   │   └── EnemyRangerUnit         ← 敌方远程单位
├── StructureUnit                   ← 建筑基类（建造流程/可行走性更新）
│   └── TowerUnit                   ← 防御塔（自动射击/淡出死亡）
```

## 1. Unit 基类

**文件**: `Assets/Scripts/Units/Unit.cs`

### 状态与任务枚举

```csharp
public enum UnitState
{
    Idle, Moving, Attacking, Chopping, Minig, Building, Dead
}

public enum UnitTask
{
    None, Build, Chop, Mine, Attack, ReturnResource
}

public enum DestinationSource
{
    CodeTriggered,    // 代码触发的移动（自动寻敌等）
    PlayerClick       // 玩家点击触发的移动
}
```

`UnitState` 表示单位当前的**行为状态**（做什么动作），`UnitTask` 表示单位的**高层任务目标**（为什么要做）。两者正交：例如 Soldier 可以在 `Moving` 状态下执行 `Attack` 任务（跑向敌人）。

### 核心序列化字段

```csharp
// 战斗属性
[SerializeField] protected float m_AttackRange = 1.0f;          // 攻击范围
[SerializeField] protected float m_AutoAttackFrequency = 1.5f;   // 攻击间隔
[SerializeField] protected float m_AutoAttackDamageDelay = 0.5f; // 伤害延迟
[SerializeField] protected int m_AutoAttackDamage = 7;           // 伤害值
[SerializeField] protected int m_Health = 100;                   // 生命值

// 探测属性
[SerializeField] protected float m_ObjectDetectionRadius = 3f;   // 探测半径
[SerializeField] protected float m_UnitDetectionCheckRate = 0.5f; // 检测频率

// 音频
[SerializeField] protected AudioSettings m_InteractionAudioSettings; // 交互音效
[SerializeField] protected AudioSettings m_AttackAudioSettings;      // 攻击音效
[SerializeField] protected AudioSettings m_TerminationAudioSettings; // 死亡音效
```

### 关键组件引用 (Awake 中初始化)

```csharp
protected void Awake()
{
    if (TryGetComponent<AIPawn>(out var aiPawn))
    {
        m_AIPawn = aiPawn;
        m_AIPawn.OnNewPositionSelected += TurnToPosition;  // 路径拐点转向
        m_AIPawn.OnDestinationReached += OnDestinationReached;
    }
    m_TroopsAnimator = GetComponent<TroopsAnimator>();
    m_Collider = GetComponent<CapsuleCollider2D>();
    m_SpriteRenderer = GetComponent<SpriteRenderer>();
    m_OriginalMaterial = m_SpriteRenderer.material;
    m_HighlightMaterial = Resources.Load<Material>("Materials/Outline"); // 选中高亮材质
    m_CurrentHealth = m_Health;
}
```

### 核心方法详解

#### MoveTo — 移动指令

```csharp
public void MoveTo(Vector3 destination, DestinationSource source = DestinationSource.CodeTriggered)
{
    var direction = (destination - transform.position).normalized;
    m_SpriteRenderer.flipX = direction.x < 0;  // 根据方向翻转精灵
    m_AIPawn.SetDestination(destination);       // 委托给AI寻路组件
    OnSetDestination(source);                    // 触发音效等副作用
}
```

#### Select / Deselect — 选中状态

```csharp
public void Select()
{
    OnPlayInteractionSound();             // 播放交互音效
    Highlight();                          // 切换到 Outline 材质
    IsTargeted = true;
    // 同步 UI 上的姿态按钮高亮
    for (int i = 0; i < m_Actions.Length; i++)
    {
        if (m_Actions[i] is UnitStanceActionSO stanceAction
            && stanceAction.UnitStance == m_CurrentStance)
        {
            GameManager.Instance.FocusActionUI(i);
            return;
        }
    }
}

public void Deselect()
{
    UnHighlight();  // 恢复原始材质
    IsTargeted = false;
}
```

#### TakeDamage — 伤害接收

```csharp
public virtual void TakeDamage(int damage, Unit damager)
{
    if (CurrentState == UnitState.Dead) return;

    m_CurrentHealth -= damage;

    // 被攻击时自动反击
    if (!HasTarget) SetTarget(damager);

    // 显示伤害数字
    GameManager.Instance.ShowTextPopup(
        damage.ToString(), GetTopPosition(), Color.red
    );

    // 受伤闪烁效果（防重叠）
    if (m_FlashCoroutine == null)
        m_FlashCoroutine = StartCoroutine(FlashEffect(0.2f, 2, m_DamageFlashColor));

    if (m_CurrentHealth <= 0) Die();
}
```

#### TryFindClosestFoe — 周期性探测敌人

```csharp
protected virtual bool TryFindClosestFoe(out Unit foe)
{
    if (Time.time >= m_NextUnitDetectionTime)  // 按频率检测，节省性能
    {
        m_NextUnitDetectionTime = Time.time + m_UnitDetectionCheckRate;
        foe = GameManager.Instance.FindClosestUnit(
            transform.position, m_ObjectDetectionRadius, !IsPlayer
        );
        return foe != null;
    }
    else
    {
        foe = null;
        return false;
    }
}
```

#### DelayDamage — 延迟伤害协程

```csharp
protected IEnumerator DelayDamage(float delay, int damage, Unit target)
{
    yield return new WaitForSeconds(delay); // 等待动画前摇
    if (target != null)
    {
        if (target.CurrentState == UnitState.Dead)
            SetTarget(null);
        else
            target.TakeDamage(damage, this);
    }
}
```

#### FlashEffect — 受伤闪白

```csharp
protected IEnumerator FlashEffect(float duration, int flashCount, Color color)
{
    Color originalColor = m_SpriteRenderer.color;
    for (int i = 0; i < flashCount; i++)
    {
        m_SpriteRenderer.color = color;                // 变色
        yield return new WaitForSeconds(duration / 2f);
        m_SpriteRenderer.color = originalColor;        // 恢复
        yield return new WaitForSeconds(duration / 2f);
    }
    m_SpriteRenderer.color = originalColor;
    m_FlashCoroutine = null;  // 释放锁，允许下次闪烁
}
```

### Die 死亡流程

```csharp
protected virtual void Die()
{
    SetState(UnitState.Dead);
    OnPlayTerminationSound();
    if (m_AIPawn != null) StopMovement();
    RunDeadEffect();      // 子类重写：播放死亡动画 + 延迟销毁
    UnregisterUnit();     // 从 GameManager 列表移除
}
```

---

## 2. HumanoidUnit — 人形单位

**文件**: `Assets/Scripts/Units/HumanoidUnit.cs`

所有可移动人形单位的中间层，负责**速度计算**、**移动动画**、**脚步声**。

### 速度计算 (UpdateVelocity)

```csharp
protected virtual void UpdateVelocity()
{
    // 通过位置差计算速度（不受 timeScale 影响）
    m_Velocity = new Vector2(
        (transform.position.x - m_LastPosition.x),
        (transform.position.y - m_LastPosition.y)
    ) / Time.unscaledDeltaTime;

    m_LastPosition = transform.position;
    // 平滑速度值，避免动画抖动
    m_SmoothedSpeed = Mathf.Lerp(m_SmoothedSpeed, CurrentSpeed,
        Time.unscaledDeltaTime * m_SmoothFactor);

    // 非攻击状态下，根据速度自动切换 Idle/Moving
    if (CurrentState != UnitState.Attacking)
    {
        var state = m_SmoothedSpeed > 0.1f ? UnitState.Moving : UnitState.Idle;
        SetState(state);
    }

    // 被选中时播放脚步声
    if (IsTargeted && CurrentState == UnitState.Moving
        && Time.time >= m_LastFootStepTime + m_FootstepFrequency)
    {
        AudioManager.Instance.PlaySound(m_FootstepAudioSettings, transform.position);
        m_LastFootStepTime = Time.time;
    }
}
```

### 更新主循环

```csharp
protected void Update()
{
    if (CurrentState == UnitState.Dead || CurrentState == UnitState.Minig) return;
    UpdateVelocity();          // 速度与状态更新
    UpdateBehaviour();         // 子类重写：行为逻辑
    UpdateMovementAnimation(); // 同步动画参数
}
```

### 攻击动画

```csharp
protected override void PerformAttackAnimation()
{
    Vector3 direction = (Target.transform.position - transform.position).normalized;
    if (Mathf.Abs(direction.x) > Mathf.Abs(direction.y))
    {
        m_SpriteRenderer.flipX = direction.x < 0;
        m_TroopsAnimator.TriggerAttackHorizontal(); // 水平方向攻击
    }
    else
    {
        m_TroopsAnimator.TriggerAttackDirectional(direction); // 上下方向攻击
    }
}
```

### 死亡效果

```csharp
protected override void RunDeadEffect()
{
    m_TroopsAnimator.TriggerDead();
    StartCoroutine(LateObjectDestroy(1.2f)); // 1.2秒后销毁
}

private IEnumerator LateObjectDestroy(float delay)
{
    yield return new WaitForSeconds(delay);
    Destroy(gameObject);
    if (IsKingUnit) GameManager.Instance.HandleGameOver(false); // 国王死亡 = 失败
}
```

---

## 3. SoldierUnit — 近战士兵

**文件**: `Assets/Scripts/Units/SoldierUnit.cs`

### 状态机行为 (UpdateBehaviour)

```
                    ┌──────────────────────────────┐
                    │    Idle / Moving              │
                    │                              │
                    │  有目标? ──Yes── 在范围内?      │
                    │    │            │             │
                    │   No           Yes→停止→攻击   │
                    │    │            No             │
                    │    │          攻势→追击目标     │
                    │    │                          │
                    │   No + 攻势 + !撤退中          │
                    │    └──→ TryFindClosestFoe     │
                    │         └→ 找到→设为攻击目标    │
                    └──────────────────────────────┘
                    ┌──────────────────────────────┐
                    │    Attacking                  │
                    │                              │
                    │  有目标?                       │
                    │   Yes→ 在范围内?               │
                    │         Yes→ TryAttack + 停止 │
                    │         No → 防御?→ 放弃目标    │
                    │              攻势?→ 追击      │
                    │   No → 回到 Idle              │
                    └──────────────────────────────┘
```

### 姿态切换

```csharp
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
```

- **Offensive**: 主动搜索并追击范围内的敌人
- **Defensive**: 停止移动，仅在原地攻击进入范围的敌人

### 撤退机制

玩家点击地面时，如果士兵正在战斗，会自动撤退：

```csharp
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
```

---

## 4. RangerUnit — 远程士兵

**文件**: `Assets/Scripts/Units/RangerUnit.cs`

重写 `OnAttackReady` 发射弹射物而非直接延迟伤害：

```csharp
protected override void OnAttackReady(Unit target)
{
    OnPlayAttackSound();
    PerformAttackAnimation();
    StartCoroutine(ShootProjectile(0.4f, target)); // 0.4秒前摇后发射
}

private IEnumerator ShootProjectile(float delay, Unit target)
{
    yield return new WaitForSeconds(delay);
    if (CurrentState == UnitState.Dead) yield return null;
    if (target != null && target.CurrentState != UnitState.Dead)
    {
        var projectile = Instantiate(m_ProjectilePrefab, transform.position, Quaternion.identity);
        projectile.Initialize(this, target, m_AutoAttackDamage);
    }
}
```

---

## 5. WorkerUnit — 工人

**文件**: `Assets/Scripts/Units/WorkerUnit.cs`

最复杂的单位类型，管理整个资源采集链。

### 关键字段

```csharp
[SerializeField] private float m_WoodGatherTickTime = 1f;
[SerializeField] private int m_WoodPerTick = 4;
[SerializeField] private int m_WoodCapacity = 20;
[SerializeField] private int m_GoldCapacity = 10;

private Tree m_AssignedTree;              // 分配的树
private GoldMine m_AssignedMine;          // 分配的金矿
private StructureUnit m_AssignedWoodStorage; // 木材仓库
private StructureUnit m_AssignedGoldStorage; // 金矿仓库
```

### 行为状态机

```
UpdateBehaviour 每帧执行:
├── Task == Build  → CheckForConstruction() → 到达建筑附近开始建造
├── Task == Chop   → HandleChoppingTask()   → 到达树附近开始砍伐
├── Task == Mine   → HandleMinningTask()    → 到达金矿附近进入矿洞
├── Task == ReturnResource
│   ├── 持有金子 → 到达金库 → +金币 → 返回金矿
│   └── 持有木头 → 到达木库 → +木材 → 找最近的树
└── State == Chopping → StartChopping() → 累计木材直到满容量
```

### 伐木流程

```csharp
void StartChopping()
{
    m_TroopsAnimator.IsChopping(true);
    m_ChoppingTimer += Time.deltaTime;
    m_HitTreeTimer += Time.deltaTime;

    // 击打树动画
    if (m_HitTreeTimer >= m_HitTreeFrequency)
    {
        m_HitTreeTimer = 0;
        m_AssignedTree.Hit();
        AudioManager.Instance.PlaySound(m_ChopAudioSettings, transform.position);
    }

    // 采集计时
    if (m_ChoppingTimer >= m_WoodGatherTickTime)
    {
        m_WoodCollected += m_WoodPerTick;
        m_ChoppingTimer = 0;

        if (m_WoodCollected == m_WoodCapacity)  // 背包满了
        {
            m_TroopsAnimator.IsChopping(false);
            m_AssignedWoodStorage = GameManager.Instance.FindClosestWoodStorage(transform.position);
            MoveTo(m_AssignedWoodStorage.Collider.ClosestPoint(transform.position));
            SetState(UnitState.Idle);
            SetTask(UnitTask.ReturnResource);
        }
    }
}
```

### 采矿流程

```csharp
void HandleMinningTask()
{
    var distance = Vector3.Distance(m_AssignedMine.GetBottomPosition(), workerClosestPoint);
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

// 从矿洞出来时自动装满金子
public void OnLeaveMine()
{
    Show();
    m_GoldCollected = m_GoldCapacity;  // 自动装满
    SetState(UnitState.Idle);
    m_AssignedGoldStorage = GameManager.Instance.FindClosestGoldStorage(transform.position);
    MoveTo(m_AssignedGoldStorage.transform.position);
    SetTask(UnitTask.ReturnResource);
}
```

### 建造流程

```csharp
public void SendToBuild(StructureUnit structure, ...)
{
    MoveTo(structure.transform.position, destinationSource);
    SetTarget(structure);
    SetTask(UnitTask.Build);
}

void CheckForConstruction()
{
    var distance = Vector3.Distance(transform.position, Target.transform.position);
    if (distance <= m_ObjectDetectionRadius && CurrentState == UnitState.Idle)
    {
        StartBuilding(Target as StructureUnit);
    }
}

void StartBuilding(StructureUnit structure)
{
    SetState(UnitState.Building);
    m_TroopsAnimator.IsBuilding(true);
    structure.AssignWorkerToBuildProcess(this);
}
```

---

## 6. StructureUnit — 建筑

**文件**: `Assets/Scripts/Units/StructureUnit.cs`

### 建造状态管理

```csharp
public override bool IsBuilding => true;
public bool IsUnderConstuction => m_BuildingProcess != null;

void Update()
{
    if (IsUnderConstuction)
        m_BuildingProcess.Update();  // 委托给 BuildingProcess
    else
        AfterConstructionUpdate();   // 子类重写（如 Tower 自动攻击）
}

public virtual void OnConstructionFinished()
{
    m_BuildingProcess = null;
    UpdateWalkability();  // 完成后更新寻路网格
}
```

### 可行走性更新

```csharp
void UpdateWalkability()
{
    int buildingWidthInTiles = 4;
    int buildingHeightInTiles = 4;
    // 计算建筑占据的 tile 范围
    Vector3Int startPosition = new Vector3Int(
        Mathf.FloorToInt(transform.position.x - halfWidth),
        Mathf.FloorToInt(transform.position.y - halfHeight), 0
    );
    // 通知 TilemapManager 更新这些 tile 的可行走状态
    TilemapManager.Instance.UpdateNodesInArea(startPosition, buildingWidthInTiles, buildingHeightInTiles);
}
```

---

## 7. TowerUnit — 防御塔

**文件**: `Assets/Scripts/Units/TowerUnit.cs`

```csharp
protected override void AfterConstructionUpdate()
{
    if (CurrentState == UnitState.Dead) return;

    if (HasTarget)
        TryAttackCurrentTarget();
    else if (TryFindClosestFoe(out var foe))
        SetTarget(foe);
}

protected override void OnAttackReady(Unit target)
{
    OnPlayAttackSound();
    var projectile = Instantiate(m_ProjectilePrefab, transform.position, Quaternion.identity);
    projectile.Initialize(this, target, m_AutoAttackDamage);
}

// 淡出死亡效果
protected override void RunDeadEffect()
{
    StartCoroutine(FadeOut());
}
```

---

## 8. EnemyUnit — 敌方单位

**文件**: `Assets/Scripts/Units/EnemyUnit.cs`

### 攻击承诺机制

```csharp
private float m_AttackCommitmentTime = 1f;  // 攻击承诺时间
private float m_CurrentAttackCommitmentTime = 0;
```

如果目标跑出攻击范围，敌人不会立即放弃，会等待承诺时间耗尽再追击：

```csharp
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
            if (m_CurrentAttackCommitmentTime <= 0)
                SetState(UnitState.Moving);  // 承诺时间耗尽，转为追击
        }
    }
```

### 优先攻击国王

```csharp
// 没有可攻击目标时，向国王移动
else if (KingUnit != null && KingUnit.CurrentState != UnitState.Dead)
{
    var distance = Vector3.Distance(transform.position, KingUnit.transform.position);
    if (distance < m_ObjectDetectionRadius)
        SetTarget(KingUnit);
    MoveTo(KingUnit.transform.position);
}
```

---

## 9. EnemyRangerUnit — 敌方远程

**文件**: `Assets/Scripts/Units/EnemyRangerUnit.cs`

继承 `EnemyUnit`，重写攻击方式为发射弹射物，与 `RangerUnit` 类似。
