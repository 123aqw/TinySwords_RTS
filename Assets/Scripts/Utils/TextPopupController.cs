using UnityEngine;

/// <summary>
/// 文字弹窗生成控制器，作为 TextPopup 的工厂。
/// 负责实例化预制体、设置位置和文字内容。
/// 由 GameManager.ShowTextPopup 间接调用。
/// </summary>
public class TextPopupController: MonoBehaviour
{
    /// <summary>TextPopup 预制体</summary>
    [SerializeField] private TextPopup m_TextPopupPrefab;

    /// <summary>
    /// 在指定世界坐标生成一个浮动文字弹窗。
    /// </summary>
    /// <param name="text">显示的文字内容</param>
    /// <param name="position">世界坐标位置</param>
    /// <param name="color">文字颜色</param>
    public void Spawn(string text, Vector3 position, Color color)
    {
        var textPopup = Instantiate(m_TextPopupPrefab);

        textPopup.transform.position = position;
        textPopup.SetText(text, color);
    }
}
