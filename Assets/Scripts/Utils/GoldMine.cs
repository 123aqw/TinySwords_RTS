using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 金矿资源点，管理矿工的进入队列和采矿流程。
/// 限制同时采矿的工人数量（m_MaxAllowedMiners），
/// 控制进入频率（m_EnterMineFreq），并自动在指定时间后释放工人。
/// </summary>
public class GoldMine: MonoBehaviour
{
    /// <summary>有工人采矿时的活跃精灵</summary>
    [SerializeField] private Sprite m_ActiveSprite;
    /// <summary>无工人时的默认精灵</summary>
    [SerializeField] private Sprite m_DefaultSprite;
    /// <summary>金矿碰撞体（用于获取底部坐标）</summary>
    [SerializeField] private CapsuleCollider2D m_Collider;
    /// <summary>精灵渲染器</summary>
    [SerializeField] private SpriteRenderer m_Renderer;
    /// <summary>工人进入矿洞的最小间隔（秒）</summary>
    [SerializeField] private float m_EnterMineFreq = 2f;
    /// <summary>每次采矿持续时间（秒）</summary>
    [SerializeField] private float m_MinningDuration = 2f;
    /// <summary>同时允许的最大采矿工人数</summary>
    private int m_MaxAllowedMiners = 2;
    /// <summary>当前在矿中的工人队列（先进先出）</summary>
    private Queue<WorkerUnit> m_ActiveMinersQueue = new();
    /// <summary>下一次允许进入矿洞的时间戳</summary>
    private float m_NextPossibleEnterTime;

    /// <summary>
    /// 每帧根据是否有活跃矿工切换精灵显示。
    /// </summary>
    void Update()
    {
        if (m_ActiveMinersQueue.Count > 0)
        {
            m_Renderer.sprite = m_ActiveSprite;
        }
        else
        {
            m_Renderer.sprite = m_DefaultSprite;
        }
    }

    /// <summary>
    /// 尝试让工人进入矿洞。需同时满足两个条件：
    /// 1. 当前矿工数未达上限
    /// 2. 距上次进入时间 ≥ 冷却间隔
    /// 成功进入后自动启动定时释放协程。
    /// </summary>
    /// <returns>是否成功进入</returns>
    public bool TryToEnterMine(WorkerUnit worker)
    {
        if (
            m_ActiveMinersQueue.Count < m_MaxAllowedMiners
            && Time.time >= m_NextPossibleEnterTime
        )
        {
            worker.OnEnterMine();
            m_ActiveMinersQueue.Enqueue(worker);
            m_NextPossibleEnterTime = Time.time + m_EnterMineFreq;
            StartCoroutine(ReleaseWorkerAfterDelay(worker, m_MinningDuration));
            return true;
        }

        Debug.Log("Cannot enter yet!");
        return false;
    }

    /// <summary>获取金矿底部世界坐标（用于工人目标位置）</summary>
    public Vector3 GetBottomPosition()
    {
        return m_Collider.bounds.min;
    }

    /// <summary>
    /// 延迟指定时间后释放工人：从队列中移出 → 调用 OnLeaveMine →
    /// 工人自动装填满金币并寻找最近的金库存放。
    /// </summary>
    IEnumerator ReleaseWorkerAfterDelay(WorkerUnit worker, float delay)
    {
        yield return new WaitForSeconds(delay);

        if (m_ActiveMinersQueue.Contains(worker))
        {
            m_ActiveMinersQueue.Dequeue();
            worker.OnLeaveMine();
        }
    }
}
