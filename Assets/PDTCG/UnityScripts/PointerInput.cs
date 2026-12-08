using UnityEngine;

/// <summary>
/// 마우스/터치 입력 래퍼. Player Settings의 Active Input Handling이 무엇이든 동작한다.
///  - Input System Package(또는 Both): UnityEngine.InputSystem.Pointer (마우스 왼쪽 버튼 / 터치 1개)
///  - Input Manager (Old): UnityEngine.Input
/// </summary>
public static class PointerInput
{
#if ENABLE_INPUT_SYSTEM
    static UnityEngine.InputSystem.Pointer P { get { return UnityEngine.InputSystem.Pointer.current; } }

    public static Vector2 Position { get { var p = P; return p != null ? p.position.ReadValue() : Vector2.zero; } }
    public static bool Down { get { var p = P; return p != null && p.press.wasPressedThisFrame; } }
    public static bool Held { get { var p = P; return p != null && p.press.isPressed; } }
    public static bool Up { get { var p = P; return p != null && p.press.wasReleasedThisFrame; } }
    public static bool SecondaryDown { get { var m = UnityEngine.InputSystem.Mouse.current; return m != null && m.rightButton.wasPressedThisFrame; } }
#else
    public static Vector2 Position { get { return Input.mousePosition; } }
    public static bool Down { get { return Input.GetMouseButtonDown(0); } }
    public static bool Held { get { return Input.GetMouseButton(0); } }
    public static bool Up { get { return Input.GetMouseButtonUp(0); } }
    public static bool SecondaryDown { get { return Input.GetMouseButtonDown(1); } }
#endif
}
