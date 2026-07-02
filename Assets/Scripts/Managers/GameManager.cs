using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using System.Linq;

/// <summary>点击类型枚举，区分玩家在游戏世界中的四种操作意图</summary>
public enum ClickType
{
    Move, Attack, Build, Chop
}

/// <summary>游戏全局状态枚举</summary>
public enum GameState
{
    Playing, Paused
}

/// <summary>
/// 游戏核心管理器，作为整个游戏的中枢协调所有子系统。
/// 职责包括：单位注册管理、资源管理、点击检测与分发、建造流程、
/// 单位训练、敌人波次触发、游戏结束判定等。
/// 通过单例模式全局访问。
/// </summary>
public class GameManager : SingletonManager<GameManager>
{
    [Header("UI")]
    [SerializeField] private PointToClick m_PointToMovePrefab;
    [SerializeField] private PointToClick m_PointToBuildPrefab;
    [SerializeField] private PointToClick m_PointToAttackPrefab;
    [SerializeField] private PointToClick m_PointToChopPrefab;
    [SerializeField] private ActionBar m_ActionBar;
    [SerializeField] private ContirmationBar m_BuildConfirmationBar;
    [SerializeField] private TextPopupController m_TextPopupController;
    [SerializeField] private ResourceDataUI m_ResourceDataUI;
    [SerializeField] private GameOverLayout m_GameOverLayout;

    [Header("Camera Settings")]
    [SerializeField] private float m_PanSpeed = 100;
    [SerializeField] private float m_MobilePanSpeed = 10;

    [Header("VFX")]
    [SerializeField] private ParticleSystem m_ConstructionEffectPrefab;

    [Header("Resources")]
    [SerializeField] private Transform m_TreeContainer;
    [SerializeField] private GoldMine m_ActiveGoldMine;

    [Header("Spawning")]
    [SerializeField] private EnemySpawner m_EnemySpawner;

    [Header("Audio")]
    [SerializeField] private AudioSettings m_PlacementAudioSettings;
    [SerializeField] private AudioSettings m_BgMusicAudioSettings;
    [SerializeField] private AudioSettings m_WinAudioSettings;
    [SerializeField] private AudioSettings m_LoseAudioSettings;

    /// <summary>当前选中的玩家单位（有 UI ActionBar 的单位）</summary>
    public Unit ActiveUnit;

    /// <summary>当前游戏运行状态</summary>
    private GameState m_GameState = GameState.Playing;
    /// <summary>玩家的国王单位（失败条件关键单位）</summary>
    private Unit m_KingUnit;
    /// <summary>场景中所有树木的缓存数组（延迟初始化）</summary>
    private Tree[] m_Trees = new Tree[0];
    /// <summary>所有玩家非建筑单位列表</summary>
    private List<Unit> m_PlayerUnits = new();
    /// <summary>所有玩家建筑单位列表</summary>
    private List<StructureUnit> m_PlayerBuildings = new();
    /// <summary>所有敌方单位列表</summary>
    private List<Unit> m_Enemies = new();
    /// <summary>摄像头控制器实例</summary>
    private CameraController m_CameraController;
    /// <summary>当前活跃的建造放置流程（非 null 表示正在放置建筑）</summary>
    private PlacementProcess m_PlacementProcess;
    /// <summary>当前金币数量</summary>
    private int m_Gold = 0;
    /// <summary>当前木材数量</summary>
    private int m_Wood = 0;

    public int Gold => m_Gold;
    public int Wood => m_Wood;
    public GoldMine ActiveGoldMine => m_ActiveGoldMine;
    public bool HasActiveUnit => ActiveUnit != null;
    public Unit KingUnit => m_KingUnit;

    protected override void OnDestroy()
    {
        m_GameOverLayout.OnRestartClicked -= RestartGame;
        m_GameOverLayout.OnQuitClicked -= GoToMenu;
    }

    private void Start()
    {
        Time.timeScale = 1;
        m_CameraController = new CameraController(m_PanSpeed, m_MobilePanSpeed);
        ClearActionBarUI();
        AddResources(500, 500);

        m_EnemySpawner.Startup();
        AudioManager.Instance.PlayMusic(m_BgMusicAudioSettings);

        m_GameOverLayout.OnRestartClicked += RestartGame;
        m_GameOverLayout.OnQuitClicked += GoToMenu;

    }

