using UnityEngine;
using UnityEngine.Tilemaps;

/// <summary>
/// 建筑放置流程状态机，管理从预览到确认的完整放置过程。
/// 负责：放置轮廓跟随鼠标/手指移动、瓦片高亮覆盖（绿色=可放置/红色=阻挡）、
/// 网格对齐、放置有效性验证。
/// </summary>
public class PlacementProcess
{
    /// <summary>鼠标跟随的放置轮廓 GameObject</summary>
    private GameObject m_PlacementOutline;
    /// <summary>当前使用的建造配置</summary>
    private BuildActionSO m_BuildAction;
    /// <summary>当前高亮覆盖的瓦片坐标数组</summary>
    private Vector3Int[] m_HighlightPositions;
    /// <summary>高亮瓦片使用的精灵（纯色方块）</summary>
    private Sprite m_PlaceholderTileSprite;
    /// <summary>TilemapManager 引用（用于可行性检测和覆盖层设置）</summary>
    private TilemapManager m_TilemapManager;

    /// <summary>可放置区域的瓦片高亮颜色（青色半透明）</summary>
    private Color m_HighlightColor = new Color(0, 0.8f, 1, 0.4f);
    /// <summary>不可放置区域的瓦片高亮颜色（红色半透明）</summary>
    private Color m_BlockedColor = new Color(1f, 0.2f, 0, 0.8f);

    public BuildActionSO BuildAction => m_BuildAction;
    public int GoldCost => m_BuildAction.GoldCost;
    public int WoodCost => m_BuildAction.WoodCost;

    /// <summary>
    /// 初始化放置流程：加载占位精灵并保存配置引用。
    /// </summary>
    public PlacementProcess(
        BuildActionSO buildAction,
        TilemapManager tilemapManager
    )
    {
        m_PlaceholderTileSprite = Resources.Load<Sprite>("Images/PlaceholderTileSprite");
        m_BuildAction = buildAction;
        m_TilemapManager = tilemapManager;
    }

    /// <summary>
    /// 每帧更新：
    /// 1. 刷新瓦片高亮覆盖层
    /// 2. 检测按住输入 → 移动放置轮廓到鼠标/手指位置（吸附网格）
    /// </summary>
    public void Update()
    {
        if (m_PlacementOutline != null)
        {
            HighlightTiles(m_PlacementOutline.transform.position);
        }

        if (HvoUtils.IsPointerOverUIElement()) return;

        if (HvoUtils.TryGetHoldPosition(out Vector3 worldPosition))
        {
            m_PlacementOutline.transform.position = SnapToGrid(worldPosition);
        }
    }

    /// <summary>创建放置轮廓 GameObject：设置精灵、半透明、最高渲染层级</summary>
    public void ShowPlacementOutline()
    {
        m_PlacementOutline = new GameObject("PlacementOutline");
        var renderer = m_PlacementOutline.AddComponent<SpriteRenderer>();
        renderer.sortingLayerName = "UI";
        //renderer.sortingOrder = 999;
        renderer.color = new Color(1, 1, 1, 0.5f);
        renderer.sprite = m_BuildAction.PlacementSprite;
    }

    /// <summary>清理放置流程：销毁轮廓 GameObject 并清除所有瓦片高亮</summary>
    public void Cleanup()
    {
        Object.Destroy(m_PlacementOutline);
        ClearHighlights();
    }

    /// <summary>
    /// 尝试确认放置。先验证所有高亮瓦片是否可放置，
    /// 成功则清理高亮并返回放置位置，失败则返回 false。
    /// </summary>
    /// <param name="buildPosition">输出建造位置世界坐标</param>
    /// <returns>放置是否成功</returns>
    public bool TryFinalizePlacement(out Vector3 buildPosition)
    {
        if (IsPlacementAreaValid())
        {
            ClearHighlights();
            buildPosition = m_PlacementOutline.transform.position;
            Object.Destroy(m_PlacementOutline);
            return true;
        }

        Debug.Log("Invalid Placement Area");
        buildPosition = Vector3.zero;
        return false;
    }

    /// <summary>遍历所有高亮位置，检查每个瓦片是否可放置</summary>
    bool IsPlacementAreaValid()
    {
        foreach (var tilePosition in m_HighlightPositions)
        {
            if (!m_TilemapManager.CanPlaceTile(tilePosition)) return false;
        }

        return true;
    }

    /// <summary>将世界坐标吸附到整数网格（向下取整）</summary>
    Vector3 SnapToGrid(Vector3 worldPosition)
    {
        return new Vector3(Mathf.FloorToInt(worldPosition.x), Mathf.FloorToInt(worldPosition.y), 0);
    }

    /// <summary>
    /// 根据房屋轮廓位置和建筑尺寸计算所有覆盖瓦片，
    /// 创建 Tile 并设置颜色覆盖层（绿色可放置/红色不可放置）。
    /// </summary>
    void HighlightTiles(Vector3 outlinePosition)
    {
        Vector3Int buildingSize = m_BuildAction.BuildingSize;
        Vector3 pivotPosition = outlinePosition + m_BuildAction.OriginOffset;

        ClearHighlights();
        m_HighlightPositions = new Vector3Int[buildingSize.x * buildingSize.y];

        // 计算建筑占据的所有瓦片坐标
        for (int x = 0; x < buildingSize.x; x++)
        {
            for (int y = 0; y < buildingSize.y; y++)
            {
                m_HighlightPositions[x + y * buildingSize.x] = new Vector3Int((int)pivotPosition.x + x, (int)pivotPosition.y + y, 0);
            }
        }

        // 为每个瓦片设置高亮覆盖层
        foreach (var tilePosition in m_HighlightPositions)
        {
            var tile = ScriptableObject.CreateInstance<Tile>();
            tile.sprite = m_PlaceholderTileSprite;

            if (m_TilemapManager.CanPlaceTile(tilePosition))
            {
                tile.color = m_HighlightColor;
            }
            else
            {
                tile.color = m_BlockedColor;
            }

            m_TilemapManager.SetTileOverlay(tilePosition, tile);
        }
    }

    /// <summary>清除所有高亮覆盖层（设为 null 即移除 Tile）</summary>
    void ClearHighlights()
    {
        if (m_HighlightPositions == null) return;

        foreach (var tilePosition in m_HighlightPositions)
        {
            m_TilemapManager.SetTileOverlay(tilePosition, null);
        }
    }
}
