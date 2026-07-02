using System.Collections;
using UnityEngine;

/// <summary>
/// 远程攻击士兵单位，继承自 SoldierUnit。
/// 重写攻击方式：不直接造成延迟伤害，而是发射弹射物（Projectile）飞向目标。
/// 0.4 秒前摇后生成弹射物，弹射物命中目标时才造成伤害。
/// </summary>
public class RangerUnit : SoldierUnit
{
    /// <summary>弹射物预制体（箭矢等）</summary>
    [SerializeField] private Projectile m_ProjectilePrefab;

    /// <summary>
    /// 远程攻击就绪：播放音效与动画 → 延迟 0.4 秒后发射弹射物。
    /// 弹射物命中后由 Projectile.OnTriggerEnter2D 调用 target.TakeDamage()。
    /// </summary>
    protected override void OnAttackReady(Unit target)
    {
        OnPlayAttackSound();
        PerformAttackAnimation();
        StartCoroutine(ShootProjectile(0.4f, target));
    }

    /// <summary>
    /// 发射弹射物协程。
    /// 等待前摇时间后生成弹射物，初始化其目标、伤害和发射者。
    /// 若在延迟期间自身已死亡或目标已死亡 → 取消发射。
    /// </summary>
    private IEnumerator ShootProjectile(float delay, Unit target)
    {
        yield return new WaitForSeconds(delay);

        if (CurrentState == UnitState.Dead) yield break;

        if (target != null && target.CurrentState != UnitState.Dead)
        {
            var projectile = Instantiate(m_ProjectilePrefab, transform.position, Quaternion.identity);
            projectile.Initialize(this, target, m_AutoAttackDamage);
        }
    }
}
