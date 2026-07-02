using UnityEngine;

/// <summary>
/// 单位姿态枚举，定义单位在游戏中的行为模式。
/// </summary>
public enum UnitStance
{
    /// <summary>防御姿态：单位不会主动追击或进攻敌人，仅在原地防守</summary>
    Defensive,
    /// <summary>进攻姿态：单位会主动搜索范围内的敌人并发起攻击</summary>
    Offensive
}

/// <summary>
/// 单位姿态切换行动对象（ScriptableObject），继承自 ActionSO。
/// 用于在游戏中切换当前选中单位的战斗姿态（防御 / 进攻）。
/// 通过右键菜单 "HvO/Actions/UnitStanceAction" 快速创建实例。
/// </summary>
[CreateAssetMenu(fileName = "StanceAction", menuName = "HvO/Actions/UnitStanceAction")]
public class UnitStanceActionSO : ActionSO
{
    /// <summary>目标单位姿态，执行时将当前选中单位切换为此姿态</summary>
    [SerializeField] private UnitStance m_UnitStance;

    public UnitStance UnitStance => m_UnitStance;

    /// <summary>
    /// 执行姿态切换：将当前选中单位的姿态设置为该行动所配置的姿态。
    /// 若当前无选中单位则不执行任何操作。
    /// </summary>
    /// <param name="manager">游戏全局管理器</param>
    public override void Execute(GameManager manager)
    {
        if (manager.ActiveUnit != null)
        {
            manager.ActiveUnit.SetStance(this);
        }
    }
}
