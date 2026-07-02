# 07 - 资源与建造系统

## 系统组成

| 文件 | 职责 |
|------|------|
| `Tree.cs` | 可砍伐树木（认领/释放/受击动画） |
| `GoldMine.cs` | 金矿（队列管理/进出矿洞） |
| `BuildingProcess.cs` | 建造进度管理 |
| `PlacementProcess.cs` | 建造放置预览/合法性检测 |
| `WorkerUnit.cs` (资源部分) | 工人的采集/搬运逻辑 |

---

## 1. 资源采集整体流程

```
┌──────────────────────────────────────────────┐
│                 资源采集循环                    │
│                                              │
│  树木 ──砍伐──→ 工人 ──搬运──→ 木库 ──→ +木材   │
│  (无限)        (容量20)     (CanStoreWood)     │
│                                              │
│  金矿 ──进入──→ 工人 ──搬运──→ 金库 ──→ +金币   │
│  (队列2人)     (容量10)     (CanStoreGold)     │
│                                              │
│  金币+木材 ──消耗──→ 建造建筑 / 训练单位          │
└──────────────────────────────────────────────┘
```

---

## 2. Tree — 可砍伐树木

**文件**: `Assets/Scripts/Utils/Tree.cs`

```csharp
public class Tree : MonoBehaviour
{
    [SerializeField] private CapsuleCollider2D m_Collider;
    [SerializeField] private Animator m_Animator;

    private bool m_Claimed = false;  // 被认领状态（防止多个工人砍同一棵树）
    public bool Claimed => m_Claimed;

    // 尝试认领（原子操作）
    public bool TryToClaim()
    {
        if (!m_Claimed)
        {
            m_Claimed = true;
            return true;
        }
        return false;
    }

    public void Release()
    {
        m_Claimed = false;
    }

    public void Hit()
    {
        m_Animator.SetTrigger("Hit");  // 播放被砍动画
    }

    public Vector3 GetBottomPosition()
    {
        return m_Collider.bounds.min;  // 工人走到树底部
    }
}
```

认领机制：`WorkerUnit.SendToChop()` 先调用 `tree.TryToClaim()`，成功才分配。工人死亡时 `Release()`。

---

## 3. GoldMine — 金矿

**文件**: `Assets/Scripts/Utils/GoldMine.cs`

```csharp
public class GoldMine : MonoBehaviour
{
    [SerializeField] private Sprite m_ActiveSprite;   // 有工人时的外观
    [SerializeField] private Sprite m_DefaultSprite;  // 空闲外观
    [SerializeField] private float m_EnterMineFreq = 2f;     // 进入间隔
    [SerializeField] private float m_MinningDuration = 2f;   // 采矿耗时
    private int m_MaxAllowedMiners = 2;                       // 最大同时采矿数
    private Queue<WorkerUnit> m_ActiveMinersQueue = new();    // 矿工队列
    private float m_NextPossibleEnterTime;

    void Update()
    {
        m_Renderer.sprite = m_ActiveMinersQueue.Count > 0
            ? m_ActiveSprite
            : m_DefaultSprite;
    }

    public bool TryToEnterMine(WorkerUnit worker)
    {
        if (m_ActiveMinersQueue.Count < m_MaxAllowedMiners
            && Time.time >= m_NextPossibleEnterTime)
        {
            worker.OnEnterMine();  // 工人隐藏 + 开始计时
            m_ActiveMinersQueue.Enqueue(worker);
            m_NextPossibleEnterTime = Time.time + m_EnterMineFreq;
            StartCoroutine(ReleaseWorkerAfterDelay(worker, m_MinningDuration));
            return true;
        }
        return false;
    }

    IEnumerator ReleaseWorkerAfterDelay(WorkerUnit worker, float delay)
    {
        yield return new WaitForSeconds(delay);
        if (m_ActiveMinersQueue.Contains(worker))
        {
            m_ActiveMinersQueue.Dequeue();
            worker.OnLeaveMine();  // 工人出现 + 获得金子
        }
    }
}
```

金矿使用 **FIFO 队列** + **进入冷却** 控制并发。工人进入后隐藏，2 秒后带满金子自动出来。

