# 05 - UI 系统

## 组件一览

| 文件 | 职责 |
|------|------|
| `ActionBar.cs` | 底部操作栏容器，管理 ActionButton 列表 |
| `ActionButton.cs` | 单个操作按钮（图标 + 点击回调 + 高亮） |
| `ConfirmationBar.cs` | 建造/训练确认栏（资源需求 + 确认/取消） |
| `PointToClick.cs` | 点击位置特效（缩放动画 + 淡出） |
| `HomeScreen.cs` | 主菜单（开始/退出） |
| `ResourceDataUI.cs` | 顶部资源数字显示 |
| `ResourceRequirementsDisplay.cs` | 确认栏内资源需求（颜色判断） |
| `GameOverLayout.cs` | 胜利/失败画面 |

---

## 1. ActionBar — 操作栏

**文件**: `Assets/Scripts/UI/ActionBar.cs`

```csharp
public class ActionBar : MonoBehaviour
{
    [SerializeField] private Image m_BackgroundImage;
    [SerializeField] private ActionButton m_ActionButtonPrefab;

    private List<ActionButton> m_ActionButtons = new();

    // 注册一个操作按钮
    public void RegisterAction(Sprite icon, UnityAction action)
    {
        var actionButton = Instantiate(m_ActionButtonPrefab, transform);
        actionButton.Init(icon, action);
        m_ActionButtons.Add(actionButton);
    }

    // 清空所有按钮
    public void ClearActions()
    {
        for (int i = m_ActionButtons.Count - 1; i >= 0; i--)
        {
            Destroy(m_ActionButtons[i].gameObject);
            m_ActionButtons.RemoveAt(i);
        }
    }

    // 高亮第 idx 个按钮（姿态切换用）
    public void FocusAction(int idx)
    {
        if (idx < 0 || idx >= m_ActionButtons.Count) return;
        foreach (var button in m_ActionButtons) button.Unfocus();
        m_ActionButtons[idx].Focus();
    }

    // 显示/隐藏：通过修改背景透明度
    public void Show() => m_BackgroundImage.color = m_OriginalBackgroundColor;
    public void Hide() => m_BackgroundImage.color = new Color(0, 0, 0, 0);
}
```

### 交互流程

```
玩家选中单位
    │
    ▼
GameManager.ShowUnitActions(unit)
    │
    ├── ClearActionBarUI()           ← 清空旧按钮
    ├── m_ActionBar.Show()           ← 显示背景
    └── foreach action in unit.Actions
        └── m_ActionBar.RegisterAction(icon, callback)
```

---

## 2. ActionButton — 操作按钮

**文件**: `Assets/Scripts/UI/ActionButton.cs`

```csharp
public class ActionButton : MonoBehaviour
{
    [SerializeField] private Image m_IconImage;
    [SerializeField] private Button m_Button;
    [SerializeField] private Image m_ButtonImage;
    [SerializeField] private Sprite m_ButtonFocusedSprite;
    [SerializeField] private Sprite m_ButtonDefaultSprite;

    public void Init(Sprite icon, UnityAction action)
    {
        m_IconImage.sprite = icon;
        m_Button.onClick.AddListener(action);
    }

    public void Focus()   => m_ButtonImage.sprite = m_ButtonFocusedSprite;
    public void Unfocus() => m_ButtonImage.sprite = m_ButtonDefaultSprite;

    private void OnDestroy()
    {
        m_Button.onClick.RemoveAllListeners();  // 防止内存泄漏
    }
}
```

---

## 3. ConfirmationBar — 确认栏

**文件**: `Assets/Scripts/UI/ConfirmationBar.cs`

```csharp
public class ConfirmationBar : MonoBehaviour
{
    [SerializeField] private ResourceRequirementsDisplay m_ResourceDisplay;
    [SerializeField] private Button m_ConfirmButton;
    [SerializeField] private Button m_CancelButton;

    public void Show(int gold, int wood)
    {
        gameObject.SetActive(true);
        m_ResourceDisplay.Show(gold, wood);  // 显示资源需求
    }

    public void Hide() => gameObject.SetActive(false);

    // 动态更新资源颜色（资源不足时变红）
    public void UpdateRequirementsUI(int gold, int wood)
    {
        m_ResourceDisplay.UpdateColorRequirements(gold, wood);
    }

    // 设置回调并清理旧监听
    public void SetupHooks(UnityAction onConfirm, UnityAction onCancel)
    {
        UnsubscribeAll();
        m_ConfirmButton.onClick.AddListener(onConfirm);
        m_CancelButton.onClick.AddListener(onCancel);
    }

    private void UnsubscribeAll()
    {
        m_ConfirmButton.onClick.RemoveAllListeners();
        m_CancelButton.onClick.RemoveAllListeners();
    }
}
```

