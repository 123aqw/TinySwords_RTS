using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// A* (A-Star) 寻路引擎。
/// 基于 Tilemap 网格图，使用 8 方向邻居搜索 + 对角线加权启发式，
/// 每帧被 AIPawn 调用以生成单位移动路径。
/// 支持动态更新局部节点的可行走状态（建筑建造/拆除后）。
/// </summary>
public class Pathfinding
{
    /// <summary>寻路网格宽度（瓦片数）</summary>
    private int m_Width;
    /// <summary>寻路网格高度（瓦片数）</summary>
    private int m_Height;
    /// <summary>网格原点在 Tilemap 坐标系的偏移量</summary>
    private Vector3Int m_GridOffset;
    /// <summary>二维节点数组，索引 [gridX, gridY] 映射到 Tilemap 坐标 (gridX+offset, gridY+offset)</summary>
    private Node[,] m_Grid;
    /// <summary>Tilemap 管理器引用，用于判定瓦片可行走性</summary>
    private TilemapManager m_TilemapManager;
    /// <summary>对外暴露网格数组（只读）</summary>
    public Node[,] Grid => m_Grid;

    /// <summary>
    /// 初始化寻路引擎：读取 Tilemap 边界尺寸，构建全量网格节点
    /// </summary>
    public Pathfinding(TilemapManager tilemapManager)
    {
        m_TilemapManager = tilemapManager;

        tilemapManager.PathfindingTilemap.CompressBounds();
        var bounds = tilemapManager.PathfindingTilemap.cellBounds;

        m_Width = bounds.size.x;
        m_Height = bounds.size.y;
        m_Grid = new Node[m_Width, m_Height];
        m_GridOffset = m_TilemapManager.PathfindingTilemap.cellBounds.min;
        InitializeGrid();
    }

    /// <summary>
    /// 全量初始化网格：遍历所有瓦片，通过 TilemapManager 判定可行走状态
    /// </summary>
    private void InitializeGrid()
    {
        Vector3 cellSize = m_TilemapManager.PathfindingTilemap.cellSize;

        for (int x = 0; x < m_Width; x++)
        {
            for (int y = 0; y < m_Height; y++)
            {
                Vector3Int nodeLeftBottomPosition = new Vector3Int(x + m_GridOffset.x, y + m_GridOffset.y);
                bool isWalkable = m_TilemapManager.CanWalkAtTile(nodeLeftBottomPosition);
                var node = new Node(nodeLeftBottomPosition, cellSize, isWalkable);
                m_Grid[x, y] = node;
            }
        }
    }

    /// <summary>
    /// 世界坐标 → 网格节点查询。
    /// Floor 后映射到网格索引，边界外返回 null
    /// </summary>
    public Node FindNode(Vector3 position)
    {
        Vector3Int flooredPosition = new Vector3Int(Mathf.FloorToInt(position.x), Mathf.FloorToInt(position.y));

        int gridX = flooredPosition.x - m_GridOffset.x;
        int gridY = flooredPosition.y - m_GridOffset.y;

        if (gridX >= 0 && gridX < m_Width && gridY >= 0 && gridY < m_Height)
            return m_Grid[gridX, gridY];

        return null;
    }

    /// <summary>
    /// A* 寻路主入口。从起点寻路到终点，返回世界坐标路径点列表。
    /// 若终点不可达，降级返回距离终点最近的可行路径。
    /// </summary>
    public List<Vector3> FindPath(Vector3 startPosition, Vector3 endPosition)
    {
        Node startNode = FindNode(startPosition);
        Node endNode = FindNode(endPosition);

        if (startNode == null || endNode == null)
        {
            Debug.Log("Cannot find the path!");
            return new List<Vector3>();
        }

        List<Node> openList = new();       // 待探索节点
        HashSet<Node> closedList = new();   // 已探索节点
        openList.Add(startNode);

        // 记录距离终点最近的节点（不可达时降级使用）
        Node closestNode = startNode;
        var closestDistanceToEnd = GetDistance(closestNode, endNode);

        while (openList.Count > 0)
        {
            Node currentNode = GetLowestFCostNode(openList); // 取 F 最小的节点

            if (currentNode == endNode)
            {
                var path = RetracePath(startNode, endNode, startPosition);
                ResetNodes(openList, closedList);
                return path;
            }

            openList.Remove(currentNode);
            closedList.Add(currentNode);

            // 检查 8 方向邻居
            foreach (Node neighbor in GetNeighbors(currentNode))
            {
                if (!neighbor.isWalkable || closedList.Contains(neighbor)) continue;

                float tentativeG = currentNode.gCost + GetDistance(currentNode, neighbor);

                if (tentativeG < neighbor.gCost || !openList.Contains(neighbor))
                {
                    var distance = GetDistance(neighbor, endNode);
                    neighbor.gCost = tentativeG;
                    neighbor.hCost = distance;
                    neighbor.fCost = neighbor.gCost + neighbor.hCost;
                    neighbor.parent = currentNode;

                    if (distance < closestDistanceToEnd)
                    {
                        closestNode = neighbor;
                        closestDistanceToEnd = distance;
                    }

                    if (!openList.Contains(neighbor))
                        openList.Add(neighbor);
                }
            }
        }

        // 终点不可达：返回距离终点最近的路径
        var unfinishedPath = RetracePath(startNode, closestNode, startPosition);
        ResetNodes(openList, closedList);
        return unfinishedPath;
    }

