/// <summary>
/// 对象池基础接口 (IObjectPool)
/// </summary>
public interface IObjectPool 
{
    /// <summary>
    /// 获取当前正在被使用（已借出且未归还）的对象数量。
    /// 通常用于调试或性能监控，判断当前并发使用的资源压力。
    /// </summary>
    int ActiveCount { get; }

    /// <summary>
    /// 获取当前处于空闲状态（可用/待命）的对象数量。
    /// 如果此值为 0 且需要新对象，说明池子可能面临扩容或等待回收的压力。
    /// </summary>
    int AvailableCount { get; }

    /// <summary>
    /// 获取对象池允许容纳的最大对象数量上限。
    /// 达到此上限后，若继续请求对象，通常会直接实例化新对象而不放入池中，
    /// 或者根据策略阻塞/拒绝请求。
    /// </summary>
    int MaxSize { get; }

    /// <summary>
    /// 修剪/缩减对象池。
    /// 清理掉超出一定阈值或长时间未被使用的多余空闲对象，
    /// 以释放内存，防止池子在高峰期过后依然占用大量内存。
    /// </summary>
    void Tirm();

    /// <summary>
    /// 清空对象池。
    /// 彻底销毁池内所有的空闲对象，并将活跃计数重置。
    /// 通常在场景切换、关卡结束或游戏重启时调用，以确保内存完全释放。
    /// </summary>
    void Clear();
}
