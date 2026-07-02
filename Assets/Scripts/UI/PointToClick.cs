using UnityEngine;

/// <summary>
/// 点击位置指示器，在玩家点击地面/单位时显示短暂的位置标记。
/// 使用 AnimationCurve 控制缩放动画和淡出效果，
/// 生命周期由 m_Duration 决定，到期自动销毁。
/// </summary>
public class PointToClick : MonoBehaviour
{
    /// <summary>指示器总持续时间（秒）</summary>
    [SerializeField] private float m_Duration = 1f;
    /// <summary>精灵渲染器（用于淡出控制）</summary>
    [SerializeField] private SpriteRenderer m_SpriteRenderer;
    /// <summary>缩放变化曲线（横轴 0~1 映射到时间进度）</summary>
    [SerializeField] private AnimationCurve m_ScaleCurve;

    /// <summary>初始缩放值</summary>
    private Vector3 m_InitialScale;

    /// <summary>生命周期计时器</summary>
    private float m_Timer;
    /// <summary>缩放动画频率计时器（0~1 循环）</summary>
    private float m_FreqTimer;

    private void Start()
    {
        m_InitialScale = transform.localScale;
    }

    /// <summary>
    /// 每帧更新：
    /// 1. 根据 AnimationCurve 更新缩放
    /// 2. 最后 10% 时间执行淡出
    /// 3. 到达持续时间后销毁
    /// </summary>
    private void Update()
    {
        m_Timer += Time.deltaTime;
        m_FreqTimer += Time.deltaTime;

        // 将 FreqTimer 钳制在 0~1 范围内循环
        if (m_FreqTimer >= 1f)
        {
            m_FreqTimer = 0;
        }

        float scaleMultiplier = m_ScaleCurve.Evaluate(m_FreqTimer);
        transform.localScale = m_InitialScale * scaleMultiplier;

        // 最后 10% 的生命周期内执行淡出
        if (m_Timer >= m_Duration * 0.9f)
        {
            float fadeProgress = (m_Timer - m_Duration * 0.9f) / (m_Duration * 0.1f);
            m_SpriteRenderer.color = new Color(1, 1, 1, 1 - fadeProgress);
        }

        if (m_Timer >= m_Duration)
        {
            Destroy(gameObject);
        }
    }
}
