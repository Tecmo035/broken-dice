using UnityEngine;
using UnityEngine.InputSystem;

namespace BrokenDice.UI
{
    /// <summary>
    /// Menü ve seçim ekranları için ortak girdi: klavye, fare ve oyun kolu.
    /// Oyun duraklatılmışken de çalışır (Time'a bağlı değildir).
    /// Kol: D-pad / sol çubuk gezin, A seç, B vazgeç. Klavye: oklar / A-D gezin, Enter seç, Esc vazgeç, 1-9 doğrudan seç.
    /// </summary>
    public static class UIInput
    {
        private static int navFrame = -1;
        private static int navValue;
        private static bool stickLatched;
        /// <summary>Oyuncu en son kolu mu kullandı? (İpucu yazıları buna göre değişir.)</summary>
        public static bool UsingGamepad => BrokenDice.Core.InputDevice.UsingGamepad;

        private static void RefreshDevice()
        {
            // Cihaz takibi ortak InputDevice'ta yapılır
            _ = BrokenDice.Core.InputDevice.UsingGamepad;
        }

        /// <summary>Yatay gezinme: -1 sol, +1 sağ, 0 yok. Çubuk bir kez itilince bir adım sayılır.</summary>
        public static int Navigate()
        {
            RefreshDevice();
            if (navFrame == Time.frameCount) return navValue;
            navFrame = Time.frameCount;
            navValue = 0;

            Keyboard kb = Keyboard.current;
            if (kb != null)
            {
                if (kb.leftArrowKey.wasPressedThisFrame || kb.aKey.wasPressedThisFrame) navValue = -1;
                else if (kb.rightArrowKey.wasPressedThisFrame || kb.dKey.wasPressedThisFrame) navValue = 1;
            }

            Gamepad pad = Gamepad.current;
            if (pad != null)
            {
                if (pad.dpad.left.wasPressedThisFrame || pad.dpad.up.wasPressedThisFrame) navValue = -1;
                else if (pad.dpad.right.wasPressedThisFrame || pad.dpad.down.wasPressedThisFrame) navValue = 1;

                float x = pad.leftStick.ReadValue().x;
                if (!stickLatched && Mathf.Abs(x) > 0.6f)
                {
                    stickLatched = true;
                    if (navValue == 0) navValue = x > 0f ? 1 : -1;
                }
                else if (Mathf.Abs(x) < 0.3f) stickLatched = false;
            }

            return navValue;
        }

        /// <summary>Sekme değiştirme: kolda LB/RB, klavyede Q/E (ya da Tab). -1 önceki, +1 sonraki.</summary>
        public static int TabStep()
        {
            Keyboard kb = Keyboard.current;
            Gamepad pad = Gamepad.current;
            if ((kb != null && kb.qKey.wasPressedThisFrame) || (pad != null && pad.leftShoulder.wasPressedThisFrame)) return -1;
            if ((kb != null && (kb.eKey.wasPressedThisFrame || kb.tabKey.wasPressedThisFrame)) || (pad != null && pad.rightShoulder.wasPressedThisFrame)) return 1;
            return 0;
        }

        /// <summary>Seç: kolda A, klavyede Enter.</summary>
        public static bool Confirm()
        {
            RefreshDevice();
            Keyboard kb = Keyboard.current;
            Gamepad pad = Gamepad.current;
            return (kb != null && (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame))
                || (pad != null && pad.buttonSouth.wasPressedThisFrame);
        }

        /// <summary>Vazgeç: kolda B, klavyede Esc.</summary>
        public static bool Cancel()
        {
            RefreshDevice();
            Keyboard kb = Keyboard.current;
            Gamepad pad = Gamepad.current;
            return (kb != null && kb.escapeKey.wasPressedThisFrame) || (pad != null && pad.buttonEast.wasPressedThisFrame);
        }

        /// <summary>1-9 tuşları: basılan sıranın indeksi (0'dan), yoksa -1.</summary>
        public static int NumberPressed()
        {
            Keyboard kb = Keyboard.current;
            if (kb == null) return -1;
            for (int i = 0; i < 9; i++)
            {
                if (kb[(UnityEngine.InputSystem.Key)((int)UnityEngine.InputSystem.Key.Digit1 + i)].wasPressedThisFrame) return i;
                if (kb[(UnityEngine.InputSystem.Key)((int)UnityEngine.InputSystem.Key.Numpad1 + i)].wasPressedThisFrame) return i;
            }
            return -1;
        }
    }
}
