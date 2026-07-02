using UnityEngine;

/// <summary>
/// 建筑单位基类，继承自 Unit。
/// 代表游戏中所有可建造的结构（城堡、箭塔、仓库等）。
/// 管理建造流程（BuildingProcess 绑定）、建造完成后的可行走性更新。
/// </summary>
public class StructureUnit : Unit
{
    /// <summary>是否可作为木材存储点（工人砍伐后搬运至此）</summary>
    [SerializeField] private bool m_CanStoreWood = false;
    /// <summary>是否可作为金币存储点</summary>
    [SerializeField] private bool m_CanStoreGold = false;
    /// <summary>当前关联的建造流程（仅在建造进行中时为非 null）</summary>
    private BuildingProcess m_BuildingProcess;

    public override bool IsBuilding => true;
    /// <summary>是否处于建造中</summary>
    public bool IsUnderConstruction => m_BuildingProcess != null;
    public bool CanStoreGold => m_CanStoreGold;
    public bool CanStoreWood => m_CanStoreWood;

    /// <summary>
    /// 每帧更新：建造中委托给 BuildingProcess；完成后交由子类 AfterConstructionUpdate。
    /// </summary>
    private void Update()
    {
        if (IsUnderConstruction)
            m_BuildingProcess.Update();
        else
            AfterConstructionUpdate();
    }

    /// <summary>销毁时更新寻路网格（恢复可行走性）</summary>
    private void OnDestroy()
    {
        if (gameObject.scene.isLoaded)
        {
            UpdateWalkability();
        }
    }

    /// <summary>
    /// 建造完成回调：清除 BuildingProcess 引用 + 更新网格可行走性。
    /// </summary>
    public virtual void OnConstructionFinished()
    {
        m_BuildingProcess = null;
        UpdateWalkability();
    }

    /// <summary>绑定建造流程（由 BuildingProcess 构造时调用）</summary>
    public void RegisterProcess(BuildingProcess process) => m_BuildingProcess = process;

    /// <summary>分配工人参与建造</summary>
    public void AssignWorkerToBuildProcess(WorkerUnit worker) => m_BuildingProcess?.AddWorker(worker);

    /// <summary>取消工人建造关联</summary>
    public void UnassignWorkerFromBuildProcess() => m_BuildingProcess?.RemoveWorker();

    /// <summary>建造完成后每帧的更新逻辑（子类重写，如 TowerUnit 自动攻击）</summary>
    protected virtual void AfterConstructionUpdate() { }

    /// <summary>
    /// 更新建造完成后建筑占据区域的寻路网格可行走状态。
    /// 默认建筑占地 4×4 瓦片。
    /// </summary>
    private void UpdateWalkability()
    {
        int buildingWidthInTiles = 4;
        int buildingHeightInTiles = 4;

        float halfWidth = buildingWidthInTiles / 2f;
        float halfHeight = buildingHeightInTiles / 2f;

        Vector3Int startPosition = new Vector3Int(
            Mathf.FloorToInt(transform.position.x - halfWidth),
            Mathf.FloorToInt(transform.position.y - halfHeight),
            0
        );

        TilemapManager.Instance.UpdateNodesInArea(startPosition, buildingWidthInTiles, buildingHeightInTiles);
    }
}
