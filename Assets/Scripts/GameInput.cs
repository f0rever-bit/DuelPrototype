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
    // Ліва кнопка миші — атака / добивання / повітряна контратака
    public static bool AttackPressed  => LeftPressed();
    // Пробіл — стрибок
    public static bool JumpPressed    => SpacePressed();
    // Клавіша R — швидкий рестарт сцени
    public static bool RestartPressed => RPressed();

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

    static bool RightPressed()
    {
#if ENABLE_INPUT_SYSTEM
        var m = UnityEngine.InputSystem.Mouse.current;
        return m != null && m.rightButton.wasPressedThisFrame;
#else
        return Input.GetMouseButtonDown(1);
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
