# 04 - 管理器系统

## 1. SingletonManager — 泛型单例

**文件**: `Assets/Scripts/Managers/SingletonManager.cs`

```csharp
public class SingletonManager<T> : MonoBehaviour where T : MonoBehaviour
{
    private static T instance;
    public static T Instance
    {
        get
        {
            if (instance == null)
            {
                instance = FindObjectOfType<T>();           // 场景中查找
                if (instance == null)                        // 未找到则创建
                {
                    GameObject go = new GameObject(typeof(T).Name);
                    instance = go.AddComponent<T>();
                }
            }
            return instance;
        }
    }

    protected virtual void Awake()
    {
        if (instance == null)
            instance = this as T;
        else if (instance != this)
            Destroy(gameObject);  // 重复实例自动销毁
    }
}
```

---

## 2. GameManager — 游戏管理器

**文件**: `Assets/Scripts/Managers/GameManager.cs`

核心管理类，约 700 行代码，负责游戏全部主循环逻辑。

### 序列化字段（完整）

```csharp
// UI 预制体
[SerializeField] private PointToClick m_PointToMovePrefab;     // 移动点击特效
[SerializeField] private PointToClick m_PointToBuildPrefab;    // 建造点击特效
[SerializeField] private PointToClick m_PointToAttackPrefab;   // 攻击点击特效
[SerializeField] private PointToClick m_PointToChopPrefab;     // 伐木点击特效
[SerializeField] private ActionBar m_ActionBar;                // 操作栏
[SerializeField] private ConfirmationBar m_BuildConfirmationBar; // 确认栏
[SerializeField] private TextPopupController m_TextPopupController; // 弹字
[SerializeField] private ResourceDataUI m_ResourceDataUI;      // 资源显示
[SerializeField] private GameOverLayout m_GameOverLayout;      // 结束画面

// 摄像机
[SerializeField] private float m_PanSpeed = 100;
[SerializeField] private float m_MobilePanSpeed = 10;

// 特效
[SerializeField] private ParticleSystem m_ConstructionEffectPrefab;

// 资源
[SerializeField] private Transform m_TreeContainer;             // 场景中所有树的父节点
[SerializeField] private GoldMine m_ActiveGoldMine;

// 敌人
[SerializeField] private EnemySpawner m_EnemySpawner;

// 音频
[SerializeField] private AudioSettings m_PlacementAudioSettings;
[SerializeField] private AudioSettings m_BgMusicAudioSettings;
[SerializeField] private AudioSettings m_WinAudioSettings;
[SerializeField] private AudioSettings m_LoseAudioSettings;
```

### 运行时状态

```csharp
public Unit ActiveUnit;                      // 当前选中单位
private GameState m_GameState = GameState.Playing;
private Unit m_KingUnit;                     // 国王单位引用
private Tree[] m_Trees = new Tree[0];        // 树木缓存数组
private List<Unit> m_PlayerUnits = new();    // 玩家单位列表
private List<StructureUnit> m_PlayerBuildings = new(); // 玩家建筑列表
private List<Unit> m_Enemies = new();        // 敌人列表
private CameraController m_CameraController;
private PlacementProcess m_PlacementProcess; // 建造放置流程
private int m_Gold = 0;
private int m_Wood = 0;
```

### Start 初始化

```csharp
void Start()
{
    Time.timeScale = 1;
    m_CameraController = new CameraController(m_PanSpeed, m_MobilePanSpeed);
    ClearActionBarUI();
    AddResources(500, 500);  // 初始资源
    m_EnemySpawner.Startup(); // 启动敌人波次
    AudioManager.Instance.PlayMusic(m_BgMusicAudioSettings);
    m_GameOverLayout.OnRestartClicked += RestartGame;
    m_GameOverLayout.OnQuitClicked += GoToMenu;
}
```

### Update 主循环

