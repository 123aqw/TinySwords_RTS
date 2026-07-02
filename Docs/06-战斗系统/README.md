# 06 - 战斗系统

## 系统组成

| 文件 | 职责 |
|------|------|
| `Unit.cs` (Attack 相关) | 攻击频率控制、伤害延迟、目标检测 |
| `Projectile.cs` | 弹射物飞行逻辑 |
| `TroopsAnimator.cs` | 动画状态机封装 |

战斗系统分散在多个文件中，核心逻辑集中在 `Unit` 基类的 `TryAttackCurrentTarget` / `OnAttackReady` / `DelayDamage` 方法中。

---

## 1. 攻击流程概览

```
单位 UpdateBehaviour (每帧)
    │
    ├── Idle/Moving 状态
    │   └── TryFindClosestFoe() → 找到敌人 → SetTarget → SetTask(Attack)
    │
    ├── Moving 状态 (有目标)
    │   └── IsTargetInRange?
    │       ├── Yes → StopMovement → SetState(Attacking)
    │       └── No  → MoveTo(Target.position)  // 追击
    │
    └── Attacking 状态 (有目标)
        └── IsTargetInRange?
            ├── Yes → TryAttackCurrentTarget()
            │         ├── Time >= m_NextAutoAttackTime?
            │         │   └── Yes → OnAttackReady(Target)
            │         │              ├── 播放攻击音效
            │         │              ├── PerformAttackAnimation()
            │         │              └── 延迟伤害:
            │         │                   ├── 近战: DelayDamage(delay, damage, Target)
            │         │                   └── 远程: ShootProjectile(delay, Target)
            │         └── No → 等待冷却
            └── No  → 根据姿态决定追击或放弃
```

---

## 2. 攻击计时系统

```csharp
// Unit.cs

protected float m_NextAutoAttackTime;

protected virtual bool TryAttackCurrentTarget()
{
    if (Target.CurrentState == UnitState.Dead) return false;

    if (Time.time >= m_NextAutoAttackTime)
    {
        m_NextAutoAttackTime = Time.time + m_AutoAttackFrequency;  // 设置下次攻击时间
        OnAttackReady(Target);  // 执行攻击
        return true;
    }
    return false;
}
```

`m_AutoAttackFrequency` 默认 1.5 秒，在 Inspector 中可调。

---

## 3. 近战攻击流程

近战（`SoldierUnit`、`EnemyUnit`）使用延迟伤害：

```csharp
// Unit.cs

protected virtual void OnAttackReady(Unit target)
{
    OnPlayAttackSound();
    PerformAttackAnimation();
    // 延迟 m_AutoAttackDamageDelay 秒后造成伤害
    StartCoroutine(DelayDamage(m_AutoAttackDamageDelay, m_AutoAttackDamage, Target));
}

protected IEnumerator DelayDamage(float delay, int damage, Unit target)
{
    yield return new WaitForSeconds(delay);

    if (target != null)
    {
        if (target.CurrentState == UnitState.Dead)
            SetTarget(null);        // 目标已死，清除
        else
            target.TakeDamage(damage, this);  // 造成伤害
    }
}
```

延迟机制模拟"攻击动画前摇"，视觉上剑挥到目标时才扣血。

---

## 4. 远程攻击流程

远程（`RangerUnit`、`EnemyRangerUnit`、`TowerUnit`）使用弹射物：

```csharp
// RangerUnit.cs

protected override void OnAttackReady(Unit target)
{
    OnPlayAttackSound();
    PerformAttackAnimation();
    StartCoroutine(ShootProjectile(0.4f, target));
}

private IEnumerator ShootProjectile(float delay, Unit target)
{
    yield return new WaitForSeconds(delay);

    if (CurrentState == UnitState.Dead) yield return null;

    if (target != null && target.CurrentState != UnitState.Dead)
    {
        var projectile = Instantiate(m_ProjectilePrefab, transform.position, Quaternion.identity);
        projectile.Initialize(this, target, m_AutoAttackDamage);
    }
}
```

---

## 5. Projectile — 弹射物

**文件**: `Assets/Scripts/Utils/Projectile.cs`

