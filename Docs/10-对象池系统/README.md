# 10 - 对象池系统

## 当前项目的实例化 / 销毁热点

分析现有代码，以下对象在运行时频繁执行 `Instantiate` / `Destroy`：

| 对象 | 创建位置 | 触发频率 | 影响 |
|------|----------|----------|------|
| `TextPopup` | `TextPopupController.Spawn()` | 每次伤害/采集数字 | **极高** — 战斗密集时每秒数十次 |
| `Projectile` | `RangerUnit` / `EnemyRangerUnit` / `TowerUnit` | 每次远程攻击 | **高** — 远程单位 + 防御塔 |
| `PointToClick` | `GameManager.DisplayClickEffect()` | 每次点击操作 | **中** — RTS 操作频繁 |
| `ParticleSystem` | `BuildingProcess` 构造 | 每次建造 | **低** — 建造频率不高 |
| 敌方单位 | `EnemySpawner.Spawn()` | 每波次生成 | **中** — 适合波次间复用 |
| 友方单位 | `GameManager.FinalizeUnitTraining()` | 训练时 | **低** — 训练频率低 |

---

## 对象池系统设计

### 核心类结构

```
ObjectPoolManager (SingletonManager)       ← 全局入口，管理所有子池
    │
    └── ObjectPool<T> (泛型池)              ← 单一预制体类型的池
        ├── Queue<T> m_Available            ← 空闲对象队列
        ├── HashSet<T> m_ActiveSet          ← 活跃对象集合（防双回收）
        └── Transform m_Container           ← 场景层级整理

T : MonoBehaviour + IPoolable              ← 池化对象须实现的接口
    ├── OnSpawn()                           ← 从池中取出时初始化
    └── OnDespawn()                         ← 归还池时重置
```

### IPoolable 接口

```csharp
public interface IPoolable
{
    /// <summary>从池中取出时调用，替代 Awake/Start 的初始化职责</summary>
    void OnSpawn();

    /// <summary>归还池时调用，重置状态、取消协程、清除引用</summary>
    void OnDespawn();
}
```

设计原则：`Awake` / `Start` 只在 `Instantiate` 时执行一次，`OnSpawn` / `OnDespawn` 在每次取出/归还时执行，承担"每生命周期重置"的职责。

---

## 商用级完整实现

### IObjectPool — 非泛型池接口

```csharp
// Assets/Scripts/Utils/IObjectPool.cs

public interface IObjectPool
{
    int ActiveCount { get; }
    int AvailableCount { get; }
    int MaxSize { get; }
    void Trim();
    void Clear();
}
```

### ObjectPool<T> — 泛型对象池

```csharp
// Assets/Scripts/Utils/ObjectPool.cs

using System;
using System.Collections.Generic;
using UnityEngine;

public class ObjectPool<T> : IObjectPool, IDisposable where T : MonoBehaviour, IPoolable
{
    private readonly T m_Prefab;
    private readonly Transform m_Container;
    private readonly int m_DefaultCapacity;
    private readonly int m_MaxSize;
    private readonly Queue<T> m_Available = new();
    private readonly HashSet<T> m_ActiveSet = new();

    public int ActiveCount => m_ActiveSet.Count;
    public int AvailableCount => m_Available.Count;
    public int MaxSize => m_MaxSize;

    // containerName: 自定义容器节点名，null 则使用 "[Pool] {prefab.name}"
    public ObjectPool(T prefab, Transform parent, int defaultCapacity = 8, int maxSize = 64,
        string containerName = null)
    {
        m_Prefab = prefab ? prefab : throw new ArgumentNullException(nameof(prefab));
        m_DefaultCapacity = Mathf.Max(1, defaultCapacity);
        m_MaxSize = Mathf.Max(m_DefaultCapacity, maxSize);

        string name = containerName ?? $"[Pool] {prefab.name}";
        m_Container = new GameObject(name).transform;
        m_Container.SetParent(parent);
        m_Container.gameObject.SetActive(false);

        Prewarm(m_DefaultCapacity);
    }

    /// <summary>从池中获取一个可用对象，池满时返回 null</summary>
    public T Get()
    {
        PurgeNulls();

        T obj = null;

        while (m_Available.Count > 0)
        {
            obj = m_Available.Dequeue();
            if (obj != null) break;
            obj = null;
        }

        if (obj == null)
        {
            if (m_ActiveSet.Count + m_Available.Count < m_MaxSize)
            {
                obj = CreateNew();
                obj.gameObject.SetActive(false);
            }
            else
            {
                Debug.LogWarning(
                    $"[ObjectPool<{typeof(T).Name}>] Pool exhausted (max={m_MaxSize})."
                );
                return null;
            }
        }

        obj.transform.SetParent(null, worldPositionStays: true);
        obj.gameObject.SetActive(true);
        obj.OnSpawn();
        m_ActiveSet.Add(obj);
        return obj;
    }

    /// <summary>将对象归还池。重复回收会被静默忽略</summary>
    public void Release(T obj)
    {
        if (obj == null) return;
        if (!m_ActiveSet.Remove(obj)) return;   // 已在池中，跳过

        obj.OnDespawn();
        obj.StopAllCoroutines();
        obj.gameObject.SetActive(false);
        obj.transform.SetParent(m_Container, worldPositionStays: false);
        m_Available.Enqueue(obj);
    }

    public void Prewarm(int count)
    {
        int needed = count - m_Available.Count;
        for (int i = 0; i < needed; i++)
        {
            var obj = CreateNew();
            obj.gameObject.SetActive(false);
            m_Available.Enqueue(obj);
        }
    }

    public void Trim()
    {
        while (m_Available.Count > m_DefaultCapacity)
        {
            var obj = m_Available.Dequeue();
            if (obj != null) UnityEngine.Object.Destroy(obj.gameObject);
        }
    }

    public void Clear()
    {
        foreach (var obj in m_ActiveSet)
        {
            if (obj != null) UnityEngine.Object.Destroy(obj.gameObject);
        }
        m_ActiveSet.Clear();

        while (m_Available.Count > 0)
        {
            var obj = m_Available.Dequeue();
            if (obj != null) UnityEngine.Object.Destroy(obj.gameObject);
        }
    }

    public void Dispose() => Clear();

    private T CreateNew()
    {
        var instance = UnityEngine.Object.Instantiate(m_Prefab);
        instance.name = m_Prefab.name;
        return instance;
    }

    /// <summary>清理队列中已被外部 Destroy 的空引用</summary>
    private void PurgeNulls()
    {
        int count = m_Available.Count;
        for (int i = 0; i < count; i++)
        {
            var obj = m_Available.Dequeue();
            if (obj != null)
                m_Available.Enqueue(obj);
        }
    }
}
```

