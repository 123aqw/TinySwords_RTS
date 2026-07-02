using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// 主菜单界面，负责开始游戏和退出游戏按钮的逻辑。
/// 启用时播放菜单背景音乐，点击按钮加载对应场景。
/// </summary>
public class HomeScreen: MonoBehaviour
{
    /// <summary>菜单背景音乐配置</summary>
    [SerializeField] private AudioSettings m_MenuBgAudioSettings;
    /// <summary>开始游戏按钮</summary>
    [SerializeField] private Button m_PlayBtn;
    /// <summary>退出游戏按钮</summary>
    [SerializeField] private Button m_ExitBtn;

    private void OnEnable()
    {
        m_PlayBtn.onClick.AddListener(OnPlayBtnClicked);
        m_ExitBtn.onClick.AddListener(OnExitBtnClicked);
    }

    private void OnDisable()
    {
        m_PlayBtn.onClick.RemoveListener(OnPlayBtnClicked);
        m_ExitBtn.onClick.RemoveListener(OnExitBtnClicked);
    }

    private void Start()
    {
        AudioManager.Instance.PlayMusic(m_MenuBgAudioSettings);
    }

    /// <summary>开始游戏：播放点击音效并加载 SampleScene</summary>
    private void OnPlayBtnClicked()
    {
        AudioManager.Instance.PlayBtnClick();
        SceneManager.LoadScene("SampleScene");
    }

    /// <summary>退出游戏：播放点击音效并退出应用</summary>
    private void OnExitBtnClicked()
    {
        AudioManager.Instance.PlayBtnClick();
        Application.Quit();
    }
}
