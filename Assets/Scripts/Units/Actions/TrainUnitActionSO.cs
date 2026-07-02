using UnityEngine;

/// <summary>
/// 训练单位行动对象（ScriptableObject），继承自 ActionSO。
/// 用于在游戏中训练并生成新的单位。包含单位预制体引用以及训练所需的资源消耗配置。
/// 通过右键菜单 "HvO/Actions/TrainUnitAction" 快速创建实例。
/// </summary>
[CreateAssetMenu(fileName = "TrainUnitAction", menuName = "HvO/Actions/TrainUnitAction")]
public class TrainUnitActionSO : ActionSO
{
    /// <summary>待训练单位的预制体，训练完成后实例化到游戏世界中</summary>
    [SerializeField] private Unit m_UnitPrefab;
    /// <summary>训练所需的黄金数量</summary>
    [SerializeField] private int m_GoldCost;
    /// <summary>训练所需的木材数量</summary>
    [SerializeField] private int m_WoodCost;

    public Unit UnitPrefab => m_UnitPrefab;
    public int GoldCost => m_GoldCost;
    public int WoodCost => m_WoodCost;

    /// <summary>
    /// 执行训练行动：通知 GameManager 启动单位训练流程。
    /// </summary>
    /// <param name="manager">游戏全局管理器</param>
    public override void Execute(GameManager manager)
    {
        manager.StartUnitTrainProcess(this);
    }
}
