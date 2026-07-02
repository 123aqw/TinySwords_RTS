using UnityEngine;

/// <summary>
/// 树木资源点，可被工人砍伐获取木材。
/// 使用认领机制（Claim）确保每棵树同时只能被一个工人砍伐。
/// 砍伐时播放 Hit 动画，通过底部碰撞体坐标作为工人的目标位置。
/// </summary>
public class Tree: MonoBehaviour
{
    /// <summary>树根碰撞体（用于获取底部坐标）</summary>
    [SerializeField] private CapsuleCollider2D m_Collider;

    private TroopsAnimator troopsAnimator;

    /// <summary>是否已被工人认领（序列化用于调试可见）</summary>
    public bool m_Claimed = false;
    /// <summary>认领状态（对外只读）</summary>
    public bool Claimed => m_Claimed;

    private void Awake()
    {
        troopsAnimator = GetComponent<TroopsAnimator>();
    }

    /// <summary>
    /// 尝试认领此树。若尚未被认领则标记为己用并返回 true。
    /// 认领失败表示已有其他工人正在砍伐此树。
    /// </summary>
    /// <returns>认领是否成功</returns>
    public bool TryToClaim()
    {
        if (!m_Claimed)
        {
            m_Claimed = true;
            return true;
        }

        return false;
    }

    /// <summary>释放认领权，允许其他工人砍伐此树</summary>
    public void Release()
    {
        m_Claimed = false;
    }

    /// <summary>触发被砍动画（Hit 触发器）</summary>
    public void Hit()
    {
        troopsAnimator.TriggerHit();
    }

    /// <summary>获取树底部位置（用于工人移动目标）</summary>
    public Vector3 GetBottomPosition()
    {
        return m_Collider.bounds.min;
    }
}
