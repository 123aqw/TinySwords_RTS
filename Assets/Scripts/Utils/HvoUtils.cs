using UnityEngine;
using UnityEngine.EventSystems;

/// <summary>
/// 通用工具类，封装输入检测、坐标转换和 UI 交互判断的静态方法。
/// 支持 PC（鼠标）和移动端（触摸）的统一输入处理。
/// </summary>
public static class HvoUtils
{
    /// <summary获取当前输入位置：触摸优先，否则使用鼠标位置</summary>
    public static Vector2 InputPosition => Input.touchCount > 0 ? Input.GetTouch(0).position : Input.mousePosition;
    /// <summary>左键按下或单指触摸开始</summary>
    public static bool IsLeftClickOrTapDown => Input.GetMouseButtonDown(0) || (Input.touchCount > 0 && Input.GetTouch(0).phase == TouchPhase.Began);
    /// <summary>左键抬起或单指触摸结束</summary>
    public static bool IsLeftClickOrTapUp => Input.GetMouseButtonUp(0) || (Input.touchCount > 0 && Input.GetTouch(0).phase == TouchPhase.Ended);

    /// <summary>记录按下时的初始位置（用于区分点击与拖拽）</summary>
    private static Vector2 m_InitialTouchPosition;

    /// <summary>
    /// 检测短点击（非拖拽）。按下和抬起位置距离小于阈值时返回 true。
    /// 用于区分"点击选中"与"拖拽移动/拖动地图"。
    /// </summary>
    /// <param name="inputPosition">输出点击位置（屏幕坐标）</param>
    /// <param name="maxDistance">按下与抬起的最大允许距离</param>
    /// <returns>是否为有效的短点击</returns>
    public static bool TryGetShortClickPosition(out Vector2 inputPosition, float maxDistance = 5f)
    {
        inputPosition = InputPosition;

        if (IsLeftClickOrTapDown)
        {
            m_InitialTouchPosition = inputPosition;
        }

        if (IsLeftClickOrTapUp)
        {
            if (Vector2.Distance(m_InitialTouchPosition, inputPosition) < maxDistance)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// 检测持续按住（用于建造放置时的跟随鼠标/手指）。
    /// 支持触摸和鼠标长按。
    /// </summary>
    /// <param name="worldPosition">输出世界坐标位置</param>
    /// <returns>是否正在按住</returns>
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

    /// <summary>
    /// 判断当前指针是否悬停在 UI 元素上。
    /// 用于防止点击 UI 穿透到游戏世界。
    /// </summary>
    public static bool IsPointerOverUIElement()
    {
        return EventSystem.current.IsPointerOverGameObject();
    }
}