---

## 4. BuildingProcess — 建造进度

**文件**: `Assets/Scripts/Utils/BuildingProcess.cs`

```csharp
public class BuildingProcess
{
    private BuildActionSO m_BuildAction;
    private WorkerUnit m_Worker;
    private StructureUnit m_Structure;
    private ParticleSystem m_ConstructionEffect;
    private float m_ProgressTimer;
    private bool m_IsFinished;
    private float m_BuildSoundFrequency = 0.7f;
    private float m_LastBuildSoundTime;

    private bool InProgress => HasActiveWorker
        && m_Worker.CurrentState == UnitState.Building;

    public BuildingProcess(
        BuildActionSO buildAction,
        Vector3 placementPosition,
        WorkerUnit worker,
        ParticleSystem constructionEffectPrefab
    )
    {
        m_BuildAction = buildAction;
        // 实例化建造粒子特效
        m_ConstructionEffect = Object.Instantiate(
            constructionEffectPrefab,
            placementPosition + new Vector3(0, -1f, 0),
            Quaternion.identity
        );
        // 实例化建筑（地基状态）
        m_Structure = Object.Instantiate(buildAction.StructurePrefab);
        m_Structure.Renderer.sprite = m_BuildAction.FoundationSprite;
        m_Structure.transform.position = placementPosition;
        m_Structure.RegisterProcess(this);   // 建筑绑定此流程
        worker.SendToBuild(m_Structure);     // 工人前往建造
    }

    public void Update()
    {
        if (m_IsFinished) return;

        if (InProgress)
        {
            m_ProgressTimer += Time.deltaTime;

            if (!m_ConstructionEffect.isPlaying)
                m_ConstructionEffect.Play();

            // 建造音效
            if (Time.time >= m_LastBuildSoundTime + m_BuildSoundFrequency)
            {
                m_Worker.PlayBuildSound();
                m_LastBuildSoundTime = Time.time;
            }

            // 建造完成
            if (m_ProgressTimer >= m_BuildAction.ConstructionTime)
            {
                m_IsFinished = true;
                m_Structure.Renderer.sprite = m_BuildAction.CompletionSprite;
                m_Worker.OnBuildingFinished();        // 工人恢复空闲
                m_Structure.OnConstructionFinished(); // 建筑切换状态
            }
        }
    }

    public void AddWorker(WorkerUnit worker)
    {
        if (HasActiveWorker) return;
        m_Worker = worker;
    }

    public void RemoveWorker()
    {
        if (!HasActiveWorker) return;
        m_Worker = null;
        m_ConstructionEffect.Stop();  // 工人离开，暂停建造
    }
}
```

### 建造流程时序

```
1. GameManager.ConfirmBuildPlacement()
   └── new BuildingProcess(buildAction, position, worker, effect)
       ├── 实例化建筑（显示地基 Sprite）
       ├── 实例化建造粒子效果
       └── worker.SendToBuild(structure)

2. 工人到达建筑附近
   └── StartBuilding(structure)
       └── structure.AssignWorkerToBuildProcess(this)
           └── BuildingProcess.AddWorker(worker)

3. BuildingProcess.Update() 每帧
   ├── m_ProgressTimer += Time.deltaTime
   └── m_ProgressTimer >= ConstructionTime?
       └── 完成：
           ├── 建筑 Sprite → CompletionSprite
           ├── worker.OnBuildingFinished()
           └── structure.OnConstructionFinished()
               └── UpdateWalkability() → 更新寻路网格
```

---

## 5. PlacementProcess — 建造放置

**文件**: `Assets/Scripts/Utils/PlacementProcess.cs`

### 初始化

```csharp
public PlacementProcess(BuildActionSO buildAction, TilemapManager tilemapManager)
{
    m_PlaceholderTileSprite = Resources.Load<Sprite>("Images/PlaceholderTileSprite");
    m_BuildAction = buildAction;
    m_TilemapManager = tilemapManager;
}
```

### 每帧更新

