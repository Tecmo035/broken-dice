using System;
using UnityEngine;

namespace BrokenDice.Core
{
    /// <summary>
    /// Oyuncu ayarları (Ayarlar menüsü). Kayıttan bağımsızdır: "Yeni Oyun" ayarları silmez.
    /// PlayerPrefs'te tutulur ve oyun açılırken yüklenir.
    /// </summary>
    public static class GameSettings
    {
        private const string VibrationKey = "bd_vibration";
        private const string AimAssistKey = "bd_aim_assist";
        private const string ShakeKey = "bd_screen_shake";
        private const string HintsKey = "bd_hints";
        private const string MasterKey = "bd_vol_master";
        private const string MusicKey = "bd_vol_music";
        private const string SfxKey = "bd_vol_sfx";
        private const string AmbienceKey = "bd_vol_ambience";

        /// <summary>Ses kaydırıcılarının adım sayısı (0–10 → %0–%100).</summary>
        public const int VolumeSteps = 10;

        public static readonly string[] AimAssistLabels = { "Kapalı", "Düşük", "Normal" };
        public static readonly string[] ShakeLabels = { "Kapalı", "%50", "%100" };

        /// <summary>Kol titreşimi.</summary>
        public static bool Vibration { get; private set; } = true;
        /// <summary>Nişan yardımı seviyesi: 0 kapalı, 1 düşük, 2 normal.</summary>
        public static int AimAssist { get; private set; } = 2;
        /// <summary>Ekran sarsıntısı seviyesi: 0 kapalı, 1 yarım, 2 tam.</summary>
        public static int ScreenShake { get; private set; } = 2;
        /// <summary>Tuş ipuçları ekranda görünsün mü?</summary>
        public static bool ShowHints { get; private set; } = true;

        /// <summary>Nişan yardımının açı ve zar mıknatısına uygulanan çarpanı.</summary>
        public static float AimAssistFactor => AimAssist == 0 ? 0f : AimAssist == 1 ? 0.5f : 1f;
        /// <summary>Ekran sarsıntısı çarpanı.</summary>
        public static float ShakeFactor => ScreenShake == 0 ? 0f : ScreenShake == 1 ? 0.5f : 1f;

        public static event Action Changed;

        // Ses düzeyleri (adım: 0–10)
        public static int MasterStep { get; private set; } = 10;
        public static int MusicStep { get; private set; } = 8;
        public static int SfxStep { get; private set; } = 10;
        public static int AmbienceStep { get; private set; } = 8;

        public static float MasterVolume => MasterStep / (float)VolumeSteps;
        public static float MusicVolume => MusicStep / (float)VolumeSteps;
        public static float SfxVolume => SfxStep / (float)VolumeSteps;
        public static float AmbienceVolume => AmbienceStep / (float)VolumeSteps;

        /// <summary>Ses kaydırıcısının ekrandaki hâli: ■■■■■□□□□□ %50</summary>
        public static string VolumeLabel(int step)
        {
            return new string('■', step) + new string('□', VolumeSteps - step) + "  %" + step * 10;
        }

        public static void SetMasterStep(int value) { MasterStep = Mathf.Clamp(value, 0, VolumeSteps); Save(); }
        public static void SetMusicStep(int value) { MusicStep = Mathf.Clamp(value, 0, VolumeSteps); Save(); }
        public static void SetSfxStep(int value) { SfxStep = Mathf.Clamp(value, 0, VolumeSteps); Save(); }
        public static void SetAmbienceStep(int value) { AmbienceStep = Mathf.Clamp(value, 0, VolumeSteps); Save(); }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Load()
        {
            Vibration = PlayerPrefs.GetInt(VibrationKey, 1) == 1;
            AimAssist = Mathf.Clamp(PlayerPrefs.GetInt(AimAssistKey, 2), 0, 2);
            ScreenShake = Mathf.Clamp(PlayerPrefs.GetInt(ShakeKey, 2), 0, 2);
            ShowHints = PlayerPrefs.GetInt(HintsKey, 1) == 1;
            MasterStep = Mathf.Clamp(PlayerPrefs.GetInt(MasterKey, 10), 0, VolumeSteps);
            MusicStep = Mathf.Clamp(PlayerPrefs.GetInt(MusicKey, 8), 0, VolumeSteps);
            SfxStep = Mathf.Clamp(PlayerPrefs.GetInt(SfxKey, 10), 0, VolumeSteps);
            AmbienceStep = Mathf.Clamp(PlayerPrefs.GetInt(AmbienceKey, 8), 0, VolumeSteps);
            Apply();
        }

        public static void SetVibration(bool value) { Vibration = value; Save(); }
        public static void SetAimAssist(int value) { AimAssist = (value % 3 + 3) % 3; Save(); }
        public static void SetScreenShake(int value) { ScreenShake = (value % 3 + 3) % 3; Save(); }
        public static void SetShowHints(bool value) { ShowHints = value; Save(); }

        private static void Save()
        {
            PlayerPrefs.SetInt(VibrationKey, Vibration ? 1 : 0);
            PlayerPrefs.SetInt(AimAssistKey, AimAssist);
            PlayerPrefs.SetInt(ShakeKey, ScreenShake);
            PlayerPrefs.SetInt(HintsKey, ShowHints ? 1 : 0);
            PlayerPrefs.SetInt(MasterKey, MasterStep);
            PlayerPrefs.SetInt(MusicKey, MusicStep);
            PlayerPrefs.SetInt(SfxKey, SfxStep);
            PlayerPrefs.SetInt(AmbienceKey, AmbienceStep);
            PlayerPrefs.Save();
            Apply();
            Changed?.Invoke();
        }

        private static void Apply()
        {
            Haptics.Strength = Vibration ? 1f : 0f;
        }
    }
}
