/// <summary>
/// 可被对象池回收的接口 (IPoolable)
/// 任何需要放入对象池中复用的物体（如子弹、特效、敌人等）都必须实现此接口，
/// 以便在取出和归还时能够正确地初始化和重置状态。
/// </summary>
public interface IPoolable
{
    /// <summary>
    /// 从池中取出时调用，替代 Awake/Start 的初始化职责
    /// </summary>
    void OnSpawn();

    /// <summary>
    /// 归还池时调用，重置状态、取消协程、清除引用
    /// </summary>
    void OnDespawn();
}