    /// <summary>
    /// 每帧主循环：
    /// 1. 检查游戏结束条件（敌人波次结束且无敌方单位存活）
    /// 2. 更新摄像头
    /// 3. 处理建造放置流程或玩家点击输入
    /// </summary>
    void Update()
    {
        if (m_GameState == GameState.Paused) return;

        if (m_EnemySpawner.SpawnState == SpawnState.Finished && m_Enemies.Count == 0)
        {
            HandleGameOver(true);
            return;
        }

        m_CameraController.Update();

        if (m_PlacementProcess != null)
        {
            m_PlacementProcess.Update();
        }
        else if (HvoUtils.TryGetShortClickPosition(out Vector2 inputPosition))
        {
            DetectClick(inputPosition);
        }
    }

    /// <summary>
    /// 注册单位到对应的管理列表中。
    /// 根据 IsPlayer、IsBuilding、IsKingUnit 分流到不同列表。
    /// </summary>
    public void RegisterUnit(Unit unit)
    {
        if (unit.IsPlayer)
        {
            if (unit.IsBuilding)
            {
                m_PlayerBuildings.Add(unit as StructureUnit);
            }
            else if (unit.IsKingUnit)
            {
                m_KingUnit = unit;
            }
            else
            {
                m_PlayerUnits.Add(unit);
            }
        }
        else
        {
            m_Enemies.Add(unit);
        }
    }

    /// <summary>
    /// 从管理列表中注销单位。
    /// 若该单位是当前选中单位，则先取消选中并清理 UI。
    /// </summary>
    public void UnregisterUnit(Unit unit)
    {
        if (unit.IsPlayer)
        {
            if (ActiveUnit == unit)
            {
                if (m_PlacementProcess != null)
                {
                    CancelBuildPlacement();
                }

                ClearActionBarUI();
                ActiveUnit.Deselect();
                ActiveUnit = null;
            }

            unit.StopMovement();

            if (unit.IsBuilding)
            {
                m_PlayerBuildings.Remove(unit as StructureUnit);
            }
            else if (unit.IsKingUnit)
            {
                m_KingUnit = null;
            }
            else
            {
                m_PlayerUnits.Remove(unit);
            }
        }
        else
        {
            m_Enemies.Remove(unit);
        }
    }

    /// <summary>
    /// 增加资源并刷新 UI 显示。
    /// 传入负值即可实现扣除。
    /// </summary>
    public void AddResources(int gold, int wood)
    {
        m_Gold += gold;
        m_Wood += wood;

        m_ResourceDataUI.UpdateResourceDisplay(m_Gold, m_Wood);
    }

    /// <summary>在指定位置弹出文字提示（如 "+10" 资源获取提示）</summary>
    public void ShowTextPopup(string text, Vector3 position, Color color)
    {
        m_TextPopupController.Spawn(text, position, color);
    }

    /// <summary>
    /// 寻找离指定位置最近的未被认领的树木。
    /// 首次调用时延迟初始化树木缓存数组。
    /// </summary>
    public Tree FindClosestUnclaimedTree(Vector3 originPosition)
    {
        Tree closestTree = null;
        float closestDistanceSqr = float.MaxValue;

        if (m_Trees.Length == 0)
        {
            m_Trees = new Tree[m_TreeContainer.childCount];

            for (int i = 0; i < m_TreeContainer.childCount; i++)
            {
                m_Trees[i] = m_TreeContainer.GetChild(i).GetComponent<Tree>();
            }
        }

        foreach (var tree in m_Trees)
        {
            if (tree.Claimed) continue;

            float sqrDistance = (tree.transform.position - originPosition).sqrMagnitude;

            if (sqrDistance < closestDistanceSqr)
            {
                closestDistanceSqr = sqrDistance;
                closestTree = tree;
            }
        }

        return closestTree;
    }

    /// <summary>获取所有玩家拥有的单位（包括建筑）</summary>
    IEnumerable<Unit> GetAllPlayerUnits()
    {
        return m_PlayerUnits.Concat(m_PlayerBuildings);
    }

    /// <summary>
    /// 在指定范围内寻找最近的友方或敌方单位。
    /// 使用平方距离比较避免开根号运算。
    /// </summary>
    /// <param name="originPosition">搜索原点</param>
    /// <param name="maxDistance">最大搜索距离</param>
    /// <param name="isPlayer">true=搜索玩家单位，false=搜索敌方单位</param>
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

