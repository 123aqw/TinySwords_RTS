using UnityEngine;

/// <summary>
/// 寻路网格节点。
/// 每个节点对应 Tilemap 上的一个瓦片，存储网格坐标、世界空间中心点、
/// 可行走状态，以及 A* 算法的 G/H/F 代价值和父节点回溯链。
/// </summary>
public class Node
{
    /// <summary>瓦片 X 坐标（网格坐标系）</summary>
    public int x;
    /// <summary>瓦片 Y 坐标（网格坐标系）</summary>
    public int y;
    /// <summary>节点中心点的世界空间 X 坐标</summary>
    public float centerX;
    /// <summary>节点中心点的世界空间 Y 坐标</summary>
    public float centerY;
    /// <summary>该节点是否可行走</summary>
    public bool isWalkable;

    /// <summary>A* G 值：从起点到当前节点的实际移动代价</summary>
    public float gCost;
    /// <summary>A* H 值：当前节点到终点的启发式估算代价（曼哈顿/对角线混合）</summary>
    public float hCost;
    /// <summary>A* F 值（G + H），决定 openList 中节点的搜索优先级</summary>
    public float fCost;
    /// <summary>回溯链父节点，用于在到达终点后逆推完整路径</summary>
    public Node parent;

    /// <summary>
    /// 初始化网格节点。
    /// </summary>
    /// <param name="position">瓦片在 Tilemap 中的整数坐标</param>
    /// <param name="cellSize">瓦片单元的尺寸，用于计算节点中心点的世界坐标</param>
    /// <param name="isWalkable">该瓦片是否允许通行</param>
    public Node(Vector3Int position, Vector3 cellSize, bool isWalkable)
    {
        x = position.x;
        y = position.y;
        Vector3 halfCellSize = cellSize / 2f;
        var nodeCenterPosition = position + halfCellSize;
        centerX = nodeCenterPosition.x;
        centerY = nodeCenterPosition.y;

        this.isWalkable = isWalkable;
    }

    /// <summary>调试输出：返回 "(x, y)" 格式的坐标字符串</summary>
    public override string ToString()
    {
        return $"({x}, {y})";
    }
}
