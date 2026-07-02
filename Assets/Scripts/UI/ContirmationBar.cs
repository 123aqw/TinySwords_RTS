using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

/// <summary>
/// 确认栏 UI 组件，用于建造/训练确认界面。
/// 显示资源需求、确认/取消按钮，支持动态绑定回调。
/// Disable 时自动清理所有按钮监听。
/// </summary>
public class ContirmationBar: MonoBehaviour
{
    /// <summary>资源需求显示子组件</summary>
    [SerializeField] private ResourceRequirementsDisplay m_ResourceDisplay;
    /// <summary>确认按钮</summary>
    [SerializeField] private Button m_ConfirmButton;
    /// <summary>取消按钮</summary>
    [SerializeField] private Button m_CancelButton;

    /// <summary>组件禁用时取消所有按钮监听</summary>
    private void OnDisable()
    {
        UnsubscribeAll();
    }

    /// <summary>显示确认栏并初始化资源需求显示</summary>
    public void Show(int gold, int wood)
    {
        gameObject.SetActive(true);
        m_ResourceDisplay.Show(gold, wood);
    }

    /// <summary>隐藏确认栏</summary>
    public void Hide()
    {
        gameObject.SetActive(false);
    }

    /// <summary>更新资源需求的颜色状态（绿色=足够，红色=不足）</summary>
    public void UpdateRequirementsUI(int gold, int wood)
    {
        m_ResourceDisplay.UpdateColorRequirements(gold, wood);
    }

    /// <summary>
    /// 绑定确认和取消的回调函数。先清理旧监听再绑定新监听。
    /// </summary>
    /// <param name="onConfirm">确认按钮点击回调</param>
    /// <param name="onCancel">取消按钮点击回调</param>
    public void SetupHooks(UnityAction onConfirm, UnityAction onCancel)
    {
        UnsubscribeAll();

        m_ConfirmButton.onClick.AddListener(onConfirm);
        m_CancelButton.onClick.AddListener(onCancel);
    }

    /// <summary>移除确认和取消按钮的所有监听器</summary>
    private void UnsubscribeAll()
    {
        m_ConfirmButton.onClick.RemoveAllListeners();
        m_CancelButton.onClick.RemoveAllListeners();
    }
}
