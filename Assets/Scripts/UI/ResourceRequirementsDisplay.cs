using TMPro;
using UnityEngine;

/// <summary>
/// 资源需求显示组件，用于建造/训练确认时显示所需资源数值。
/// 根据当前玩家资源量自动切换颜色：充足为绿色，不足为红色。
/// </summary>
public class ResourceRequirementsDisplay: MonoBehaviour
{
    /// <summary>所需金币文本</summary>
    [SerializeField] private TextMeshProUGUI m_GoldText;
    /// <summary>所需木材文本</summary>
    [SerializeField] private TextMeshProUGUI m_WoodText;

    /// <summary>显示资源需求数值并根据当前资源更新颜色</summary>
    public void Show(int reqGold, int reqWood)
    {
        m_GoldText.text = reqGold.ToString();
        m_WoodText.text = reqWood.ToString();
        UpdateColorRequirements(reqGold, reqWood);
    }

    /// <summary>
    /// 根据 GameManager 当前资源量更新文本颜色。
    /// 资源足够显示绿色，不足显示红色。
    /// </summary>
    public void UpdateColorRequirements(int reqGold, int reqWood)
    {
        var greenColor = new Color(0, 0.8f, 0, 1f);
        m_GoldText.color = GameManager.Instance.Gold >= reqGold ? greenColor : Color.red;
        m_WoodText.color = GameManager.Instance.Wood >= reqWood ? greenColor : Color.red;
    }
}