```csharp
void Update()
{
    if (m_GameState == GameState.Paused) return;

    // 胜利条件
    if (m_EnemySpawner.SpawnState == SpawnState.Finished && m_Enemies.Count == 0)
    {
        HandleGameOver(true);
        return;
    }

    m_CameraController.Update();

    if (m_PlacementProcess != null)
        m_PlacementProcess.Update();                    // 建造放置模式
    else if (HvoUtils.TryGetShortClickPosition(out Vector2 inputPosition))
        DetectClick(inputPosition);                     // 点击检测
}
```

### 单位注册/注销

```csharp
public void RegisterUnit(Unit unit)
{
    if (unit.IsPlayer)
    {
        if (unit.IsBuilding)
            m_PlayerBuildings.Add(unit as StructureUnit);
        else if (unit.IsKingUnit)
            m_KingUnit = unit;
        else
            m_PlayerUnits.Add(unit);
    }
    else
        m_Enemies.Add(unit);
}

public void UnregisterUnit(Unit unit)
{
    if (unit.IsPlayer)
    {
        // 清理选中的单位
        if (ActiveUnit == unit)
        {
            if (m_PlacementProcess != null) CancelBuildPlacement();
            ClearActionBarUI();
            ActiveUnit.Deselect();
            ActiveUnit = null;
        }
        unit.StopMovement();
        // 从对应列表移除...
    }
    else
        m_Enemies.Remove(unit);
}
```

### 点击检测 DetctClick 完整流程

```csharp
private void DetectClick(Vector2 inputPosition)
{
    if (HvoUtils.IsPointerOverUIElement()) return;  // 忽略 UI 点击

    Vector2 worldPoint = Camera.main.ScreenToWorldPoint(inputPosition);
    RaycastHit2D hit = Physics2D.Raycast(worldPoint, Vector2.zero);

    // 优先级 1：工人点击资源
    if (HasActiveUnit && ActiveUnit is WorkerUnit worker)
    {
        if (TryGetClickedResource(hit, out Tree tree))
        {
            worker.SendToChop(tree, DestinationSource.PlayerClick);
            DisplayClickEffect(tree.transform.position, ClickType.Chop);
            return;
        }
        else if (TryGetClickedResource(hit, out GoldMine mine))
        {
            worker.SendToMine(mine, DestinationSource.PlayerClick);
            DisplayClickEffect(mine.transform.position, ClickType.Build);
            return;
        }
    }

    // 优先级 2：点击单位
    if (HasClickedOnUnit(hit, out var unit))
    {
        if (unit.IsPlayer)
            HandleClickOnPlayerUnit(unit);
        else
            HandleClickOnEnemy(unit);
    }
    // 优先级 3：点击地面
    else
    {
        HandleClickOnGround(worldPoint);
    }
}
```

### 选中玩家单位的复杂逻辑

```csharp
private void HandleClickOnPlayerUnit(Unit unit)
{
    if (HasActiveUnit)
    {
        // 点击已选中的单位 → 取消选中
        if (HasClickedOnActiveUnit(unit))
        {
            CancelActiveUnit();
            return;
        }
        // 工人点击未完成的建筑 → 派去建造
        else if (ActiveUnit is WorkerUnit worker)
        {
            if (WorkerClickedOnUnfinishedBuild(unit))
            {
                worker.SendToBuild(unit as StructureUnit, DestinationSource.PlayerClick);
                return;
            }
            // 工人持有木头 + 点击木库 → 交还资源
            else if (worker.IsHoldingWood && WorkerClickedOnWoodStorage(unit))
            {
                HandleResourceReturn(worker, unit as StructureUnit);
                return;
            }
            // 工人持有金子 + 点击金库 → 交还资源
            else if (worker.IsHoldingGold && WorkerClickedOnGoldStorage(unit))
            {
                HandleResourceReturn(worker, unit as StructureUnit);
                return;
            }
        }
    }

    SelectNewUnit(unit);  // 默认：选中新单位
}
```

### 单位训练系统