    /// <summary>
    /// 寻找距离指定点最近的木材存储建筑
    /// </summary>
    public StructureUnit FindClosestWoodStorage(Vector3 originPoint)
    {
        float closestDistacenSqr = float.MaxValue;
        StructureUnit closestUnit = null;

        foreach (StructureUnit unit in m_PlayerBuildings)
        {
            if (unit.CurrentState == UnitState.Dead || !unit.CanStoreWood) continue;

            float sqrDistance = (unit.transform.position - originPoint).sqrMagnitude;
            if (sqrDistance < closestDistacenSqr)
            {
                closestUnit = unit;
                closestDistacenSqr = sqrDistance;
            }
        }

        return closestUnit;
    }

    /// <summary>
    /// 寻找距离指定点最近的金币存储建筑
    /// </summary>
    public StructureUnit FindClosestGoldStorage(Vector3 originPoint)
    {
        float closestDistacenSqr = float.MaxValue;
        StructureUnit closestUnit = null;

        foreach (StructureUnit unit in m_PlayerBuildings)
        {
            if (unit.CurrentState == UnitState.Dead || !unit.CanStoreGold) continue;

            float sqrDistance = (unit.transform.position - originPoint).sqrMagnitude;
            if (sqrDistance < closestDistacenSqr)
            {
                closestUnit = unit;
                closestDistacenSqr = sqrDistance;
            }
        }

        return closestUnit;
    }

    /// <summary>
    /// 获取友方/敌方的单位列表引用
    /// </summary>
    public List<Unit> GetFriendlyUnits(bool isPlayer)
    {
        return isPlayer ? m_PlayerUnits : m_Enemies;
    }

    /// <summary>
    /// 启动建筑放置流程：创建 PlacementProcess 实例、
    /// 显示放置预览轮廓、弹出确认栏、锁定摄像头。
    /// </summary>
    public void StartBuildProcess(BuildActionSO buildAction)
    {
        if (m_PlacementProcess != null) return;
        var tilemapManager = TilemapManager.Instance;
        m_PlacementProcess = new PlacementProcess(
            buildAction,
            tilemapManager
        );
        m_PlacementProcess.ShowPlacementOutline();
        m_BuildConfirmationBar.Show(buildAction.GoldCost, buildAction.WoodCost);
        m_BuildConfirmationBar.SetupHooks(ConfirmBuildPlacement, CancelBuildPlacement);
        m_CameraController.LockCamera = true;
    }

    /// <summary>
    /// 启动单位训练确认流程：弹出确认栏，显示消耗。
    /// 确认后由 FinalizeUnitTraining 执行实际训练。
    /// </summary>
    public void StartUnitTrainProcess(TrainUnitActionSO trainUnitAction)
    {
        m_BuildConfirmationBar.Show(
            trainUnitAction.GoldCost,
            trainUnitAction.WoodCost
        );

        m_BuildConfirmationBar.SetupHooks(
            () => FinalizeUnitTraining(trainUnitAction),
            CancelUnitTrainingConfirmation
        );
    }

    /// <summary>
    /// 完成单位训练：扣除资源后在城堡周围寻找空闲位置生成单位。
    /// 若所有候选位置均被占用则退还资源。
    /// </summary>
    private void FinalizeUnitTraining(TrainUnitActionSO trainUnitAction)
    {
        AudioManager.Instance.PlayBtnClick();

        if (!TryDeductResources(trainUnitAction.GoldCost, trainUnitAction.WoodCost))
        {
            Debug.Log("Not Enough Resources!");
            return;
        }

        Collider2D castleCollider = ActiveUnit.Collider;
        float spawnRadius = castleCollider.bounds.extents.x;
        int maxSpawnAttemps = 20;

        // 在城堡周围均匀分布 20 个候选点，找到第一个无碰撞的空位
        for (int i = 0; i < maxSpawnAttemps; i++)
        {
            float angle = (360f / maxSpawnAttemps) * i;
            Vector2 spawnOffset = new Vector2(
                Mathf.Cos(angle * Mathf.Deg2Rad), Mathf.Sin(angle * Mathf.Deg2Rad)) * spawnRadius;
            Vector2 spawnPosition = (Vector2)ActiveUnit.transform.position + spawnOffset;

            var spawnPositionOnCollider = castleCollider.ClosestPoint(spawnPosition);
            var opositeDirection = (spawnPositionOnCollider - (Vector2)castleCollider.transform.position).normalized;
            spawnPositionOnCollider += opositeDirection * 0.3f;

            var unitLayerMask = LayerMask.GetMask("Unit");
            var hits = Physics2D.OverlapCircleAll(spawnPositionOnCollider, 0.5f, unitLayerMask);
            bool isPositionOccupied = false;

            foreach (var hit in hits)
            {
                if (hit != castleCollider)
                {
                    isPositionOccupied = true;
                    break;
                }
            }

            if (!isPositionOccupied)
            {
                Instantiate(trainUnitAction.UnitPrefab, spawnPositionOnCollider, Quaternion.identity);
                m_BuildConfirmationBar.UpdateRequirementsUI(trainUnitAction.GoldCost, trainUnitAction.WoodCost);
                return;
            }
        }

        AddResources(trainUnitAction.GoldCost, trainUnitAction.WoodCost);
    }

