using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
#endif

namespace BikiniBottom
{
    /// <summary>
    /// Pembungkus input kecil supaya script jalan di Input System baru (default template URP)
    /// maupun Input Manager lama.
    /// </summary>
    public static class InputCompat
    {
        public static bool KeyDown(KeyCode key)
        {
#if ENABLE_INPUT_SYSTEM
            var c = Map(key);
            return c != null && c.wasPressedThisFrame;
#else
            return Input.GetKeyDown(key);
#endif
        }

        public static bool Key(KeyCode key)
        {
#if ENABLE_INPUT_SYSTEM
            var c = Map(key);
            return c != null && c.isPressed;
#else
            return Input.GetKey(key);
#endif
        }

        /// <summary>Gerakan mouse dalam piksel per frame.</summary>
        public static Vector2 MouseDelta()
        {
#if ENABLE_INPUT_SYSTEM
            return Mouse.current != null ? Mouse.current.delta.ReadValue() : Vector2.zero;
#else
            return new Vector2(Input.GetAxisRaw("Mouse X"), Input.GetAxisRaw("Mouse Y")) * 10f;
#endif
        }

        public static bool MouseLeftDown()
        {
#if ENABLE_INPUT_SYSTEM
            return Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame;
#else
            return Input.GetMouseButtonDown(0);
#endif
        }

#if ENABLE_INPUT_SYSTEM
        static KeyControl Map(KeyCode k)
        {
            var kb = Keyboard.current;
            if (kb == null) return null;
            switch (k)
            {
                case KeyCode.W: return kb.wKey;
                case KeyCode.A: return kb.aKey;
                case KeyCode.S: return kb.sKey;
                case KeyCode.D: return kb.dKey;
                case KeyCode.E: return kb.eKey;
                case KeyCode.F: return kb.fKey;
                case KeyCode.H: return kb.hKey;
                case KeyCode.N: return kb.nKey;
                case KeyCode.P: return kb.pKey;
                case KeyCode.Space: return kb.spaceKey;
                case KeyCode.LeftShift: return kb.leftShiftKey;
                case KeyCode.Escape: return kb.escapeKey;
                case KeyCode.UpArrow: return kb.upArrowKey;
                case KeyCode.DownArrow: return kb.downArrowKey;
                case KeyCode.LeftArrow: return kb.leftArrowKey;
                case KeyCode.RightArrow: return kb.rightArrowKey;
                case KeyCode.Alpha1: return kb.digit1Key;
                case KeyCode.Alpha2: return kb.digit2Key;
                case KeyCode.Alpha3: return kb.digit3Key;
                case KeyCode.Alpha4: return kb.digit4Key;
                case KeyCode.Alpha5: return kb.digit5Key;
                case KeyCode.Alpha7: return kb.digit7Key;
                case KeyCode.Alpha8: return kb.digit8Key;
                default: return null;
            }
        }
#endif
    }
}
