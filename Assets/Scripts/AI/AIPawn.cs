using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// AI 移动组件。
/// 挂载在每个可自主移动的单位上，负责：
/// 1. 接收目标位置 → 调用 TilemapManager 进行 A* 寻路
/// 2. 每帧沿路径点列表移动（带速度 + 到达判定）
/// 3. 群体分离（Separation）：防止同阵营单位叠在一起
/// </summary>
public class AIPawn : MonoBehaviour
{
    /// <summary>移动速度（世界单位/秒）</summary>
    [SerializeField] private float m_Speed = 5f;

    [Header("分离力（Separation）")]
    [SerializeField] private float m_SeparationRadius = 1f;
    [SerializeField] private float m_SeparationForce = 0.5f;
    [SerializeField] private bool m_ApplySeparation = true;

    /// <summary>当前目标终点（用于判重，避免对同一目标重复寻路）</summary>
    private Vector3? m_CurrentDestination;
    /// <summary>当前路径点列表（世界坐标）</summary>
    private List<Vector3> m_CurrentPath = new();
    /// <summary>当前正在走向的路径点索引</summary>
    private int m_CurrentNodeIndex;

    /// <summary>到达新路径点时触发（用于单位转向）</summary>
    public UnityAction<Vector3> OnNewPositionSelected = delegate { };
    /// <summary>到达终点时触发（用于状态切换）</summary>
    public UnityAction OnDestinationReached = delegate { };

    /// <summary>每帧：沿当前路径点移动 + 群体分离 + 到达判定</summary>
    private void Update()
    {
        if (!IsPathValid())
        {
            m_CurrentDestination = null;
            return;
        }

        // 计算分离向量，避免同阵营单位重叠
        Vector3 separationVector = m_ApplySeparation ? CalculateSeparation() : Vector3.zero;
        Vector3 targetPosition = m_CurrentPath[m_CurrentNodeIndex];
        Vector3 direction = (targetPosition - transform.position).normalized;
        Vector3 combinedDirection = direction + separationVector;

        // 归一化防止加速（分离力叠加后可能使方向向量长度 > 1）
        if (combinedDirection.magnitude > 1f)
        {
            combinedDirection.Normalize();
        }
            

        transform.position += combinedDirection * m_Speed * Time.deltaTime;

        // 到达当前路径点
        if (Vector3.Distance(transform.position, targetPosition) <= 0.15f)
        {
            if (m_CurrentNodeIndex == m_CurrentPath.Count - 1)
            {
                OnDestinationReached.Invoke(); // 到达终点
                m_CurrentPath = new();
            }
            else
            {
                m_CurrentNodeIndex++;
                OnNewPositionSelected.Invoke(m_CurrentPath[m_CurrentNodeIndex]); // 转向下一个路径点
            }
        }
    }

    /// <summary>
    /// 设置移动目标。
    /// 内部进行判重优化：如果目标与当前终点距离 < 0.1 则跳过寻路。
    /// </summary>
    public void SetDestination(Vector3 destination)
    {
        if (m_CurrentDestination.HasValue &&
            Vector3.Distance(m_CurrentDestination.Value, destination) < 0.1f)
        {
            return;
        }

        m_CurrentDestination = destination;
        m_CurrentPath = TilemapManager.Instance.FindPath(transform.position, destination);
        m_CurrentNodeIndex = 0;
        OnNewPositionSelected.Invoke(m_CurrentPath[m_CurrentNodeIndex]);
    }

    /// <summary>立即停止移动，清空路径</summary>
    public void Stop()
    {
        m_CurrentPath.Clear();
        m_CurrentNodeIndex = 0;
    }

    /// <summary>缓存的 Unit 组件引用，用于获取友军/敌军状态</summary>
    private Unit m_Unit;

    /// <summary>
    /// 获取该单位的阵营归属（玩家 / 敌人）。
    /// 使用懒加载缓存 Unit 组件引用。
    /// </summary>
    protected virtual bool GetPlayerStatus()
    {
        if (m_Unit != null)
            return m_Unit.IsPlayer;

        m_Unit = GetComponent<Unit>();
        return m_Unit.IsPlayer;
    }

    /// <summary>
    /// 群体分离力计算。
    /// 遍历同阵营所有单位，对距离小于 m_SeparationRadius 的单位施加斥力。
    /// 斥力大小与距离的平方成反比（距离越近排斥越强）。
    /// </summary>
    private Vector3 CalculateSeparation()
    {
        Vector3 separationVector = Vector3.zero;
        float separationRadiusSqr = m_SeparationRadius * m_SeparationRadius;
        List<Unit> units = GameManager.Instance.GetFriendlyUnits(GetPlayerStatus());

        foreach (var unit in units)
        {
            if (unit.gameObject == gameObject) continue; // 跳过自身

            Vector3 oppositeDirection = transform.position - unit.transform.position;
            float sqrDistance = oppositeDirection.sqrMagnitude;

            if (sqrDistance < separationRadiusSqr && sqrDistance > 0)
            {
                // 斥力 = 方向单位向量 / 距离² → 距离越近力越大
                separationVector += oppositeDirection.normalized / sqrDistance;
            }
        }

        return separationVector * m_SeparationForce;
    }

    /// <summary>当前路径是否有效（有节点且索引未越界）</summary>
    private bool IsPathValid()
    {
        return m_CurrentPath.Count > 0 && m_CurrentNodeIndex < m_CurrentPath.Count;
    }
}
