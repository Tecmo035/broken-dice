using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

namespace BrokenDice.Core
{
    /// <summary>Klavyede yeniden atanabilen oyuncu eylemleri.</summary>
    public enum BindAction { Kacinma, Etkilesim, GeriCagirma, Ofke }

    /// <summary>
    /// Klavye tuş atamaları (Ayarlar > Kontroller). PlayerPrefs'te saklanır.
    /// Hareket (WASD / oklar), saldırı (sol tık) ve menü tuşları (Esc, Enter) sabittir.
    /// Geri çağırma sağ tıkla da her zaman yapılabilir. Oyun kolu düzeni sabittir.
    /// </summary>
    public static class KeyBindings
    {
        private static readonly Key[] defaults = { Key.Space, Key.E, Key.Q, Key.F };
        private static readonly Key[] keys = (Key[])defaults.Clone();

        public static int Count => keys.Length;

        public static Key Get(BindAction action) => keys[(int)action];

        /// <summary>Atanan tuşa bu karede basıldı mı?</summary>
        public static bool WasPressed(BindAction action)
        {
            Keyboard kb = Keyboard.current;
            Key key = keys[(int)action];
            return kb != null && key != Key.None && kb[key].wasPressedThisFrame;
        }

        /// <summary>Atanan tuşun ekranda görünen adı (klavye düzenine göre, ör. "E", "Space").</summary>
        public static string DisplayName(BindAction action) => KeyName(keys[(int)action]);

        public static string KeyName(Key key)
        {
            if (key == Key.None) return "-";
            Keyboard kb = Keyboard.current;
            string name = kb != null ? kb[key].displayName : null;
            return string.IsNullOrEmpty(name) ? key.ToString() : name.ToUpperInvariant();
        }

        /// <summary>Atanamayan tuşlar: hareket, menü ve sistem tuşları.</summary>
        public static bool IsReserved(Key key)
        {
            switch (key)
            {
                case Key.None:
                case Key.Escape:
                case Key.Enter:
                case Key.NumpadEnter:
                case Key.W:
                case Key.A:
                case Key.S:
                case Key.D:
                case Key.UpArrow:
                case Key.DownArrow:
                case Key.LeftArrow:
                case Key.RightArrow:
                case Key.LeftWindows:
                case Key.RightWindows:
                case Key.PrintScreen:
                    return true;
                default:
                    return false;
            }
        }

        /// <summary>
        /// Tuş atar. Tuş başka bir eylemdeyse iki eylemin tuşları yer değiştirir (tuşsuz eylem kalmaz).
        /// Atanamayan tuşta false döner.
        /// </summary>
        public static bool Set(BindAction action, Key key)
        {
            if (IsReserved(key)) return false;
            int index = (int)action;
            for (int i = 0; i < keys.Length; i++)
                if (i != index && keys[i] == key) keys[i] = keys[index];
            keys[index] = key;
            Save();
            return true;
        }

        public static void ResetDefaults()
        {
            for (int i = 0; i < keys.Length; i++) keys[i] = defaults[i];
            Save();
        }

        /// <summary>Bu karede basılan klavye tuşunu bulur (tuş atama ekranı için).</summary>
        public static bool TryReadPressedKey(out Key key)
        {
            key = Key.None;
            Keyboard kb = Keyboard.current;
            if (kb == null || !kb.anyKey.wasPressedThisFrame) return false;
            foreach (KeyControl control in kb.allKeys)
            {
                if (control != null && control.wasPressedThisFrame)
                {
                    key = control.keyCode;
                    return true;
                }
            }
            return false;
        }

        private static string PrefKey(int i) => "bd_key_" + (BindAction)i;

        internal static void Load()
        {
            for (int i = 0; i < keys.Length; i++)
            {
                Key key = (Key)PlayerPrefs.GetInt(PrefKey(i), (int)defaults[i]);
                keys[i] = IsReserved(key) ? defaults[i] : key;
            }
        }

        private static void Save()
        {
            for (int i = 0; i < keys.Length; i++) PlayerPrefs.SetInt(PrefKey(i), (int)keys[i]);
            PlayerPrefs.Save();
            GameSettings.NotifyChanged();
        }
    }
}
