using UnityEngine;

/// <summary>
/// 行动对象的抽象基类（ScriptableObject）。
/// 所有具体行动（建造、训练、姿态切换等）均派生自此基类。
/// 提供图标、名称、唯一标识符等通用属性，定义抽象执行方法供子类实现。
/// </summary>
public abstract class ActionSO : ScriptableObject
{
    /// <summary>行动的图标，用于 UI 按钮或菜单中显示</summary>
    public Sprite Icon;
    /// <summary>行动的名称，用于 UI 文本标签或工具提示中展示</summary>
    public string ActionName;
    /// <summary>全局唯一标识符，用于数据序列化与逻辑索引，默认自动生成 GUID</summary>
    public string Guid = System.Guid.NewGuid().ToString();

    /// <summary>
    /// 执行当前行动的核心逻辑，由派生类根据具体行为实现。
    /// </summary>
    /// <param name="manager">游戏全局管理器，提供执行行动所需的上下文与接口</param>
    public abstract void Execute(GameManager manager);
}
