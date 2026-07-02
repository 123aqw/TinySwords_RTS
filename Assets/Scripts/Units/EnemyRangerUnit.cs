using System.Collections;
using UnityEngine;

/// <summary>
/// 敌方远程单位，继承自 EnemyUnit。
/// 行为与 EnemyUnit 一致（攻击承诺 + 优先攻击国王），
/// 但攻击方式改为发射弹射物而非近战延迟伤害。
/// </summary>
public class EnemyRangerUnit : EnemyUnit
{
    /// <summary>弹射物预制体（箭矢等）</summary>
    [SerializeField] private Projectile m_ProjectilePrefab;

    /// <summary>
    /// 远程攻击就绪：播放音效与攻击动画 → 延迟 0.4 秒后发射弹射物。
    /// </summary>
    protected override void OnAttackReady(Unit target)
    {
        OnPlayAttackSound();
        PerformAttackAnimation();
        StartCoroutine(ShootProjectile(0.4f, target));
    }

    /// <summary>敌人的攻击动画使用简单的 Attack 触发器（非方向性）</summary>
    protected override void PerformAttackAnimation()
    {
        m_TroopsAnimator.TriggerAttack();
    }

    /// <summary>发射弹射物协程：延迟后生成弹射物，若延迟期间目标已死则取消</summary>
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