```csharp
public void StartUnitTrainProcess(TrainUnitActionSO trainUnitAction)
{
    m_BuildConfirmationBar.Show(trainUnitAction.GoldCost, trainUnitAction.WoodCost);
    m_BuildConfirmationBar.SetupHooks(
        () => FinalizeUnitTraining(trainUnitAction),
        CancelUnitTrainingConfirmation
    );
}

private void FinalizeUnitTraining(TrainUnitActionSO trainUnitAction)
{
    if (!TryDeductResources(trainUnitAction.GoldCost, trainUnitAction.WoodCost))
    {
        Debug.Log("Not Enough Resources!");
        return;
    }

    // 围绕城堡环形查找空位生成单位
    Collider2D castleCollider = ActiveUnit.Collider;
    float spawnRadius = castleCollider.bounds.extents.x;
    int maxSpawnAttemps = 20;

    for (int i = 0; i < maxSpawnAttemps; i++)
    {
        float angle = (360f / maxSpawnAttemps) * i;
        Vector2 spawnOffset = new Vector2(
            Mathf.Cos(angle * Mathf.Deg2Rad),
            Mathf.Sin(angle * Mathf.Deg2Rad)
        ) * spawnRadius;
        Vector2 spawnPosition = (Vector2)ActiveUnit.transform.position + spawnOffset;

        // 碰撞检测确保位置未被占用
        if (!isPositionOccupied)
        {
            Instantiate(trainUnitAction.UnitPrefab, spawnPositionOnCollider, Quaternion.identity);
            return;
        }
    }
    // 20 次尝试都失败，退款
    AddResources(trainUnitAction.GoldCost, trainUnitAction.WoodCost);
}
```

### 查找最近单位/建筑

```csharp
// 通用最近单位查找
public Unit FindClosestUnit(Vector3 originPosition, float maxDistance, bool isPlayer)
{
    IEnumerable<Unit> units = isPlayer ? GetAllPlayerUnits() : m_Enemies;
    float sqrMaxDistance = maxDistance * maxDistance;
    Unit closestUnit = null;
    float closestDistanceSqr = float.MaxValue;

    foreach (Unit unit in units)
    {
        if (unit.CurrentState == UnitState.Dead) continue;
        float sqrDistance = (unit.transform.position - originPosition).sqrMagnitude;
        if (sqrDistance < sqrMaxDistance && sqrDistance < closestDistanceSqr)
        {
            closestUnit = unit;
            closestDistanceSqr = sqrDistance;
        }
    }
    return closestUnit;
}

// 最近可用树木（未被认领）
public Tree FindClosestUnclaimedTree(Vector3 originPosition) { /* 遍历 m_Trees */ }

// 最近木材仓库
public StructureUnit FindClosestWoodStorage(Vector3 originPoint) { /* 筛选 CanStoreWood */ }

// 最近金矿仓库
public StructureUnit FindClosestGoldStorage(Vector3 originPoint) { /* 筛选 CanStoreGold */ }
```

### 建造确认流程

```csharp
private void ConfirmBuildPlacement()
{
    if (!TryDeductResources(m_PlacementProcess.GoldCost, m_PlacementProcess.WoodCost))
        return;

    if (m_PlacementProcess.TryFinalizePlacement(out Vector3 buildPosition))
    {
        DisplayClickEffect(buildPosition, ClickType.Build);
        AudioManager.Instance.PlaySound(m_PlacementAudioSettings, buildPosition);
        m_BuildConfirmationBar.Hide();

        // 启动建造流程
        new BuildingProcess(
            m_PlacementProcess.BuildAction,
            buildPosition,
            (WorkerUnit)ActiveUnit,
            m_ConstructionEffectPrefab
        );

        m_PlacementProcess = null;
        m_CameraController.LockCamera = false;
    }
    else
    {
        AddResources(m_PlacementProcess.GoldCost, m_PlacementProcess.WoodCost); // 退款
    }
}
```

### 游戏结束

