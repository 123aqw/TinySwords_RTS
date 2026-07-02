# 09 - 工具类

## 1. CameraController — 摄像机控制

**文件**: `Assets/Scripts/Utils/CameraController.cs`

纯 C# 类（非 MonoBehaviour），通过 GameManager 每帧驱动。

```csharp
public class CameraController
{
    private float m_PanSpeed;          // 桌面端平移速度
    private float m_MobilePanSpeed;    // 移动端平移速度
    public bool LockCamera { get; set; }  // 建造模式时锁定

    public CameraController(float panSpeed, float mobilePanSpeed) { ... }

    public void Update()
    {
        if (LockCamera) return;

        // 移动端：单指滑动
        if (Input.touchCount == 1 && Input.GetTouch(0).phase == TouchPhase.Moved)
        {
            Vector2 touchDeltaPosition = Input.GetTouch(0).deltaPosition;
            Vector2 normalizedDelta = touchDeltaPosition
                / new Vector2(Screen.width, Screen.height);  // 归一化
            Camera.main.transform.Translate(
                -normalizedDelta.x * m_MobilePanSpeed,
                -normalizedDelta.y * m_MobilePanSpeed,
                0
            );
        }
        // 桌面端：鼠标拖拽
        else if (Input.touchCount == 0 && Input.GetMouseButton(0))
        {
            Vector2 mouseDeltaPosition = new Vector2(
                Input.GetAxis("Mouse X"),
                Input.GetAxis("Mouse Y")
            );
            Camera.main.transform.Translate(
                -mouseDeltaPosition.x * Time.deltaTime * m_PanSpeed,
                -mouseDeltaPosition.y * Time.deltaTime * m_PanSpeed,
                0
            );
        }
    }
}
```

关键设计：
- **移动端归一化**：delta 除以屏幕尺寸，大屏小屏体验一致
- **LockCamera**：建造放置模式下锁定摄像机，防止误拖

---

## 2. HvoUtils — 输入工具类

**文件**: `Assets/Scripts/Utils/HvoUtils.cs`

静态工具类，封装跨平台输入检测。

```csharp
public static class HvoUtils
{
    // 统一输入位置（触摸优先）
    public static Vector2 InputPosition =>
        Input.touchCount > 0
            ? Input.GetTouch(0).position
            : Input.mousePosition;

    // 按下判定
    public static bool IsLeftClickOrTapDown =>
        Input.GetMouseButtonDown(0)
        || (Input.touchCount > 0 && Input.GetTouch(0).phase == TouchPhase.Began);

    // 抬起判定
    public static bool IsLeftClickOrTapUp =>
        Input.GetMouseButtonUp(0)
        || (Input.touchCount > 0 && Input.GetTouch(0).phase == TouchPhase.Ended);

    private static Vector2 m_InitialTouchPosition;

    // 短点击检测（抬起位置 ≈ 按下位置）
    public static bool TryGetShortClickPosition(
        out Vector2 inputPosition, float maxDistance = 5f)
    {
        inputPosition = InputPosition;

        if (IsLeftClickOrTapDown)
            m_InitialTouchPosition = inputPosition;

        if (IsLeftClickOrTapUp)
        {
            if (Vector2.Distance(m_InitialTouchPosition, inputPosition) < maxDistance)
                return true;
        }
        return false;
    }

    // 持续按住检测
    public static bool TryGetHoldPosition(out Vector3 worldPosition)
    {
        if (Input.touchCount > 0)
        {
            worldPosition = Camera.main.ScreenToWorldPoint(Input.GetTouch(0).position);
            return true;
        }
        else if (Input.GetMouseButton(0))
        {
            worldPosition = Camera.main.ScreenToWorldPoint(Input.mousePosition);
            return true;
        }
        worldPosition = Vector3.zero;
        return false;
    }

    // UI 遮挡检测
    public static bool IsPointerOverUIElement()
    {
        return EventSystem.current.IsPointerOverGameObject();
    }
}
```

`TryGetShortClickPosition` 是关键：区分"短点击"和"拖拽"，防止拖拽摄像机时误触发点击。

---

## 3. TextPopupController — 文字弹窗管理器

**文件**: `Assets/Scripts/Utils/TextPopupController.cs`

```csharp
public class TextPopupController : MonoBehaviour
{
    [SerializeField] private TextPopup m_TextPopupPrefab;

    public void Spawn(string text, Vector3 position, Color color)
    {
        var textPopup = Instantiate(m_TextPopupPrefab);
        textPopup.transform.position = position;
        textPopup.SetText(text, color);
    }
}
```

简单工厂模式，创建 TextPopup 实例。

---

## 4. TextPopup — 浮动文字

**文件**: `Assets/Scripts/Utils/TextPopup.cs`

```csharp
public class TextPopup : MonoBehaviour
{
    [SerializeField] private TextMeshProUGUI m_Text;
    [SerializeField] private float m_Duration = 1f;
    [SerializeField] private AnimationCurve m_FontSizeCurve;
    [SerializeField] private AnimationCurve m_XOffsetCurve;
    [SerializeField] private AnimationCurve m_YOffsetCurve;
    [SerializeField] private AnimationCurve m_AlphaCurve;

    private int m_RandomXDirection = 1;

    void Start()
    {
        m_RandomXDirection = Random.Range(-1, 2);  // -1, 0, 1 随机左/中/右漂移
    }

    void Update()
    {
        m_ElapsedTime += Time.unscaledDeltaTime;  // 不受 timeScale 影响
        var normalizedTime = m_ElapsedTime / m_Duration;

        if (normalizedTime >= 1) { Destroy(gameObject); return; }

        // 四根 AnimationCurve 分别控制字号、X偏移、Y偏移、透明度
        m_Text.fontSize += m_FontSizeCurve.Evaluate(normalizedTime) / 7;
        float alpha = m_AlphaCurve.Evaluate(normalizedTime);
        m_Text.color = new Color(m_Text.color.r, m_Text.color.g, m_Text.color.b, alpha);
        float xOffset = m_XOffsetCurve.Evaluate(normalizedTime) * 1.1f * m_RandomXDirection;
        float yOffset = m_YOffsetCurve.Evaluate(normalizedTime) * 1.1f;

        transform.position += new Vector3(xOffset, yOffset, 0) * Time.unscaledDeltaTime;
    }
}
```

使用 `AnimationCurve` 实现可配置的浮动特效：
- **XOffsetCurve**：水平漂移（随机方向）
- **YOffsetCurve**：垂直上升
- **FontSizeCurve**：字号变化
- **AlphaCurve**：渐隐

Unscaled 时间确保暂停时动画也能播放。

---

## 5. 工具类关系图

```
GameManager
├── CameraController      ← 摄像机拖拽
├── HvoUtils              ← 输入检测（静态方法）
├── TextPopupController   ← 文字弹窗管理
│   └── TextPopup         ← 单个弹窗组件
└── PlacementProcess      ← 建造放置（见第7章）
```

## 技术要点总结

| 类 | 设计模式 | 关键点 |
|-----|---------|--------|
| `CameraController` | 纯C#类 | 无 Mono 开销，手动 Update |
| `HvoUtils` | 静态工具类 | 跨平台输入抽象，点击/拖拽区分 |
| `TextPopupController` | 简单工厂 | 解耦创建逻辑 |
| `TextPopup` | 组件 | AnimationCurve 驱动，Unscaled 时间 |