### ObjectPoolManager — 全局管理器

```csharp
// Assets/Scripts/Managers/ObjectPoolManager.cs

using System.Collections.Generic;
using UnityEngine;

public class ObjectPoolManager : SingletonManager<ObjectPoolManager>
{
    // key = prefab.GetInstanceID() —— 避免同名预制体冲突
    private readonly Dictionary<int, IObjectPool> m_Pools = new();

    protected override void Awake()
    {
        base.Awake();
        DontDestroyOnLoad(gameObject);
    }

    void OnDestroy()
    {
        foreach (var pool in m_Pools.Values)
            pool.Clear();
        m_Pools.Clear();
    }

    // customParent: 容器挂载的父节点，null 则挂在 ObjectPoolManager 下
    // containerName: 自定义容器节点名，null 则自动命名为 "[Pool] {prefab.name}"
    public ObjectPool<T> RegisterPool<T>(
        T prefab,
        Transform customParent = null,
        int defaultCapacity = 8,
        int maxSize = 64,
        string containerName = null
    ) where T : MonoBehaviour, IPoolable
    {
        int key = prefab.GetInstanceID();

        if (m_Pools.TryGetValue(key, out var existing))
            return existing as ObjectPool<T>;

        Transform parent = customParent ? customParent : transform;
        var pool = new ObjectPool<T>(prefab, parent, defaultCapacity, maxSize, containerName);
        m_Pools[key] = pool;
        return pool;
    }

    public ObjectPool<T> GetPool<T>(T prefab) where T : MonoBehaviour, IPoolable
    {
        m_Pools.TryGetValue(prefab.GetInstanceID(), out var pool);
        return pool as ObjectPool<T>;
    }

    /// <summary>从池获取对象，池不存在则自动注册</summary>
    public T Get<T>(T prefab) where T : MonoBehaviour, IPoolable
    {
        var pool = GetPool(prefab) ?? RegisterPool<T>(prefab);
        return pool.Get();
    }

    /// <summary>归还对象。池不存在则降级为 Destroy</summary>
    public void Release<T>(T obj) where T : MonoBehaviour, IPoolable
    {
        if (obj == null) return;

        var pool = GetPool(obj);
        if (pool != null)
        {
            pool.Release(obj);
        }
        else
        {
            Debug.LogWarning(
                $"[ObjectPoolManager] No pool found for {obj.name}, destroying."
            );
            Destroy(obj.gameObject);
        }
    }

    public void Prewarm<T>(T prefab, int count) where T : MonoBehaviour, IPoolable
    {
        var pool = RegisterPool<T>(prefab, count, count * 2);
        pool.Prewarm(count);
    }
}
```

### 使用示例：容器命名 + 自定义父节点组合

