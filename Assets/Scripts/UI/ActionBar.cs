using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

/// <summary>
/// 操作栏 UI 组件，管理单位选中后显示的操作按钮列表。
/// 支持动态注册/清除 ActionButton、按钮聚焦（键盘快捷键）、显示/隐藏。
/// 通过修改背景图透明度实现显示/隐藏（避免反复 SetActive 的开销）。
/// </summary>
public class ActionBar: MonoBehaviour
{
    /// <summary>操作栏背景图片（通过修改其 Color 控制显示/隐藏）</summary>
    [SerializeField] private Image m_BackgroundImage;
    /// <summary>操作按钮预制体</summary>
    [SerializeField] private ActionButton m_ActionButtonPrefab;

    /// <summary>背景的原始颜色（用于恢复显示）</summary>
    private Color m_OriginalBackgroundColor;
    /// <summary>当前活跃的操作按钮列表</summary>
    private List<ActionButton> m_ActionButtons = new();

    private void Awake()
    {
        m_OriginalBackgroundColor = m_BackgroundImage.color;
    }

    /// <summary>
    /// 注册一个操作按钮：实例化预制体、设置图标和点击回调。
    /// </summary>
    /// <param name="icon">按钮显示的图标精灵</param>
    /// <param name="action">按钮点击时执行的 UnityAction 回调</param>
    public void RegisterAction(Sprite icon, UnityAction action)
    {
        var actionButton = Instantiate(m_ActionButtonPrefab, transform);
        actionButton.Init(icon, action);
        m_ActionButtons.Add(actionButton);
    }

    /// <summary>清除所有操作按钮：倒序遍历销毁 GameObject 并移除引用</summary>
    public void ClearActions()
    {
        for (int i = m_ActionButtons.Count - 1; i >= 0; i--)
        {
            Destroy(m_ActionButtons[i].gameObject);
            m_ActionButtons.RemoveAt(i);
        }
    }

    /// <summary>
    /// 聚焦第 idx 个按钮（键盘快捷键触发时高亮）。
    /// 先取消所有按钮的聚焦状态，再设置目标按钮为聚焦。
    /// </summary>
    public void FocusAction(int idx)
    {
        if (idx < 0 || idx >= m_ActionButtons.Count) return;

        foreach(var button in m_ActionButtons)
        {
            button.Unfocus();
        }

        m_ActionButtons[idx].Focus();
    }

    /// <summary>显示操作栏：恢复背景原始颜色</summary>
    public void Show()
    {
        m_BackgroundImage.color = m_OriginalBackgroundColor;
    }

    /// <summary>隐藏操作栏：将背景颜色 Alpha 设为 0</summary>
    public void Hide()
    {
        m_BackgroundImage.color = new Color(0, 0, 0, 0);
    }
}