```csharp
public void HandleGameOver(bool isVictory)
{
    if (isVictory)
        AudioManager.Instance.PlayMusic(m_WinAudioSettings);
    else
        AudioManager.Instance.PlayMusic(m_LoseAudioSettings);

    Time.timeScale = 0;                              // 暂停游戏
    m_GameOverLayout.ShowGameOver(isVictory);         // 显示UI
    m_GameState = GameState.Paused;
}
```

---

## 3. AudioManager — 音频管理器

**文件**: `Assets/Scripts/Managers/AudioManager.cs`

### AudioSettings 配置类

```csharp
[System.Serializable]
public class AudioSettings
{
    public AudioClip[] Clips;             // 随机选择一个播放
    public float Volume = 1.0f;
    public float Pitch = 1.0f;
    public bool Loop = false;
    public float SpatialBlend = 1.0f;     // 3D 空间混合
    public float MinDistance = 1f;
    public float MaxDistance = 15f;
    public AudioPriority Priority = AudioPriority.Medium;
    public AudioRolloffMode RolloffMode = AudioRolloffMode.Linear;
}
```

### 对象池实现

```csharp
private Queue<AudioSource> m_AudioSourcePool;
private List<AudioSource> m_ActiveSources;

private void InitializeAudioPool()
{
    m_AudioSourcePool = new();
    m_ActiveSources = new();
    for (int i = 0; i < m_InitialPoolSize; i++)
        CreateAudioSourceObject();
}

private AudioSource GetAvailableAudioSource()
{
    if (m_AudioSourcePool.Count <= 0)  // 池枯竭时动态扩容
    {
        for (int i = 0; i < m_InitialPoolSize; i++)
            CreateAudioSourceObject();
    }
    AudioSource source = m_AudioSourcePool.Dequeue();
    m_ActiveSources.Add(source);
    return source;
}

// 播放完成后自动回收
private IEnumerator ReturnToPoolWhenDone(AudioSource source)
{
    yield return new WaitWhile(() => source.isPlaying);
    source.Stop();
    m_ActiveSources.Remove(source);
    m_AudioSourcePool.Enqueue(source);
}
```

---

## 4. TilemapManager — 瓦片地图管理器

**文件**: `Assets/Scripts/Managers/TilemapManager.cs`

管理多层级 Tilemap 并提供可行走/可建造判定。

### Tilemap 层级

```csharp
[SerializeField] private Tilemap m_WalkableTilemap;       // 可行走区域
[SerializeField] private Tilemap m_OverlayTilemap;         // 建造预览覆盖层
[SerializeField] private Tilemap m_UnbuildableTilemap;     // 不可建造区域
[SerializeField] private Tilemap[] m_UnreachableTilemaps;  // 不可到达区域（水等）
```

### 可行走判定

```csharp
public bool CanWalkAtTile(Vector3Int tilePosition)
{
    return m_WalkableTilemap.HasTile(tilePosition)
        && !IsInUnreachableTilemap(tilePosition)
        && !IsBlockedByBuilding(tilePosition);  // 建筑占用的物理检测
}
```

### 可建造判定

```csharp
public bool CanPlaceTile(Vector3Int tilePosition)
{
    return m_WalkableTilemap.HasTile(tilePosition)
        && !IsInUnreachableTilemap(tilePosition)
        && !IsBlockedByGameobject(tilePosition)  // 任何 Unit 层物体阻挡
        && !m_UnbuildableTilemap.HasTile(tilePosition);
}
```

### 建筑阻挡检测

```csharp
public bool IsBlockedByBuilding(Vector3Int tilePosition)
{
    Vector3 worldPosition = m_WalkableTilemap.CellToWorld(tilePosition)
        + m_WalkableTilemap.cellSize / 2;
    int unitMask = 1 << LayerMask.NameToLayer("Unit");
    Collider2D[] colliders = Physics2D.OverlapPointAll(worldPosition, unitMask);

    foreach (var collider in colliders)
    {
        if (collider.CompareTag("Building")) return true;
    }
    return false;
}
```