```csharp
// ===== 最简用法：一行默认注册 =====
ObjectPoolManager.Instance.RegisterPool(arrowPrefab);
// → 容器名 "[Pool] Arrow"，挂在 ObjectPoolManager 下

// ===== 自定义容器名 =====
ObjectPoolManager.Instance.RegisterPool(
    arrowPrefab,
    containerName: "Projectile_Arrow"
);
// → 容器名 "Projectile_Arrow"

// ===== 自定义父节点 + 容器名 =====
Transform projectileRoot = GameObject.Find("Battle/Pools/Projectiles").transform;
ObjectPoolManager.Instance.RegisterPool(
    arrowPrefab,
    customParent: projectileRoot,
    containerName: "Arrow_Pool"
);
// → 容器名 "Arrow_Pool"，挂在 Battle/Pools/Projectiles 下

// ===== 预热 =====
ObjectPoolManager.Instance.Prewarm(arrowPrefab, 20);
```

场景层级效果：

```
场景
├── ObjectPoolManager
│   ├── [Pool] Arrow          ← RegisterPool(arrowPrefab) 默认
│   └── [Pool] TextPopup      ← 默认
└── Battle
    └── Pools
        └── Projectiles
            └── Arrow_Pool     ← RegisterPool(arrowPrefab, projectileRoot, name:"Arrow_Pool")
```

参数表：

| 参数 | 默认值 | 作用 |
|------|--------|------|
| `prefab` | (必传) | 预制体引用 |
| `customParent` | `null` → 挂 ObjectPoolManager 下 | 池容器挂载到哪个 Transform |
| `defaultCapacity` | `8` | 初始预热数量 |
| `maxSize` | `64` | 池容量上限 |
| `containerName` | `null` → `"[Pool] {prefab.name}"` | 自定义容器 GameObject 名 |

---

## 商用级安全防护清单

以下是在原始简易版上逐一补上的 7 个防护点：

| # | 隐患 | 严重度 | 修复方案 |
|---|------|--------|----------|
| 1 | `prefab.name` 做 key，同名预制体冲突 | **高** | 改用 `prefab.GetInstanceID()`，每个预制体资源全局唯一 |
| 2 | `Dictionary<string, object>` 值类型装箱 | **中** | 抽取 `IObjectPool` 接口，字典值类型改为接口引用 |
| 3 | 池中对象被外部 Destroy，Get() 返回空引用 | **高** | Dequeue 后 null 校验 + `PurgeNulls()` 清理僵尸条目 |
| 4 | 同一对象被 Release 两次，ActiveCount 变负 | **中** | `HashSet<T> m_ActiveSet` 做去重判断，重复回收静默忽略 |
| 5 | 协程/延迟回调残留，归还后仍在修改状态 | **高** | `Release()` 中强制 `obj.StopAllCoroutines()`；`OnDespawn()` 各组件清理自身引用 |
| 6 | ParticleSystem 回收后 `IsAlive()` 误判 | **中** | `OnDespawn` 中调用 `ps.Stop(true, StopEmittingAndClear)` 彻底清空残留粒子 |
| 7 | 场景切换/Manager 销毁时不清理池 | **低** | `OnDestroy` 遍历所有池调用 `Clear()` 释放资源 |

---

## 集成改造：逐个系统

### 改造 1：TextPopup（优先）

**Step 1** — 实现 IPoolable：

```csharp
public class TextPopup : MonoBehaviour, IPoolable
{
    private float m_ElapsedTime;

    public void OnSpawn()
    {
        m_ElapsedTime = 0;
    }

    public void OnDespawn()
    {
        m_Text.text = "";
        m_Text.color = Color.white;
        m_Text.fontSize = 36f;  // 恢复默认字号
    }

    void Update()
    {
        m_ElapsedTime += Time.unscaledDeltaTime;
        var normalizedTime = m_ElapsedTime / m_Duration;

        if (normalizedTime >= 1)
        {
            ObjectPoolManager.Instance.Release(this);  // 归还，不再 Destroy
            return;
        }

        // ... 动画逻辑不变 ...
    }
}
```

**Step 2** — 改造 TextPopupController.Spawn：

```csharp
public void Spawn(string text, Vector3 position, Color color)
{
    var textPopup = ObjectPoolManager.Instance.Get(m_TextPopupPrefab);
    if (textPopup == null) return;   // 池枯竭，丢弃

    textPopup.transform.position = position;
    textPopup.SetText(text, color);
}
```

### 改造 2：Projectile

**Step 1** — 实现 IPoolable：

