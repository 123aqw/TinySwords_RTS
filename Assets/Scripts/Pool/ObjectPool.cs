using System;
using System.Collections;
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

    public ObjectPool(T prefab, Transform parent, int defaultCapacity = 8, int maxSize = 64)
    {
        m_Prefab = prefab ? prefab : throw new ArgumentNullException(nameof(prefab));
        m_DefaultCapacity = Mathf.Max(1, defaultCapacity);
        m_MaxSize = Mathf.Max(defaultCapacity, maxSize);
        m_Container = new GameObject($"[Pool] {prefab.name}").transform;
        m_Container.SetParent(parent);
        m_Container.gameObject.SetActive(false);

        Prewarm(m_DefaultCapacity);
    }

    public T Get()
    {
        PurgeNulls();

        T obj = null;

        while (m_Available.Count > 0)
        {
            obj = m_Available.Dequeue();
            if(obj.name != null)
            {
                break;
            }
            obj = null;
        }

        if(obj == null)
        {
            // 检查当前活跃对象 + 空闲对象总数是否小于最大容量
            if (m_Available.Count + m_ActiveSet.Count < m_MaxSize)
            {
                obj = CreateNew();
                obj.gameObject.SetActive(false);
            }
            else
            {
                // 达到上限，打印警告并返回 null，由调用方决定如何处理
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

    /// <summary>
    /// 将对象归还到池中。如果对象已经在池中（重复回收），会被静默忽略
    /// </summary>
    public void Release(T obj)
    {
        if (obj == null) return;
        if (!m_ActiveSet.Remove(obj)) return;
        obj.OnDespawn();
        // 强制停止该对象上所有的协程，防止回收后协程还在后台运行
        obj.StopAllCoroutines();
        //隐藏对象
        obj.gameObject.SetActive(false);
        // 将其放入池子容器中，worldPositionStays: false 表示直接跟随父节点坐标（通常设为 0,0,0）
        obj.transform.SetParent(m_Container, worldPositionStays: false);
        // 加入可用队列，等待下次被 Get() 取出
        m_Available.Enqueue(obj);
    }

    /// <summary>
    /// 清空：销毁池中所有对象（包括正在使用的和空闲的）
    /// </summary>
    public void Clear()
    {
        // 销毁所有活跃对象
        foreach (var obj in m_ActiveSet)
        {
            if (obj != null) UnityEngine.Object.Destroy(obj.gameObject);
        }
        m_ActiveSet.Clear();

        // 销毁所有空闲对象
        while (m_Available.Count > 0)
        {
            var obj = m_Available.Dequeue();
            if (obj != null) UnityEngine.Object.Destroy(obj.gameObject);
        }
    }

    /// <summary>
    /// 实现 IDisposable 接口，支持 using 语法自动清理
    /// </summary>
    public void Dispose()
    {
        Clear();
    }

    /// <summary>
    /// 修剪：将池中空闲对象数量缩减至默认容量，释放多余内存
    /// </summary>
    public void Tirm()
    {
        while (m_Available.Count > m_DefaultCapacity)
        {
            var obj = m_Available.Dequeue();
            if (obj != null) UnityEngine.Object.Destroy(obj.gameObject);
        }
    }

    /// <summary>
    /// 预热：提前生成指定数量的对象放入池中
    /// </summary>
    public void Prewarm(int count)
    {
        // 计算还需要生成多少个对象
        int needed = count - m_Available.Count;
        for (int i = 0; i < needed; i++)
        {
            var obj = CreateNew();
            obj.gameObject.SetActive(false);
            m_Available.Enqueue(obj);
        }
    }

    /// <summary>
    /// 内部方法：根据预制体实例化一个新对象
    /// </summary>
    private T CreateNew()
    {
        var instance = UnityEngine.Object.Instantiate(m_Prefab);
        instance.name = m_Prefab.name;
        return instance;
    }

    /// <summary>
    /// 清理队列中已被外部意外 Destroy 的空引用
    /// 因为 Queue 不支持直接遍历删除，所以采用“出队再入队”的方式过滤
    /// </summary>
    private void PurgeNulls()
    {
        int count = m_Available.Count;
        for (int i = 0; i < count; i++)
        {
            var obj = m_Available.Dequeue();
            // 如果对象不为空（没有被外部销毁），则重新放回队列
            if (obj != null)
            {
                m_Available.Enqueue(obj);
            }
            // 如果为空，则直接丢弃（不重新入队），从而实现了清理
        }
    }
}
