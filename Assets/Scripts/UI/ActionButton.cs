using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

/// <summary>
/// 操作按钮组件，代表 ActionBar 中的单个操作按钮。
/// 支持图标显示、点击回调绑定、聚焦/取消聚焦的精灵切换。
/// </summary>
public class ActionButton: MonoBehaviour
{
    /// <summary>按钮图标 Image</summary>
    [SerializeField] private Image m_IconImage;
    /// <summary>按钮 Button 组件</summary>
    [SerializeField] private Button m_Button;
    /// <summary>按钮背景 Image（用于聚焦状态切换）</summary>
    [SerializeField] private Image m_ButtonImage;
    /// <summary>按钮聚焦时显示的背景精灵</summary>
    [SerializeField] private Sprite m_ButtonFocusedSprite;
    /// <summary>按钮默认状态的背景精灵</summary>
    [SerializeField] private Sprite m_ButtonDefaultSprite;

    /// <summary>销毁时清理所有绑定的监听器，防止内存泄漏</summary>
    private void OnDestroy()
    {
        m_Button.onClick.RemoveAllListeners();
    }

    /// <summary>
    /// 初始化按钮：设置图标精灵并绑定点击回调。
    /// </summary>
    /// <param name="icon">显示的图标精灵</param>
    /// <param name="action">点击时执行的 UnityAction</param>
    public void Init(Sprite icon, UnityAction action)
    {
        m_IconImage.sprite = icon;
        m_Button.onClick.AddListener(action);
    }

    /// <summary>设置按钮为聚焦状态（切换为高亮精灵）</summary>
    public void Focus()
    {
        m_ButtonImage.sprite = m_ButtonFocusedSprite;
    }

    /// <summary>取消按钮聚焦状态（恢复默认精灵）</summary>
    public void Unfocus()
    {
        m_ButtonImage.sprite = m_ButtonDefaultSprite;
    }
}