```csharp
public void Update()
{
    if (m_PlacementOutline != null)
        HighlightTiles(m_PlacementOutline.transform.position);  // 高亮占用格子

    if (HvoUtils.IsPointerOverUIElement()) return;

    if (HvoUtils.TryGetHoldPosition(out Vector3 worldPosition))
        m_PlacementOutline.transform.position = SnapToGrid(worldPosition); // 跟随鼠标
}
```

### 网格对齐

```csharp
Vector3 SnapToGrid(Vector3 worldPosition)
{
    return new Vector3(
        Mathf.FloorToInt(worldPosition.x),
        Mathf.FloorToInt(worldPosition.y),
        0
    );
}
```

### 高亮瓦片

根据 `BuildingSize` 计算所有占用的 tile，分别用蓝色（合法）和红色（不合法）高亮：

```csharp
void HighlightTiles(Vector3 outlinePosition)
{
    Vector3Int buildingSize = m_BuildAction.BuildingSize;
    Vector3 pivotPosition = outlinePosition + m_BuildAction.OriginOffset;

    ClearHighlights();
    m_HighlightPositions = new Vector3Int[buildingSize.x * buildingSize.y];

    for (int x = 0; x < buildingSize.x; x++)
    {
        for (int y = 0; y < buildingSize.y; y++)
        {
            m_HighlightPositions[x + y * buildingSize.x] = new Vector3Int(
                (int)pivotPosition.x + x,
                (int)pivotPosition.y + y,
                0
            );
        }
    }

    foreach (var tilePosition in m_HighlightPositions)
    {
        var tile = ScriptableObject.CreateInstance<Tile>();
        tile.sprite = m_PlaceholderTileSprite;
        tile.color = m_TilemapManager.CanPlaceTile(tilePosition)
            ? m_HighlightColor   // 蓝色半透明
            : m_BlockedColor;    // 红色半透明
        m_TilemapManager.SetTileOverlay(tilePosition, tile);
    }
}
```

### 合法性检测

```csharp
bool IsPlacementAreaValid()
{
    foreach (var tilePosition in m_HighlightPositions)
    {
        if (!m_TilemapManager.CanPlaceTile(tilePosition))
            return false;
    }
    return true;
}
```

---

## 6. ActionSO 行动定义

### BuildActionSO

```csharp
[CreateAssetMenu(fileName = "BuildAction", menuName = "HvO/Actions/BuildAction")]
public class BuildActionSO : ActionSO
{
    [SerializeField] private StructureUnit m_StructurePrefab;   // 建筑预制体
    [SerializeField] private float m_ConstructionTime;           // 建造时间
    [SerializeField] private Sprite m_PlacementSprite;           // 放置预览图
    [SerializeField] private Sprite m_FoundationSprite;          // 地基图
    [SerializeField] private Sprite m_CompletionSprite;          // 完成图
    [SerializeField] private Vector3Int m_BuildingSize;          // 建筑占格
    [SerializeField] private Vector3Int m_OriginOffset;          // 偏移
    [SerializeField] private int m_GoldCost, m_WoodCost;         // 消耗

    public override void Execute(GameManager manager)
        => manager.StartBuildProcess(this);
}
```

### TrainUnitActionSO

```csharp
[CreateAssetMenu(fileName = "TrainUnitAction", menuName = "HvO/Actions/TrainUnitAction")]
public class TrainUnitActionSO : ActionSO
{
    [SerializeField] private Unit m_UnitPrefab;
    [SerializeField] private int m_GoldCost, m_WoodCost;

    public override void Execute(GameManager manager)
        => manager.StartUnitTrainProcess(this);
}
```

### UnitStanceActionSO

```csharp
[CreateAssetMenu(fileName = "StanceAction", menuName = "HvO/Actions/UnitStanceAction")]
public class UnitStanceActionSO : ActionSO
{
    [SerializeField] private UnitStance m_UnitStance;

    public override void Execute(GameManager manager)
    {
        if (manager.ActiveUnit != null)
            manager.ActiveUnit.SetStance(this);
    }
}
```

所有 Action 都是 `ScriptableObject`，可以在 Unity Editor 中可视化管理，无需写代码即可配置新建筑、新单位。
