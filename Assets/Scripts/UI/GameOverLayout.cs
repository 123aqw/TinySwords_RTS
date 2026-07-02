using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

/// <summary>
/// 游戏结束界面，显示胜/败结果并提供重新开始和退出按钮。
/// 采用事件委托模式（OnRestartClicked / OnQuitClicked）解耦 UI 与业务逻辑，
/// 由 GameManager 在 Start 时绑定回调。
/// </summary>
public class GameOverLayout: MonoBehaviour
{
    /// <summary>重新开始按钮</summary>
    [SerializeField] private Button m_RestartBtn;
    /// <summary>退出按钮</summary>
    [SerializeField] private Button m_QuitBtn;
    /// <summary>结果文本（"Victory!" / "Defeat!"）</summary>
    [SerializeField] private TextMeshProUGUI m_GameOverText;
    /// <summary>半透明背景遮罩 Image</summary>
    [SerializeField] private Image m_BackDropImage;

    /// <summary>重新开始按钮点击事件（由 GameManager 绑定）</summary>
    public UnityAction OnRestartClicked = delegate { };
    /// <summary>退出按钮点击事件（由 GameManager 绑定）</summary>
    public UnityAction OnQuitClicked = delegate { };

    private void OnEnable()
    {
        m_RestartBtn.onClick.AddListener(RestartGame);
        m_QuitBtn.onClick.AddListener(QuitGame);
    }

    private void OnDisable()
    {
        m_RestartBtn.onClick.RemoveListener(RestartGame);
        m_QuitBtn.onClick.RemoveListener(QuitGame);
    }

    /// <summary>
    /// 显示游戏结束画面。
    /// </summary>
    /// <param name="isVictory">true=胜利，false=失败</param>
    public void ShowGameOver(bool isVictory)
    {
        m_GameOverText.text = isVictory ? "胜利!" : "失败!";
        gameObject.SetActive(true);
        m_BackDropImage.color = new Color(0, 0, 0, 0.3f);
    }

    /// <summary>重新开始按钮逻辑：播放音效并调用事件委托</summary>
    private void RestartGame()
    {
        AudioManager.Instance.PlayBtnClick();
        OnRestartClicked.Invoke();
    }

    /// <summary>退出按钮逻辑：播放音效并调用事件委托</summary>
    private void QuitGame()
    {
        AudioManager.Instance.PlayBtnClick();
        OnQuitClicked.Invoke();
    }
}
