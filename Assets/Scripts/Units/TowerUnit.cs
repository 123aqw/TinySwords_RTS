using System.Collections;
using UnityEngine;

/// <summary>
/// 防御塔单位，继承自 StructureUnit。
/// 建造完成后自动搜索并攻击范围内的敌人，发射弹射物造成伤害。
/// 死亡时播放淡出效果。
/// </summary>
public class TowerUnit : StructureUnit
{
    /// <summary>弹射物预制体（箭矢/炮弹等）</summary>
    [SerializeField] private Projectile m_ProjectilePrefab;

    public override bool IsPlayer => true;

    /// <summary>
    /// 建造完成回调：调用基类完成流程后开始自动攻击。
    /// </summary>
    public override void OnConstructionFinished()
    {
        base.OnConstructionFinished();
    }

    /// <summary>
    /// 建造完成后的每帧更新：自动搜索最近敌人并发起攻击。
    /// 攻击频率由基类的 m_AutoAttackFrequency 控制。
    /// </summary>
    protected override void AfterConstructionUpdate()
    {
        if (CurrentState == UnitState.Dead) return;

        if (HasTarget)
        {
            TryAttackCurrentTarget();
        }
        else
        {
            if (TryFindClosestFoe(out var foe)) SetTarget(foe);
        }
    }

    /// <summary>攻击就绪：生成弹射物朝目标飞去</summary>
    protected override void OnAttackReady(Unit target)
    {
        OnPlayAttackSound();
        var projectile = Instantiate(m_ProjectilePrefab, transform.position, Quaternion.identity);
        projectile.Initialize(this, target, m_AutoAttackDamage);
    }

    /// <summary>死亡效果：执行渐隐协程（Alpha 从 1→0）</summary>
    protected override void RunDeadEffect()
    {
        StartCoroutine(FadeOut());
    }

    private IEnumerator FadeOut()
    {
        float alpha = 1;
        while (alpha > 0)
        {
            alpha -= Time.deltaTime;
            m_SpriteRenderer.color = new Color(1, 1, 1, alpha);
            yield return null;
        }
        Destroy(gameObject);
    }
}
