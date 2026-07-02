using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Tilemaps;

/// <summary>
/// 瓦片地图管理器，封装所有 Tilemap 操作与寻路接口。
/// 管理可行走区域、不可建造区域、不可通行区域的 Tilemap 引用，
/// 并提供寻路查询、节点可行性判断、Tile 覆盖层等核心功能。
/// </summary>
public class TilemapManager : SingletonManager<TilemapManager>
{
    /// <summary>可行走区域的 Tilemap（同时也是寻路网格）</summary>
    [SerializeField] private Tilemap m_WalkableTilemap;
    /// <summary>覆盖层 Tilemap（用于高亮、预览等视觉效果）</summary>
    [SerializeField] private Tilemap m_OverlayTilemap;
    /// <summary>不可建造区域的 Tilemap</summary>
    [SerializeField] private Tilemap m_UnbuildableTilemap;
    /// <summary>不可通行区域的 Tilemap 数组（水域、悬崖等多层阻挡）</summary>
    [SerializeField] private Tilemap[] m_UnreachableTilemaps;

    /// <summary>寻路底层使用的 Tilemap（即可行走图）</summary>
    public Tilemap PathfindingTilemap => m_WalkableTilemap;

    /// <summary>A* 寻路引擎实例</summary>
    private Pathfinding m_Pathfinding;

    private void Start()
    {
        m_Pathfinding = new Pathfinding(
            this
        );
    }

    /// <summary>
    /// 查找从起点到终点的最短路径。
    /// </summary>
    /// <returns>路径的世界坐标点列表，若不可达则返回空列表</returns>
    public List<Vector3> FindPath(Vector3 startPosition, Vector3 endPosition)
    {
        return m_Pathfinding.FindPath(startPosition, endPosition);
    }

    /// <summary>根据世界坐标查找对应的寻路节点</summary>
    public Node FindNode(Vector3 position)
    {
        return m_Pathfinding.FindNode(position);
    }

    /// <summary>
    /// 更新指定矩形区域内所有节点的可行走状态。
    /// 通常在建筑建造/拆除后调用，重新计算该区域的碰撞检测。
    /// </summary>
    /// <param name="startPosition">区域左下角的瓦片坐标</param>
    /// <param name="width">区域宽度（瓦片数）</param>
    /// <param name="height">区域高度（瓦片数）</param>
    public void UpdateNodesInArea(Vector3Int startPosition, int width, int height)
    {
        if (m_Pathfinding == null)
        {
            Debug.LogWarning("TilemapManager: Pathfinding not initialized, skipping UpdateNodesInArea.");
            return;
        }
        m_Pathfinding.UpdateNodesInArea(startPosition, width, height);
    }

    /// <summary>
    /// 判断指定瓦片坐标是否可被单位行走。
    /// 需满足三个条件：在可行走 Tilemap 中有 Tile、
    /// 不在不可通行区域、未被建筑阻挡。
    /// </summary>
    public bool CanWalkAtTile(Vector3Int tilePosition)
    {

        return
            m_WalkableTilemap.HasTile(tilePosition) &&
            !IsInUnreachableTilemap(tilePosition) &&
            !IsBlockedByBuilding(tilePosition);
    }

    /// <summary>
    /// 判断指定瓦片坐标是否可放置建筑。
    /// 需满足四个条件：可行走、非不可通行、无物体阻挡、非不可建造区域。
    /// </summary>
    public bool CanPlaceTile(Vector3Int tilePosition)
    {
        return
            m_WalkableTilemap.HasTile(tilePosition) &&
            !IsInUnreachableTilemap(tilePosition) &&
            !IsBlockedByGameobject(tilePosition) &&
            !m_UnbuildableTilemap.HasTile(tilePosition);
    }

    /// <summary>
    /// 检查瓦片坐标是否落于任何不可通行 Tilemap 中。
    /// 遍历所有配置的不可通行层。
    /// </summary>
    public bool IsInUnreachableTilemap(Vector3Int tilePosition)
    {
        foreach (var tilemap in m_UnreachableTilemaps)
        {
            if (tilemap.HasTile(tilePosition)) return true;
        }

        return false;
    }

    /// <summary>
    /// 检测瓦片坐标是否被建筑阻挡。
    /// 使用 OverlapPoint 检测该瓦片中心点是否有 Tag 为 "Building" 的碰撞体。
    /// </summary>
    public bool IsBlockedByBuilding(Vector3Int tilePosition)
    {
        Vector3 worldPosition = m_WalkableTilemap.CellToWorld(tilePosition) + m_WalkableTilemap.cellSize / 2;
        int unitMask = 1 << LayerMask.NameToLayer("Unit");
        Collider2D[] colliders = Physics2D.OverlapPointAll(worldPosition, unitMask);

        foreach (var collider in colliders)
        {
            if (collider.CompareTag("Building")) return true;
        }

        return false;
    }

    /// <summary>
    /// 检测瓦片坐标是否被任何游戏物体阻挡。
    /// 使用 OverlapBox 检测该瓦片区域内的 Unit 层碰撞体。
    /// </summary>
    public bool IsBlockedByGameobject(Vector3Int tilePosition)
    {
        Vector3 tileSize = m_WalkableTilemap.cellSize;
        int unitMask = 1 << LayerMask.NameToLayer("Unit");
        Collider2D[] colliders = Physics2D.OverlapBoxAll(tilePosition + tileSize / 2, tileSize * 0.5f, 0, unitMask);

        return colliders.Length > 0;
    }

    /// <summary>
    /// 在覆盖层 Tilemap 上设置指定位置的 Tile（用于建造预览高亮等）。
    /// </summary>
    public void SetTileOverlay(Vector3Int tilePosition, Tile tile)
    {
        m_OverlayTilemap.SetTile(tilePosition, tile);
    }
}
