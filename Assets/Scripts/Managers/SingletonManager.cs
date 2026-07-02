using UnityEngine;

/// <summary>
/// 泛型单例管理器基类，为所有 Manager 提供统一的单例访问模式。
/// </summary>
public class SingletonManager<T> : MonoBehaviour where T : MonoBehaviour
{
    /// <summary>全局唯一实例的静态引用</summary>
    private static T instance;

    /// <summary>
    /// 获取单例实例。若当前不存在则查找场景中已有的实例，
    /// 若仍未找到则自动创建新的 GameObject 并挂载组件。
    /// </summary>
    public static T Instance
    {
        get
        {
            if (instance == null)
            {
                instance = FindObjectOfType<T>();
                if (instance == null)
                {
                    GameObject go = new GameObject(typeof(T).Name);
                    instance = go.AddComponent<T>();
                }
            }
            return instance;
        }
    }

    /// <summary>
    /// Awake 时初始化单例：若尚未设置实例则注册自身，
    /// 若已存在其他实例则销毁自身（保证全局唯一）。
    /// </summary>
    protected virtual void Awake()
    {
        if (instance == null)
        {
            instance = this as T;
            DontDestroyOnLoad(gameObject);
        }
        else if (instance != this)
        {
            Destroy(gameObject);
        }
    }

    //销毁时清理静态引用，防止悬空指针
    protected virtual void OnDestroy()
    {
        if (instance == this)
        {
            instance = null;
        }
    }
}