    /// <summary>
    /// 取消单位训练：播放取消音效并隐藏确认栏
    /// </summary>
    private void CancelUnitTrainingConfirmation()
    {
        AudioManager.Instance.PlayBtnClick();
        m_BuildConfirmationBar.Hide();
    }

    /// <summary>
    /// 检测玩家点击并分发到对应处理逻辑。
    /// 优先级：工人特殊操作（砍树/采矿） > 点击单位（选中/攻击） > 点击地面（移动）。
    /// </summary>
    private void DetectClick(Vector2 inputPosition)
    {
        if (HvoUtils.IsPointerOverUIElement())
        {
            return;
        }

        Vector2 worldPoint = Camera.main.ScreenToWorldPoint(inputPosition);
        RaycastHit2D hit = Physics2D.Raycast(worldPoint, Vector2.zero);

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

        if (HasClickedOnUnit(hit, out var unit))
        {
            if (unit.IsPlayer)
            {
                HandleClickOnPlayerUnit(unit);
            }
            else
            {
                HandleClickOnEnemy(unit);
            }
        }
        else
        {
            HandleClickOnGround(worldPoint);
        }
    }

    /// <summary>
    /// 取消当前选中单位的选中状态并清理 UI
    /// </summary>
    public void CancelActiveUnit()
    {
        ActiveUnit.Deselect();
        ActiveUnit = null;

        ClearActionBarUI();
    }

    /// <summary>
    /// 聚焦 ActionBar 中的第 idx 个按钮（键盘快捷键触发）
    /// </summary>
    public void FocusActionUI(int idx)
    {
        m_ActionBar.FocusAction(idx);
    }

    /// <summary>
    /// 尝试从 RaycastHit2D 中获取指定类型的资源组件。
    /// 泛型约束为 MonoBehaviour，适用于 Tree、GoldMine 等。
    /// </summary>
    private bool TryGetClickedResource<T>(RaycastHit2D hit, out T resource) where T : MonoBehaviour
    {
        resource = null;
        if (hit.collider == null) return false;
        return hit.collider.TryGetComponent(out resource);
    }

    /// <summary>检测点击是否命中了一个 Unit 组件</summary>
    private bool HasClickedOnUnit(RaycastHit2D hit, out Unit unit)
    {
        if (hit.collider != null && hit.collider.TryGetComponent<Unit>(out var clickedUnit))
        {
            unit = clickedUnit;
            return true;
        }

        unit = null;
        return false;
    }

    /// <summary>
    /// 处理点击地面的逻辑：若当前选中的是人形单位（非采矿中），
    /// 则命令其移动到点击位置。
    /// </summary>
    private void HandleClickOnGround(Vector2 worldPoint)
    {
        if (HasActiveUnit && IsHumanoid(ActiveUnit))
        {
            if (ActiveUnit.CurrentState == UnitState.Minig) return;

            DisplayClickEffect(worldPoint, ClickType.Move);
            ActiveUnit.MoveTo(worldPoint, DestinationSource.PlayerClick);
        }
    }

