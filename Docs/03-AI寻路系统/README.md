# 03 - AI 寻路系统

## 系统组成

| 文件 | 职责 |
|------|------|
| `Node.cs` | 网格节点数据结构 |
| `Pathfinding.cs` | A* 寻路算法实现 |
| `AIPawn.cs` | 单位移动控制 + 群体分离 |

---

## 1. Node — 网格节点

**文件**: `Assets/Scripts/AI/Node.cs`

```csharp
public class Node
{
    public int x, y;                 // 瓦片坐标
    public float centerX, centerY;   // 世界坐标中心点
    public bool isWalkable;          // 可行走标记
    public float gCost;              // 起点到此节点的代价
    public float hCost;              // 此节点到终点的启发式代价
    public float fCost;              // f = g + h
    public Node parent;              // 回溯父节点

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
}
```

---

## 2. Pathfinding — A* 寻路

**文件**: `Assets/Scripts/AI/Pathfinding.cs`

### 网格初始化

```csharp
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

void InitializeGrid()
{
    Vector3 cellSize = m_TilemapManager.PathfindingTilemap.cellSize;
    for (int x = 0; x < m_Width; x++)
    {
        for (int y = 0; y < m_Height; y++)
        {
            Vector3Int nodeLeftBottomPosition = new Vector3Int(
                x + m_GridOffset.x, y + m_GridOffset.y
            );
            bool isWalkable = m_TilemapManager.CanWalkAtTile(nodeLeftBottomPosition);
            m_Grid[x, y] = new Node(nodeLeftBottomPosition, cellSize, isWalkable);
        }
    }
}
```

网格大小由 Tilemap 的 `cellBounds` 决定。每个 tile 对应一个 Node。

### A* 寻路核心算法

```csharp
public List<Vector3> FindPath(Vector3 startPosition, Vector3 endPosition)
{
    Node startNode = FindNode(startPosition);
    Node endNode = FindNode(endPosition);

    List<Node> openList = new();
    HashSet<Node> closedList = new();
    openList.Add(startNode);

    Node closestNode = startNode;            // 不可达时返回最近点
    var closestDistanceToEnd = GetDistance(closestNode, endNode);

    while (openList.Count > 0)
    {
        Node currentNode = GetLowestFCostNode(openList);  // 取 F 值最小节点

        if (currentNode == endNode)
        {
            var path = RetracePath(startNode, endNode, startPosition);
            ResetNodes(openList, closedList);
            return path;
        }

        openList.Remove(currentNode);
        closedList.Add(currentNode);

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
    // 无法到达终点：返回 nearest reachable node
    var unfinshedPath = RetracePath(startNode, closestNode, startPosition);
    ResetNodes(openList, closedList);
    return unfinshedPath;
}
```

### 启发式距离函数

使用 8 方向移动的启发式（10 代表直走，14 代表对角）：

```csharp
float GetDistance(Node nodeA, Node nodeB)
{
    int dstX = Mathf.Abs(nodeA.x - nodeB.x);
    int dstY = Mathf.Abs(nodeA.y - nodeB.y);
    if (dstX > dstY)
        return 14 * dstY + 10 * (dstX - dstY);
    return 14 * dstX + 10 * (dstY - dstX);
}
```

### 邻居获取

8 方向邻居（包括对角），但不对角线穿越墙壁做额外检查：

```csharp
List<Node> GetNeighbors(Node node)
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
```

### 路径回溯

```csharp
List<Vector3> RetracePath(Node startNode, Node endNode, Vector3 startPosition)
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
```

### 动态更新可行走性

当建筑建造完成/摧毁时调用：

