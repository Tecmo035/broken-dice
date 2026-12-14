using UnityEngine;
using UnityEngine.InputSystem;

namespace BrokenDice.Core
{
    /// <summary>
    /// Oyun kolu titreşimi. Sadece kol bağlıyken çalışır, gerçek zamanla durur (duraklatmada da).
    /// Güçlü bir titreşim sürerken zayıf olan onu kesmez.
    /// </summary>
    public static class Haptics
    {
        /// <summary>Genel titreşim gücü (0 = kapalı). İleride ayarlar menüsüne bağlanacak.</summary>
        public static float Strength { get; set; } = 1f;

        public static void Play(float low, float high, float duration)
        {
            Gamepad pad = Gamepad.current;
            if (pad == null || Strength <= 0f) return;
            HapticsRunner.Play(pad, low * Strength, high * Strength, duration);
        }

        // Hazır titreşimler (tek yerden ayarlanır)
        // Arayüz geri bildirimi tek yerden: titreşim + ses (menü gezinme ve seçim)
        public static void UiMove()
        {
            Play(0.05f, 0f, 0.04f);
            BrokenDice.Audio.SoundManager.Play(BrokenDice.Audio.SoundId.MenuGezinme);
        }

        public static void UiConfirm()
        {
            Play(0.3f, 0.7f, 0.15f);
            BrokenDice.Audio.SoundManager.Play(BrokenDice.Audio.SoundId.MenuSecim);
        }
        public static void UiDenied()
        {
            Play(0.6f, 0.2f, 0.18f);
            BrokenDice.Audio.SoundManager.Play(BrokenDice.Audio.SoundId.Reddedildi);
        }
        public static void Throw() => Play(0.08f, 0.04f, 0.05f);
        public static void Hit(bool critical)
        {
            if (critical) Play(0.6f, 0.9f, 0.22f);
            else Play(0.2f, 0.25f, 0.08f);
        }
        public static void Hurt() => Play(0.8f, 0.5f, 0.25f);
        public static void Death() => Play(1f, 1f, 0.5f);
        public static void Dash() => Play(0.1f, 0.15f, 0.06f);
    }

    /// <summary>Titreşimi süre sonunda durduran gizli yardımcı.</summary>
    public class HapticsRunner : MonoBehaviour
    {
        private static HapticsRunner instance;
        private Gamepad pad;
        private float endTime;
        private float strength;

        public static void Play(Gamepad gamepad, float low, float high, float duration)
        {
            if (instance == null)
            {
                GameObject go = new GameObject("[Haptics]") { hideFlags = HideFlags.HideInHierarchy };
                DontDestroyOnLoad(go);
                instance = go.AddComponent<HapticsRunner>();
            }

            float s = low + high;
            if (instance.pad != null && Time.unscaledTime < instance.endTime && s < instance.strength) return;

            instance.pad = gamepad;
            instance.strength = s;
            instance.endTime = Time.unscaledTime + duration;
            gamepad.SetMotorSpeeds(Mathf.Clamp01(low), Mathf.Clamp01(high));
        }

        private void Update()
        {
            if (pad != null && Time.unscaledTime >= endTime)
            {
                pad.SetMotorSpeeds(0f, 0f);
                pad = null;
                strength = 0f;
            }
        }

        private void OnDisable()
        {
            if (pad != null) pad.SetMotorSpeeds(0f, 0f);
        }
    }
}