    /// <summary>
    /// 处理点击玩家单位的逻辑（优先级从高到低）：
    /// 1. 点击自己 → 取消选中
    /// 2. 工人点击未完成的建筑 → 派遣建造
    /// 3. 工人持有资源点击对应仓库 → 搬运返回
    /// 4. 其他情况 → 选中新单位
    /// </summary>
    private void HandleClickOnPlayerUnit(Unit unit)
    {
        if (HasActiveUnit)
        {
            if (HasClickedOnActiveUnit(unit))
            {
                CancelActiveUnit();
                return;
            }
            else if (ActiveUnit is WorkerUnit worker)
            {
                if (WorkerClickedOnUnfinishedBuild(unit))
                {
                    DisplayClickEffect(unit.transform.position, ClickType.Build);
                    worker.SendToBuild(unit as StructureUnit, DestinationSource.PlayerClick);
                    return;
                }
                else if (worker.IsHoldingWood && WorkerClickedOnWoodStorage(unit))
                {
                    HandleResourceReturn(worker, unit as StructureUnit);
                    return;
                }
                else if (worker.IsHoldingGold && WorkerClickedOnGoldStorage(unit))
                {
                    HandleResourceReturn(worker, unit as StructureUnit);
                    return;
                }
            }
        }

        SelectNewUnit(unit);
    }

    /// <summary>
    /// 处理工人将资源上交至仓库的逻辑。
    /// 根据持有资源类型自动设置对应的存储目标。
    /// </summary>
    private void HandleResourceReturn(WorkerUnit worker, StructureUnit structure)
    {
        var closestPoint = structure.Collider.ClosestPoint(worker.transform.position);
        worker.MoveTo(closestPoint, DestinationSource.PlayerClick);
        worker.SetTask(UnitTask.ReturnResource);

        if (worker.IsHoldingGold && structure.CanStoreGold)
        {
            worker.SetGoldStorage(structure);
        }
        else if (worker.IsHoldingWood && structure.CanStoreWood)
        {
            worker.SetWoodStorage(structure);
        }

        DisplayClickEffect(structure.transform.position, ClickType.Build);
    }

    /// <summary>判断被点击的单位是否为可存储木材的建筑</summary>
    private bool WorkerClickedOnWoodStorage(Unit clickedUnit)
    {
        return
            (clickedUnit is StructureUnit structure)
            && structure.CanStoreWood;
    }

    /// <summary>判断被点击的单位是否为可存储金币的建筑</summary>
    private bool WorkerClickedOnGoldStorage(Unit clickedUnit)
    {
        return
            (clickedUnit is StructureUnit structure)
            && structure.CanStoreGold;
    }

    /// <summary>处理点击敌方单位：命令当前选中单位攻击目标</summary>
    private void HandleClickOnEnemy(Unit enemyUnit)
    {
        if (HasActiveUnit)
        {
            ActiveUnit.SetTarget(enemyUnit, DestinationSource.PlayerClick);
            ActiveUnit.SetTask(UnitTask.Attack);
            DisplayClickEffect(enemyUnit.GetTopPosition(), ClickType.Attack);
        }
    }

    /// <summary>判断被点击的单位是否为未完成的建筑</summary>
    private bool WorkerClickedOnUnfinishedBuild(Unit clickedUnit)
    {
        return
            clickedUnit is StructureUnit structure &&
            structure.IsUnderConstruction;
    }

    /// <summary>
    /// 选中新单位：先取消旧单位的选中状态，
    /// 然后显示新单位的 ActionBar 并调用 Select()。
    /// </summary>
    private void SelectNewUnit(Unit unit)
    {
        if (unit.CurrentState == UnitState.Dead) return;

        if (HasActiveUnit)
        {
            ActiveUnit.Deselect();
        }

        ShowUnitActions(unit);
        ActiveUnit = unit;
        ActiveUnit.Select();
    }

    private bool HasClickedOnActiveUnit(Unit clickedUnit)
    {
        return clickedUnit == ActiveUnit;
    }

    private bool IsHumanoid(Unit unit)
    {
        return unit is HumanoidUnit;
    }

    /// <summary>
    /// 在指定世界坐标显示点击反馈特效。
    /// 根据点击类型实例化不同的预制体（移动/建造/攻击/砍伐）。
    /// </summary>
    private void DisplayClickEffect(Vector2 worldPoint, ClickType clickType)
    {
        if (clickType == ClickType.Move)
        {
            Instantiate(m_PointToMovePrefab, (Vector3)worldPoint, Quaternion.identity);
        }
        else if (clickType == ClickType.Build)
        {
            Instantiate(m_PointToBuildPrefab, (Vector3)worldPoint, Quaternion.identity);
        }
        else if (clickType == ClickType.Attack)
        {
            Instantiate(m_PointToAttackPrefab, (Vector3)worldPoint, Quaternion.identity);
        }
        else if (clickType == ClickType.Chop)
        {
            Instantiate(m_PointToChopPrefab, (Vector3)worldPoint, Quaternion.identity);
        }
    }

