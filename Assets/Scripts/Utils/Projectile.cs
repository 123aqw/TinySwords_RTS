using Unity.VisualScripting;
using UnityEngine;

/// <summary>
/// 弹射物组件，由远程攻击单位（TowerUnit、EnemyRangerUnit、RangerUnit）发射。
/// 以固定速度朝目标直线飞行，支持方向旋转和自旋两种旋转模式。
/// 命中目标单位后造成伤害并自毁，目标死亡时也会自毁。
/// </summary>
public class Projectile: MonoBehaviour
{
    /// <summary>弹射物飞行速度</summary>
    [SerializeField] private float m_Speed = 10f;
    /// <summary>是否启用自旋模式（如炸药桶旋转飞行）</summary>
    [SerializeField] private bool m_EnableDynamiteRotation = false;

    /// <summary>命中后造成的伤害值（由发射者初始化）</summary>
    private int m_Damage = 10;

    /// <summary>追踪的目标单位</summary>
    private Unit m_Target;
    /// <summary>发射此弹射物的拥有者单位</summary>
    private Unit m_Owner;

    /// <summary>
    /// 初始化弹射物：设置发射者、目标和伤害值。
    /// 由发射方在 Instantiate 后调用。
    /// </summary>
    public void Initialize(Unit owner, Unit target, int damage)
    {
        m_Owner = owner;
        m_Target = target;
        m_Damage = damage;
    }

    /// <summary>
    /// 每帧飞向目标。若目标已死亡则自毁。
    /// 旋转模式：Dynamite 模式持续自旋，否则朝向飞行方向。
    /// </summary>
    private void Update()
    {
        if (m_Target == null || m_Target.CurrentState == UnitState.Dead)
        {
            Destroy(gameObject);
            return;
        }

        var direction = (m_Target.transform.position - transform.position).normalized;

        float angle;

        if (m_EnableDynamiteRotation)
        {
            // 自旋模式：在现有旋转基础上持续叠加 720°/s
            float currentRotation = transform.eulerAngles.z;
            angle = currentRotation + 720 * Time.deltaTime;
        }
        else
        {
            // 朝向模式：根据飞行方向计算角度
            angle = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;
        }

        transform.rotation = Quaternion.Euler(0, 0, angle);
        transform.position += direction * m_Speed * Time.deltaTime;
    }

    /// <summary>
    /// 触发器碰撞检测：命中目标单位后造成伤害并自毁。
    /// 仅对 m_Target 单位生效，避免误伤其他单位。
    /// </summary>
    private void OnTriggerEnter2D(Collider2D other)
    {
        if (other.TryGetComponent<Unit>(out var targetUnit))
        {
            if (targetUnit == m_Target)
            {
                targetUnit.TakeDamage(m_Damage, m_Owner);
                Destroy(gameObject);
            }
        }
    }
}
