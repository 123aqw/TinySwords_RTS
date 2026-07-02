using UnityEngine;

/// <summary>
/// 摄像头控制器，负责处理 PC（鼠标拖拽）和移动端（单指滑动）的视角平移。
/// 在建造放置期间可通过 LockCamera 属性锁定摄像头，禁止平移。
/// </summary>
public class CameraController
{
    /// <summary>PC 端摄像头平移速度</summary>
    private float m_PanSpeed;
    /// <summary>移动端摄像头平移速度（基于屏幕百分比）</summary>
    private float m_MobilePanSpeed;

    /// <summary>是否锁定摄像头（建造放置时禁用平移）</summary>
    public bool LockCamera { get; set; }

    /// <summary>
    /// 初始化摄像头控制器。
    /// </summary>
    /// <param name="panSpeed">PC 端平移速度</param>
    /// <param name="mobilePanSpeed">移动端平移速度</param>
    public CameraController(float panSpeed, float mobilePanSpeed)
    {
        m_PanSpeed = panSpeed;
        m_MobilePanSpeed = mobilePanSpeed;
    }

    /// <summary>
    /// 每帧检测输入并执行摄像头平移：
    /// - 移动端：单指滑动时，根据手指移动距离占屏幕百分比平移
    /// - PC 端：鼠标左键按住时，根据鼠标移动增量 × deltaTime 平移
    /// </summary>
    public void Update()
    {
        if (LockCamera) return;

        if (Input.touchCount == 1 && Input.GetTouch(0).phase == TouchPhase.Moved)
        {
            // 移动端：手指滑动量归一化到屏幕尺寸后决定平移量
            Vector2 touchDeltaPosition = Input.GetTouch(0).deltaPosition;
            Vector2 normalizedDelta = touchDeltaPosition / new Vector2(Screen.width, Screen.height);
            Camera.main.transform.Translate(
                -normalizedDelta.x * m_MobilePanSpeed,
                -normalizedDelta.y * m_MobilePanSpeed,
                0
            );
        }
        else if (Input.touchCount == 0 && Input.GetMouseButton(0))
        {
            // PC 端：鼠标增量 × deltaTime × 速度
            Vector2 mouseDeltaPosition = new Vector2(Input.GetAxis("Mouse X"), Input.GetAxis("Mouse Y"));

            Camera.main.transform.Translate(
                -mouseDeltaPosition.x * Time.deltaTime * m_PanSpeed,
                -mouseDeltaPosition.y * Time.deltaTime * m_PanSpeed,
                0
            );
        }
    }
}
