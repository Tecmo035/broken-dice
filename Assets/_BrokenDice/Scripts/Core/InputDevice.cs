using UnityEngine;
using UnityEngine.InputSystem;

namespace BrokenDice.Core
{
    /// <summary>
    /// Oyuncunun en son hangi cihazı kullandığını takip eder (klavye/fare ya da oyun kolu).
    /// Nişan davranışı ve ekrandaki tuş ipuçları buna göre değişir. Her karede bir kez güncellenir.
    /// </summary>
    public static class InputDevice
    {
        private static int frame = -1;
        private static Vector2 lastMouse;
        private static bool usingGamepad;

        public static bool UsingGamepad
        {
            get { Refresh(); return usingGamepad; }
        }

        private static void Refresh()
        {
            if (frame == Time.frameCount) return;
            frame = Time.frameCount;

            Gamepad pad = Gamepad.current;
            if (pad != null)
            {
                bool sticks = pad.leftStick.ReadValue().sqrMagnitude > 0.09f || pad.rightStick.ReadValue().sqrMagnitude > 0.09f;
                bool buttons = pad.buttonSouth.wasPressedThisFrame || pad.buttonEast.wasPressedThisFrame
                    || pad.buttonWest.wasPressedThisFrame || pad.buttonNorth.wasPressedThisFrame
                    || pad.leftShoulder.wasPressedThisFrame || pad.rightShoulder.wasPressedThisFrame
                    || pad.leftTrigger.wasPressedThisFrame || pad.rightTrigger.wasPressedThisFrame
                    || pad.startButton.wasPressedThisFrame || pad.dpad.ReadValue() != Vector2.zero;
                if (sticks || buttons) usingGamepad = true;
            }

            Mouse mouse = Mouse.current;
            if (mouse != null)
            {
                Vector2 p = mouse.position.ReadValue();
                if ((p - lastMouse).sqrMagnitude > 16f || mouse.leftButton.wasPressedThisFrame) usingGamepad = false;
                lastMouse = p;
            }

            Keyboard kb = Keyboard.current;
            if (kb != null && kb.anyKey.wasPressedThisFrame) usingGamepad = false;
        }

        /// <summary>Çubuğu ölü bölge uygulayarak okur; ölü bölgeden sonrası 0-1'e yeniden ölçeklenir.</summary>
        public static Vector2 ReadStick(UnityEngine.InputSystem.Controls.StickControl stick, float deadzone = 0.2f)
        {
            if (stick == null) return Vector2.zero;
            Vector2 v = stick.ReadValue();
            float m = v.magnitude;
            if (m < deadzone) return Vector2.zero;
            return v / m * Mathf.Clamp01((m - deadzone) / (1f - deadzone));
        }
    }
}