    /// <summary>
    /// 动态更新矩形区域内节点的可行走状态（建筑建造/拆除后调用）
    /// </summary>
    public void UpdateNodesInArea(Vector3Int startPosition, int width, int height)
    {
        for (int x = 0; x < width; x++)
        {
            for (int y = 0; y < height; y++)
            {
                int xPosition = startPosition.x + x;
                int yPosition = startPosition.y + y;

                int gridX = xPosition - m_GridOffset.x;
                int gridY = yPosition - m_GridOffset.y;

                if (gridX >= 0 && gridX < m_Width && gridY >= 0 && gridY < m_Height)
                {
                    Node node = m_Grid[gridX, gridY];
                    Vector3Int cellPosition = new Vector3Int(node.x, node.y, 0);
                    node.isWalkable = m_TilemapManager.CanWalkAtTile(cellPosition);
                }
            }
        }
    }

    /// <summary>
    /// 重置 openList / closedList 中所有节点的 A* 临时数据
    /// </summary>
    private void ResetNodes(List<Node> openList, HashSet<Node> closedList)
    {
        foreach (Node node in openList)
        {
            node.gCost = 0;
            node.hCost = 0;
            node.parent = null;
        }
        foreach (Node node in closedList)
        {
            node.gCost = 0;
            node.hCost = 0;
            node.parent = null;
        }
        openList.Clear();
        closedList.Clear();
    }

    /// <summary>
    /// 从终点沿 parent 链反推至起点，返回起点→终点的世界坐标路径列表
    /// </summary>
    private List<Vector3> RetracePath(Node startNode, Node endNode, Vector3 startPosition)
    {
        List<Vector3> path = new();
        Node currentNode = endNode;

        while (currentNode != startNode)
        {
            path.Add(new Vector3(currentNode.centerX, currentNode.centerY));
            currentNode = currentNode.parent;
        }

        path.Add(startPosition);
        path.Reverse();
        return path;
    }

    /// <summary>
    /// 8 方向启发式距离函数。
    /// 直走代价 10，对角线代价 14（≈10×√2），整数近似欧几里得距离。
    /// </summary>
    private float GetDistance(Node nodeA, Node nodeB)
    {
        int dstX = Mathf.Abs(nodeA.x - nodeB.x);
        int dstY = Mathf.Abs(nodeA.y - nodeB.y);

        if (dstX > dstY)
            return 14 * dstY + 10 * (dstX - dstY);
        return 14 * dstX + 10 * (dstY - dstX);
    }

    /// <summary>
    /// 获取节点的 8 方向邻居（含对角线）
    /// </summary>
    private List<Node> GetNeighbors(Node node)
    {
        List<Node> neighbors = new();

        for (int x = -1; x <= 1; x++)
        {
            for (int y = -1; y <= 1; y++)
            {
                if (x == 0 && y == 0) continue;

                int checkX = node.x + x - m_GridOffset.x;
                int checkY = node.y + y - m_GridOffset.y;

                if (checkX >= 0 && checkX < m_Width && checkY >= 0 && checkY < m_Height)
                    neighbors.Add(m_Grid[checkX, checkY]);
            }
        }

        return neighbors;
    }

    /// <summary>
    ///取 openList 中 F 值最小的节点，F 相等时取 H 更小者
    ///</summary>
    private Node GetLowestFCostNode(List<Node> openList)
    {
        Node lowestFCostNode = openList[0];

        foreach (Node node in openList)
        {
            if (node.fCost < lowestFCostNode.fCost ||
                (node.fCost == lowestFCostNode.fCost && node.hCost < lowestFCostNode.hCost))
            {
                lowestFCostNode = node;
            }
        }

        return lowestFCostNode;
    }
}