---

## 4. PointToClick — 点击位置特效

**文件**: `Assets/Scripts/UI/PointToClick.cs`

点击地面/敌人/资源时生成一个带缩放动画 + 淡出的指示器。

```csharp
void Update()
{
    m_Timer += Time.deltaTime;

    // 频率计时器循环 0~1（驱动缩放曲线）
    m_FreqTimer += Time.deltaTime;
    if (m_FreqTimer >= 1f) m_FreqTimer = 0;

    // AnimationCurve 驱动缩放
    float scaleMultiplier = m_ScaleCurve.Evaluate(m_FreqTimer);
    transform.localScale = m_InitialScale * scaleMultiplier;

    // 最后 10% 时间淡出
    if (m_Timer >= m_Duration * 0.9f)
    {
        float fadeProgress = (m_Timer - m_Duration * 0.9f) / (m_Duration * 0.1f);
        m_SpriteRenderer.color = new Color(1, 1, 1, 1 - fadeProgress);
    }

    if (m_Timer >= m_Duration) Destroy(gameObject);
}
```

四种类型通过不同预制体区分：`PointToMove`（绿色）、`PointToBuild`（蓝色）、`PointToAttack`（红色）、`PointToChop`（棕色）。

---

## 5. HomeScreen — 主菜单

**文件**: `Assets/Scripts/UI/HomeScreen.cs`

```csharp
public class HomeScreen : MonoBehaviour
{
    [SerializeField] private Button m_PlayBtn;
    [SerializeField] private Button m_ExitBtn;

    void Start()
    {
        AudioManager.Instance.PlayMusic(m_MenuBgAudioSettings);
    }

    private void OnPlayBtnClicked()
    {
        AudioManager.Instance.PlayBtnClick();
        SceneManager.LoadScene("PlayScene");
    }

    private void OnExitBtnClicked()
    {
        AudioManager.Instance.PlayBtnClick();
        Application.Quit();
    }
}
```

---

## 6. ResourceDataUI — 资源显示

**文件**: `Assets/Scripts/UI/ResourceDataUI.cs`

```csharp
public class ResourceDataUI : MonoBehaviour
{
    [SerializeField] private TextMeshProUGUI m_GoldText;
    [SerializeField] private TextMeshProUGUI m_WoodText;

    public void UpdateResourceDisplay(int gold, int wood)
    {
        m_GoldText.text = gold.ToString();
        m_WoodText.text = wood.ToString();
    }
}
```

`GameManager.AddResources()` 每次资源变化都会调用 `m_ResourceDataUI.UpdateResourceDisplay()`。

---

## 7. ResourceRequirementsDisplay — 资源需求显示

**文件**: `Assets/Scripts/UI/ResourceRequirementsDisplay.cs`

```csharp
public class ResourceRequirementsDisplay : MonoBehaviour
{
    public void Show(int reqGold, int reqWood)
    {
        m_GoldText.text = reqGold.ToString();
        m_WoodText.text = reqWood.ToString();
        UpdateColorRequirements(reqGold, reqWood);
    }

    public void UpdateColorRequirements(int reqGold, int reqWood)
    {
        var greenColor = new Color(0, 0.8f, 0, 1f);
        // 资源充足 → 绿色，不足 → 红色
        m_GoldText.color = GameManager.Instance.Gold >= reqGold ? greenColor : Color.red;
        m_WoodText.color = GameManager.Instance.Wood >= reqWood ? greenColor : Color.red;
    }
}
```

---

## 8. GameOverLayout — 游戏结束画面

**文件**: `Assets/Scripts/UI/GameOverLayout.cs`

```csharp
public class GameOverLayout : MonoBehaviour
{
    public UnityAction OnRestartClicked = delegate { };
    public UnityAction OnQuitClicked = delegate { };

    public void ShowGameOver(bool isVictory)
    {
        m_GameOverText.text = isVictory ? "Victory!" : "Defeat!";
        gameObject.SetActive(true);
        m_BackDropImage.color = new Color(0, 0, 0, 0.3f);  // 半透明遮罩
    }

    private void RestartGame()
    {
        AudioManager.Instance.PlayBtnClick();
        OnRestartClicked.Invoke();  // → GameManager.RestartGame()
    }

    private void QuitGame()
    {
        AudioManager.Instance.PlayBtnClick();
        OnQuitClicked.Invoke();     // → GameManager.GoToMenu()
    }
}
```

通过 UnityAction 委托与 GameManager 解耦，GameManager 在 Start 中绑定回调。
