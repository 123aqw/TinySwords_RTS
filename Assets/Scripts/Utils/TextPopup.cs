using TMPro;
using UnityEngine;

/// <summary>
/// 浮动文字弹窗组件，用于显示资源获取、伤害数字等临时提示。
/// 使用多个 AnimationCurve 控制字体大小、偏移量、透明度的动画变化，
/// 生命周期结束后自动销毁。
/// 使用 unscaledDeltaTime 保证暂停时动画仍能正常完成。
/// </summary>
public class TextPopup: MonoBehaviour
{
    /// <summary>显示文字的 TextMeshPro 组件</summary>
    [SerializeField] private TextMeshProUGUI m_Text;
    /// <summary>弹窗持续时间（秒）</summary>
    [SerializeField] private float m_Duration = 1f;
    /// <summary>字体大小变化曲线</summary>
    [SerializeField] private AnimationCurve m_FontSizeCurve;
    /// <summary>水平偏移变化曲线</summary>
    [SerializeField] private AnimationCurve m_XOffsetCurve;
    /// <summary>垂直偏移变化曲线</summary>
    [SerializeField] private AnimationCurve m_YOffsetCurve;
    /// <summary>透明度变化曲线</summary>
    [SerializeField] private AnimationCurve m_AlphaCurve;

    /// <summary>已流逝时间</summary>
    private float m_ElapsedTime;
    /// <summary>水平随机方向（-1、0 或 1，使文字不全部朝同一方向飘）</summary>
    private int m_RandomXDirection = 1;

    private void Start()
    {
        m_RandomXDirection = Random.Range(-1, 2);
    }

    /// <summary>设置显示文字和颜色</summary>
    public void SetText(string text, Color color)
    {
        m_Text.color = color;
        m_Text.text = text;
    }

    /// <summary>
    /// 每帧更新动画：根据各 AnimationCurve 在时间进度上的评估值，
    /// 分别更新字体大小、透明度、水平/垂直偏移。
    /// </summary>
    private void Update()
    {
        m_ElapsedTime += Time.unscaledDeltaTime;
        var normalizedTime = m_ElapsedTime / m_Duration;

        if (normalizedTime >= 1)
        {
            Destroy(gameObject);
            return;
        }

        var alpha = m_AlphaCurve.Evaluate(normalizedTime);
        m_Text.fontSize += m_FontSizeCurve.Evaluate(normalizedTime) / 7;
        m_Text.color = new Color(m_Text.color.r, m_Text.color.g, m_Text.color.b, alpha);
        float xOffset = m_XOffsetCurve.Evaluate(normalizedTime) * 1.1f * m_RandomXDirection;
        float yOffset = m_YOffsetCurve.Evaluate(normalizedTime) * 1.1f;

        transform.position += new Vector3(xOffset, yOffset, 0) * Time.unscaledDeltaTime;
    }
}
