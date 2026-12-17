// BEGINNER NOTE: Input adapter for the test controls, including conditional support for different Unity input settings.
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace FallenKingdom
{
    // One input adapter, so gameplay code does not depend on a particular input backend.
    internal static class PrototypeInput
    {
        public static Vector2 Move
        {
            get
            {
#if ENABLE_INPUT_SYSTEM
                var k = Keyboard.current;
                if (k == null) return Vector2.zero;
                return Vector2.ClampMagnitude(new Vector2(
                    (k.dKey.isPressed ? 1 : 0) - (k.aKey.isPressed ? 1 : 0),
                    (k.wKey.isPressed ? 1 : 0) - (k.sKey.isPressed ? 1 : 0)), 1f);
#elif ENABLE_LEGACY_INPUT_MANAGER
                return Vector2.ClampMagnitude(new Vector2(Input.GetAxisRaw("Horizontal"), Input.GetAxisRaw("Vertical")), 1f);
#else
                return Vector2.zero;
#endif
            }
        }
        public static Vector2 Look
        {
            get
            {
#if ENABLE_INPUT_SYSTEM
                return Mouse.current == null ? Vector2.zero : Mouse.current.delta.ReadValue() * 0.12f;
#elif ENABLE_LEGACY_INPUT_MANAGER
                return new Vector2(Input.GetAxisRaw("Mouse X"), Input.GetAxisRaw("Mouse Y")) * 3f;
#else
                return Vector2.zero;
#endif
            }
        }
        public static bool JumpDown => KeyDown(0);
        public static bool DodgeDown => KeyDown(1);
        public static bool EscapeDown => KeyDown(2);
        public static bool RetryDown => KeyDown(3);
        // BEGINNER NOTE: A helper that translates action identifiers into input checks.
        private static bool KeyDown(int action)
        {
#if ENABLE_INPUT_SYSTEM
            var k = Keyboard.current;
            if (k == null) return false;
            switch (action)
            {
                case 0: return k.spaceKey.wasPressedThisFrame;
                case 1: return k.leftShiftKey.wasPressedThisFrame;
                case 2: return k.escapeKey.wasPressedThisFrame;
                case 3: return k.rKey.wasPressedThisFrame;
                default: return false;
            }
#elif ENABLE_LEGACY_INPUT_MANAGER
            switch (action)
            {
                case 0: return Input.GetKeyDown(KeyCode.Space);
                case 1: return Input.GetKeyDown(KeyCode.LeftShift);
                case 2: return Input.GetKeyDown(KeyCode.Escape);
                case 3: return Input.GetKeyDown(KeyCode.R);
                default: return false;
            }
#else
            return false;
#endif
        }
        public static bool AttackDown
        {
            get
            {
#if ENABLE_INPUT_SYSTEM
                return Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame;
#elif ENABLE_LEGACY_INPUT_MANAGER
                return Input.GetMouseButtonDown(0);
#else
                return false;
#endif
            }
        }
    }
}