```csharp
public class Projectile : MonoBehaviour, IPoolable
{
    public void OnSpawn() { /* Initialize 已承担初始化 */ }

    public void OnDespawn()
    {
        m_Target = null;
        m_Owner = null;
        m_Damage = 0;
    }

    void Update()
    {
        if (m_Target == null || m_Target.CurrentState == UnitState.Dead)
        {
            ObjectPoolManager.Instance.Release(this);  // 归还
            return;
        }
        // ... 飞行逻辑 ...
    }

    void OnTriggerEnter2D(Collider2D other)
    {
        if (other.TryGetComponent<Unit>(out var targetUnit) && targetUnit == m_Target)
        {
            targetUnit.TakeDamage(m_Damage, m_Owner);
            ObjectPoolManager.Instance.Release(this);  // 命中归还
        }
    }
}
```

**Step 2** — 改造 RangerUnit.ShootProjectile：

```csharp
private IEnumerator ShootProjectile(float delay, Unit target)
{
    yield return new WaitForSeconds(delay);

    if (CurrentState == UnitState.Dead) yield break;

    if (target != null && target.CurrentState != UnitState.Dead)
    {
        var projectile = ObjectPoolManager.Instance.Get(m_ProjectilePrefab);
        if (projectile == null) yield break;
        projectile.transform.position = transform.position;
        projectile.transform.rotation = Quaternion.identity;
        projectile.Initialize(this, target, m_AutoAttackDamage);
    }
}
```

TowerUnit、EnemyRangerUnit 同理。

### 改造 3：PointToClick

```csharp
public class PointToClick : MonoBehaviour, IPoolable
{
    private float m_Timer;
    private float m_FreqTimer;

    public void OnSpawn()
    {
        m_Timer = 0;
        m_FreqTimer = 0;
        transform.localScale = m_InitialScale;
        m_SpriteRenderer.color = Color.white;
    }

    public void OnDespawn() { }

    void Update()
    {
        // ... 动画逻辑 ...
        if (m_Timer >= m_Duration)
        {
            ObjectPoolManager.Instance.Release(this);
        }
    }
}
```

GameManager.DisplayClickEffect 改为池化获取：

```csharp
private void DisplayClickEffect(Vector2 worldPoint, ClickType clickType)
{
    PointToClick prefab = clickType switch
    {
        ClickType.Move   => m_PointToMovePrefab,
        ClickType.Build  => m_PointToBuildPrefab,
        ClickType.Attack => m_PointToAttackPrefab,
        ClickType.Chop   => m_PointToChopPrefab,
        _ => null
    };

    if (prefab == null) return;

    var effect = ObjectPoolManager.Instance.Get(prefab);
    if (effect != null) effect.transform.position = worldPoint;
}
```

### 改造 4：ParticleSystem（特殊处理）

```csharp
// 建议用一个薄封装
public class PooledParticle : MonoBehaviour, IPoolable
{
    [SerializeField] private ParticleSystem m_ParticleSystem;

    public void OnSpawn()
    {
        var main = m_ParticleSystem.main;
        main.playOnAwake = false;
    }

    public void OnDespawn()
    {
        m_ParticleSystem.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
    }

    // 播放完成后自动回收
    void Update()
    {
        if (!m_ParticleSystem.isPlaying)
        {
            ObjectPoolManager.Instance.Release(this);
        }
    }
}
```

---

## 接入步骤

```
1. 创建脚本文件
   Assets/Scripts/Utils/IPoolable.cs
   Assets/Scripts/Utils/IObjectPool.cs
   Assets/Scripts/Utils/ObjectPool.cs
   Assets/Scripts/Managers/ObjectPoolManager.cs

2. 场景准备
   在层级中创建空 GameObject → 挂载 ObjectPoolManager 脚本
   （或依赖 SingletonManager 自动创建，但推荐手动放入场景）

3. 逐组件改造（按优先级）
   ├── TextPopup       → 实现 IPoolable，Destroy → Release
   ├── Projectile      → 实现 IPoolable，Destroy → Release
   ├── PointToClick    → 实现 IPoolable，Destroy → Release
   └── ParticleSystem  → 封装 PooledParticle（可选）

4. 修改调用方
   Instantiate(prefab)  → ObjectPoolManager.Instance.Get(prefab)
   Destroy(gameObject)  → ObjectPoolManager.Instance.Release(this)

5. 预热（在 GameManager.Start 中）
   ObjectPoolManager.Instance.Prewarm(m_TextPopupPrefab, 20);
   ObjectPoolManager.Instance.Prewarm(m_ProjectilePrefab, 10);
```

---

## 性能收益预估

以一场战斗 60 秒、每秒 3 次远程攻击 + 每击 1 个 TextPopup 为例：

| 指标 | 未池化 | 池化后 |
|------|--------|--------|
| Instantiate 调用 | ~540 次 | ~20 次（预热后不再创建） |
| Destroy 调用 | ~540 次 | 0 次 |
| GC Alloc（估算） | ~2-5 MB | 接近 0 |
| 战斗帧率波动 | 每波次有尖刺 | 平滑 |