    /// <summary>
    /// 显示单位可执行操作的 ActionBar UI。
    /// 遍历单位的 Actions 数组，为每个 Action 注册图标与回调。
    /// </summary>
    private void ShowUnitActions(Unit unit)
    {
        ClearActionBarUI();

        if (unit.Actions.Length == 0)
        {
            return;
        }

        m_ActionBar.Show();

        foreach (var action in unit.Actions)
        {
            m_ActionBar.RegisterAction(
                action.Icon,
                () => {
                    AudioManager.Instance.PlayBtnClick();
                    action.Execute(this);
                }
            );
        }
    }

    /// <summary>清理 ActionBar UI：隐藏确认栏并清空所有操作按钮</summary>
    private void ClearActionBarUI()
    {
        if (m_BuildConfirmationBar.enabled)
        {
            m_BuildConfirmationBar.Hide();
        }

        m_ActionBar.ClearActions();
        m_ActionBar.Hide();
    }

    /// <summary>
    /// 确认建造放置：扣除资源后调用 PlacementProcess 完成建造。
    /// 成功后创建 BuildingProcess 使工人开始施工。
    /// </summary>
    private void ConfirmBuildPlacement()
    {
        if (((WorkerUnit)ActiveUnit).CurrentState == UnitState.Minig)
        {
            Debug.Log("Worker is minning!");
            return;
        }

        if (!TryDeductResources(m_PlacementProcess.GoldCost, m_PlacementProcess.WoodCost))
        {
            Debug.Log("Not Enough Resources!");
            return;
        }

        if (m_PlacementProcess.TryFinalizePlacement(out Vector3 buildPosition))
        {
            DisplayClickEffect(buildPosition, ClickType.Build);
            AudioManager.Instance.PlaySound(m_PlacementAudioSettings, buildPosition);
            m_BuildConfirmationBar.Hide();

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
            AddResources(m_PlacementProcess.GoldCost, m_PlacementProcess.WoodCost);
        }
    }

    /// <summary>取消建造放置：清理放置预览、恢复摄像头、关闭确认栏</summary>
    private void CancelBuildPlacement()
    {
        AudioManager.Instance.PlayBtnClick();
        m_BuildConfirmationBar.Hide();
        m_PlacementProcess.Cleanup();
        m_PlacementProcess = null;
        m_CameraController.LockCamera = false;
    }

    /// <summary>
    /// 尝试扣除资源。只有当前资源 ≥ 消耗时才执行扣除并返回 true。
    /// </summary>
    /// <returns>扣除是否成功</returns>
    private bool TryDeductResources(int goldCost, int woodCost)
    {
        if (m_Gold >= goldCost && m_Wood >= woodCost)
        {
            AddResources(-goldCost, -woodCost);
            return true;
        }

        return false;
    }

    /// <summary>
    /// 处理游戏结束：播放胜/败音乐、暂停时间、显示结算画面。
    /// </summary>
    /// <param name="isVictory">true=胜利（敌方波次全部清除）</param>
    public void HandleGameOver(bool isVictory)
    {
        if (isVictory)
        {
            AudioManager.Instance.PlayMusic(m_WinAudioSettings);
        }
        else
        {
            AudioManager.Instance.PlayMusic(m_LoseAudioSettings);
        }

        Time.timeScale = 0;
        m_GameOverLayout.ShowGameOver(isVictory);
        m_GameState = GameState.Paused;
    }

    /// <summary>
    /// 重新开始游戏：销毁所有单位并重新加载当前场景。
    /// 先清理列表避免 foreach 遍历时修改集合。
    /// </summary>
    private void RestartGame()
    {
        foreach (var unit in m_PlayerUnits)
        {
            Destroy(unit.gameObject);
        }

        foreach (var enemy in m_Enemies)
        {
            Destroy(enemy.gameObject);
        }

        foreach (var structure in m_PlayerBuildings)
        {
            Destroy(structure.gameObject);
        }

        m_PlayerUnits.Clear();
        m_Enemies.Clear();
        m_PlayerBuildings.Clear();

        SceneManager.LoadScene(SceneManager.GetActiveScene().name);
    }

    /// <summary>返回主菜单场景</summary>
    private void GoToMenu()
    {
        SceneManager.LoadScene("MenuScene");
    }
}