```csharp
public void UpdateNodesInArea(Vector3Int startPosition, int width, int height)
{
    for (int x = 0; x < width; x++)
    {
        for (int y = 0; y < height; y++)
        {
            int gridX = startPosition.x + x - m_GridOffset.x;
            int gridY = startPosition.y + y - m_GridOffset.y;
            if (gridX >= 0 && gridX < m_Width && gridY >= 0 && gridY < m_Height)
            {
                Node node = m_Grid[gridX, gridY];
                Vector3Int cellPosition = new Vector3Int(node.x, node.y, 0);
                node.isWalkable = m_TilemapManager.CanWalkAtTile(cellPosition);
            }
        }
    }
}
```

### 取 F 值最小节点

```csharp
Node GetLowestFCostNode(List<Node> openList)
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
```

---

## 3. AIPawn — AI 移动组件

**文件**: `Assets/Scripts/AI/AIPawn.cs`

挂在每个可移动单位上的组件，负责沿路径移动 + 群体分离。

### 移动主循环

```csharp
void Update()
{
    if (!IsPathValid()) { m_CurrentDestination = null; return; }

    Vector3 separationVector = m_ApplySeparation ? CalculateSeparation() : Vector3.zero;
    Vector3 targetPosition = m_CurrentPath[m_CurrentNodeIndex];
    Vector3 direction = (targetPosition - transform.position).normalized;
    Vector3 combinedDirection = direction + separationVector;

    if (combinedDirection.magnitude > 1f) combinedDirection.Normalize();

    transform.position += combinedDirection * m_Speed * Time.deltaTime;

    // 到达当前节点
    if (Vector3.Distance(transform.position, targetPosition) <= 0.15f)
    {
        if (m_CurrentNodeIndex == m_CurrentPath.Count - 1)
        {
            OnDestinationReached.Invoke();  // 到达终点
            m_CurrentPath = new();
        }
        else
        {
            m_CurrentNodeIndex++;
            OnNewPositionSelected.Invoke(m_CurrentPath[m_CurrentNodeIndex]); // 转向
        }
    }
}
```

### 群体分离算法

防止同阵营单位重叠在一起：

```csharp
Vector3 CalculateSeparation()
{
    Vector3 separationVector = Vector3.zero;
    float separationRadiusSqr = m_SeparationRadius * m_SeparationRadius;
    List<Unit> units = GameManager.Instance.GetFriendlyUnits(GetPlayerStatus());

    foreach (var unit in units)
    {
        if (unit.gameObject == gameObject) continue;

        Vector3 opositeDirection = transform.position - unit.transform.position;
        float sqrDistance = opositeDirection.sqrMagnitude;

        if (sqrDistance < separationRadiusSqr && sqrDistance > 0)
        {
            // 距离越近排斥力越大（1/d²）
            separationVector += opositeDirection.normalized / sqrDistance;
        }
    }
    return separationVector * m_SeparationForce;
}
```

### 设置目标

```csharp
public void SetDestination(Vector3 destination)
{
    // 避免重复寻路（目标几乎相同时跳过）
    if (m_CurrentDestination.HasValue
        && Vector3.Distance(m_CurrentDestination.Value, destination) < 0.1f)
    {
        return;
    }

    m_CurrentDestination = destination;
    m_CurrentPath = TilemapManager.Instance.FindPath(transform.position, destination);
    m_CurrentNodeIndex = 0;
    OnNewPositionSelected.Invoke(m_CurrentPath[m_CurrentNodeIndex]);
}
```

---

## 整体寻路流程

```
AIPawn.SetDestination(target)
    │
    ▼
TilemapManager.FindPath(start, end)
    │
    ▼
Pathfinding.FindPath(start, end)
    ├── FindNode() x2  → 世界坐标转网格坐标
    ├── A* 算法循环
    │   ├── GetLowestFCostNode()
    │   ├── GetNeighbors() ×8方向
    │   ├── GetDistance() 启发式
    │   └── RetracePath() 回溯
    └── 返回 List<Vector3> 路径点
    │
    ▼
AIPawn.Update() 每帧沿路径点移动
    ├── direction + separation
    ├── 到达节点 → index++ 或 触发 OnDestinationReached
    └── OnNewPositionSelected → Unit.TurnToPosition()
```