```csharp
public class Projectile : MonoBehaviour
{
    [SerializeField] private float m_Speed = 10f;
    [SerializeField] private bool m_EnableDynamiteRotation = false; // 炸药旋转模式

    private int m_Damage = 10;
    private Unit m_Target;
    private Unit m_Owner;  // 攻击者（防止自伤）

    public void Initialize(Unit owner, Unit target, int damage)
    {
        m_Owner = owner;
        m_Target = target;
        m_Damage = damage;
    }

    void Update()
    {
        // 目标失效则自毁
        if (m_Target == null || m_Target.CurrentState == UnitState.Dead)
        {
            Destroy(gameObject);
            return;
        }

        var direction = (m_Target.transform.position - transform.position).normalized;

        // 旋转模式
        float angle;
        if (m_EnableDynamiteRotation)
            angle = transform.eulerAngles.z + 720 * Time.deltaTime; // 自旋
        else
            angle = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg; // 朝向目标

        transform.rotation = Quaternion.Euler(0, 0, angle);
        transform.position += direction * m_Speed * Time.deltaTime;
    }

    void OnTriggerEnter2D(Collider2D other)
    {
        if (other.TryGetComponent<Unit>(out var targetUnit))
        {
            if (targetUnit == m_Target)  // 只对目标造成伤害
            {
                targetUnit.TakeDamage(m_Damage, m_Owner);
                Destroy(gameObject);
            }
        }
    }
}
```

弹射物在 `Update` 中向目标飞行，通过 `OnTriggerEnter2D` 检测命中。

---

## 6. 攻击范围检测

```csharp
// Unit.cs

protected bool IsTargetInRange(Unit target)
{
    var targetCollider = target.Collider;
    var targetClosestPoint = targetCollider.ClosestPoint(transform.position);

    return Vector3.Distance(targetClosestPoint, transform.position) <= m_AttackRange;
}
```

使用 `Collider2D.ClosestPoint` 而非 `transform.position`，使得检测基于碰撞体表面而非中心点。这对大体积单位（如建筑）更准确。

---

## 7. 伤害接收流程 (TakeDamage)

```
attacker 调用 target.TakeDamage(damage, attacker)
    │
    ├── 已死亡? → return
    │
    ├── m_CurrentHealth -= damage
    │
    ├── 无目标? → SetTarget(damager)  // 自动反击
    │
    ├── ShowTextPopup(damage, position, Red)  // 伤害数字
    │
    ├── FlashEffect(0.2s, 2次, 红色)  // 闪红（非重叠）
    │
    └── m_CurrentHealth <= 0?
        └── Die()
            ├── SetState(Dead)
            ├── 播放死亡音效
            ├── StopMovement()
            ├── RunDeadEffect()
            │   ├── Humanoid: TriggerDead() + 1.2s后Destroy
            │   └── Tower: FadeOut协程
            └── UnregisterUnit()
                └── 国王死亡 → HandleGameOver(false)
```

---

## 8. TroopsAnimator — 动画控制器

**文件**: `Assets/Scripts/TroopsAnimator.cs`

封装 Animator 参数哈希，提升性能避免字符串查找：

```csharp
public class TroopsAnimator : MonoBehaviour
{
    private Animator animator;

    // 预计算哈希值，避免运行时字符串比较
    private readonly int SpeedHash = Animator.StringToHash("Speed");
    private readonly int isBuilding = Animator.StringToHash("isBuilding");
    private readonly int Dead = Animator.StringToHash("Dead");
    private readonly int AttackHorizontal = Animator.StringToHash("AttackHorizontal");
    private readonly int isChopping = Animator.StringToHash("IsChopping");
    private readonly int IsHoldingResourceHash = Animator.StringToHash("IsHoldingResource");
    private readonly int Attack = Animator.StringToHash("Attack");
    private readonly int AttackUpHash = Animator.StringToHash("AttackUp");
    private readonly int AttackDownHash = Animator.StringToHash("AttackDown");

    public void SetRun(float currentSpeed)          => animator.SetFloat(SpeedHash, currentSpeed);
    public void IsBuilding(bool value)              => animator.SetBool(isBuilding, value);
    public void IsChopping(bool value)              => animator.SetBool(isChopping, value);
    public void TriggerAttackHorizontal()           => animator.SetTrigger(AttackHorizontal);
    public void TriggerAttack()                     => animator.SetTrigger(Attack);
    public void TriggerDead()                       => animator.SetTrigger(Dead);
    public void SetIsHoldingResourceFloat(float v)  => animator.SetFloat(IsHoldingResourceHash, v);
    public void TriggerAttackDirectional(Vector2 d)
    {
        if (d.y > 0) animator.SetTrigger(AttackUpHash);
        else         animator.SetTrigger(AttackDownHash);
    }
}
```

---

## 9. 战斗平衡关键参数

| 参数 | 默认值 | 说明 |
|------|--------|------|
| `m_AutoAttackDamage` | 7 | 每次攻击伤害 |
| `m_AutoAttackFrequency` | 1.5s | 攻击间隔 |
| `m_AutoAttackDamageDelay` | 0.5s | 近战伤害延迟（动画前摇） |
| `m_AttackRange` | 1.0 | 攻击距离 |
| `m_Health` | 100 | 生命值 |
| `m_ObjectDetectionRadius` | 3.0 | 自动索敌范围 |
| `m_UnitDetectionCheckRate` | 0.5s | 索敌检测频率 |
| `Projectile.m_Speed` | 10 | 弹射物飞行速度 |
