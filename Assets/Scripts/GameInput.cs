// ============================================================
// GameInput.cs — єдина точка читання клавіатури та миші.
// Працює і з новою системою вводу (Input System), і зі старою.
// Тобі НЕ треба нічого тут міняти.
// ============================================================
using UnityEngine;

public static class GameInput
{
    // Права кнопка миші — парирування (блок)
    public static bool ParryPressed   => RightPressed();
    // ЛКМ: натискання — добивання, утримання й відпускання — відбій блискавки.
    public static bool AttackPressed  => LeftPressed();
    public static bool AttackHeld     => LeftHeld();
    public static bool AttackReleased => LeftReleased();
    // Пробіл — стрибок
    public static bool JumpPressed    => SpacePressed();
    // Клавіша R — швидкий рестарт сцени
    public static bool RestartPressed => RPressed();
    public static bool SwitchModePressed => TabPressed();

    static bool SpacePressed()
    {
#if ENABLE_INPUT_SYSTEM
        var k = UnityEngine.InputSystem.Keyboard.current;
        return k != null && k.spaceKey.wasPressedThisFrame;
#else
        return Input.GetKeyDown(KeyCode.Space);
#endif
    }

    static bool LeftPressed()
    {
#if ENABLE_INPUT_SYSTEM
        var m = UnityEngine.InputSystem.Mouse.current;
        return m != null && m.leftButton.wasPressedThisFrame;
#else
        return Input.GetMouseButtonDown(0);
#endif
    }

    static bool LeftHeld()
    {
#if ENABLE_INPUT_SYSTEM
        var mouse = UnityEngine.InputSystem.Mouse.current;
        return mouse != null && mouse.leftButton.isPressed;
#else
        return Input.GetMouseButton(0);
#endif
    }

    static bool LeftReleased()
    {
#if ENABLE_INPUT_SYSTEM
        var mouse = UnityEngine.InputSystem.Mouse.current;
        return mouse != null && mouse.leftButton.wasReleasedThisFrame;
#else
        return Input.GetMouseButtonUp(0);
#endif
    }

    static bool RightPressed()
    {
#if ENABLE_INPUT_SYSTEM
        var m = UnityEngine.InputSystem.Mouse.current;
        return m != null && m.rightButton.wasPressedThisFrame;
#else
        return Input.GetMouseButtonDown(1);
#endif
    }

    static bool TabPressed()
    {
#if ENABLE_INPUT_SYSTEM
        var keyboard = UnityEngine.InputSystem.Keyboard.current;
        return keyboard != null && keyboard.tabKey.wasPressedThisFrame;
#else
        return Input.GetKeyDown(KeyCode.Tab);
#endif
    }

    static bool RPressed()
    {
#if ENABLE_INPUT_SYSTEM
        var k = UnityEngine.InputSystem.Keyboard.current;
        return k != null && k.rKey.wasPressedThisFrame;
#else
        return Input.GetKeyDown(KeyCode.R);
#endif
    }
}
