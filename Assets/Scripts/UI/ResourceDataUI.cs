using UnityEngine;
using TMPro;

/// <summary>
/// 资源数据显示 UI，负责在 HUD 上显示当前金币和木材数量。
/// 由 GameManager 在资源变化时调用 UpdateResourceDisplay 刷新。
/// </summary>
public class ResourceDataUI: MonoBehaviour
{
    /// <summary>金币数量文本（TextMeshPro）</summary>
    [SerializeField] private TextMeshProUGUI m_GoldText;
    /// <summary>木材数量文本（TextMeshPro）</summary>
    [SerializeField] private TextMeshProUGUI m_WoodText;

    /// <summary>更新资源数字显示</summary>
    public void UpdateResourceDisplay(int gold, int wood)
    {
        m_GoldText.text = gold.ToString();
        m_WoodText.text = wood.ToString();
    }
}
