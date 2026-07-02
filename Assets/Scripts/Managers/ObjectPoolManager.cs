using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 全局对象池管理器
/// </summary>
public class ObjectPoolManager : SingletonManager<ObjectPoolManager>
{
    private readonly Dictionary<int, IObjectPool> m_Pools = new();

    protected override void Awake()
    {
        base.Awake();
        DontDestroyOnLoad(gameObject);
    }

    protected override void OnDestroy()
    {
        foreach(var pool in m_Pools.Values)
        {
            pool.Clear();
        }
        m_Pools.Clear();
    }

    /// <summary>
    /// 手动注册一个新的对象池
    /// </summary>
    public ObjectPool<T> RegisterPool<T>(T prefab, int defaultCapacity = 8, int maxSize = 64) where T : MonoBehaviour, IPoolable
    {
        int key = prefab.GetInstanceID();
        if(m_Pools.TryGetValue(key,out var existing))
        {
            return existing as ObjectPool<T>;
        }

        var pool = new ObjectPool<T>(prefab, transform, defaultCapacity, maxSize);

        m_Pools[key] = pool;
        return pool;
    }

    /// <summary>
    /// 根据预制体获取对应的对象池
    /// </summary>
    public ObjectPool<T> GetPool<T>(T prefab) where T : MonoBehaviour, IPoolable
    {
        m_Pools.TryGetValue(prefab.GetInstanceID(), out var pool);
        return pool as ObjectPool<T>;
    }

    /// <summary>
    /// 从池获取对象，池不存在则自动注册
    /// </summary>
    public T Get<T>(T prefab) where T : MonoBehaviour, IPoolable
    {
        var pool = GetPool(prefab) ?? RegisterPool<T>(prefab);
        return pool.Get();
    }

    /// <summary>
    /// 归还对象到池中
    /// 如果找不到对应的池子，则降级为直接销毁该对象
    /// </summary>
    public void Release<T>(T obj) where T : MonoBehaviour, IPoolable
    {
        if (obj == null) return;

        var pool = GetPool(obj);
        // 如果找到了对应的池子
        if (pool != null)
        {
            // 调用池子的 Release 方法将对象回收
            pool.Release(obj);
        }
        else
        {
            // 如果没找到池子，打印警告日志
            Debug.LogWarning(
                $"[ObjectPoolManager] No pool found for {obj.name}, destroying."
            );
            // 降级处理：直接将对象从内存中销毁，防止内存泄漏
            Destroy(obj.gameObject);
        }
    }

    /// <summary>
    /// 预热指定预制体的对象池（提前生成对象，避免运行时卡顿）
    /// </summary>
    /// <param name="prefab">预制体</param>
    /// <param name="count">需要预热的数量</param>
    public void Prewarm<T>(T prefab, int count) where T : MonoBehaviour, IPoolable
    {
        // 注册池子，并将默认容量设为 count，最大容量设为 count 的两倍
        var pool = RegisterPool<T>(prefab, count, count * 2);
        // 调用池子的 Prewarm 方法，提前生成对象
        pool.Prewarm(count);
    }
}
