using System;
using System.Collections.Generic;
using UnityEngine;

namespace BrokenDice.Core
{
    /// <summary>Ayarlar menüsündeki kategoriler (her biri ayrı sayfa).</summary>
    public enum SettingsCategory { Ses, Goruntu, Oynanis, Kontroller, Erisilebilirlik }

    /// <summary>Ayar kimlikleri. Değerler PlayerPrefs anahtarıyla saklanır; sıralama kayda etki etmez.</summary>
    public enum SettingId
    {
        // Ses
        MasterVolume, MusicVolume, SfxVolume, AmbienceVolume, UiVolume, MuteInBackground,
        // Görüntü
        WindowMode, VSync, FpsLimit, GraphicsPreset, Shadows, AntiAliasing, RenderScale, Brightness, ShowFps,
        // Oynanış
        DamageNumbers, EnemyHealthBars, ShowHints, AimAssist, SkipSeenCinematics,
        // Kontroller
        Vibration, VibrationStrength, StickDeadzone,
        // Erişilebilirlik
        ScreenShake, ReduceFlashes, ReduceSlowMotion, UiScale, HighContrastTelegraphs
    }

    /// <summary>
    /// Oyuncu ayarları (Ayarlar menüsü). Kayıttan bağımsızdır: "Yeni Oyun" ayarları silmez.
    /// PlayerPrefs'te tutulur ve oyun açılırken yüklenir. Ayarların oyuna uygulanması:
    /// ses SoundManager'da, görüntü ve erişilebilirlik SettingsRuntime'da, diğerleri ilgili sistemlerde okunur.
    /// </summary>
    public static class GameSettings
    {
        /// <summary>Ses kaydırıcılarının adım sayısı (0–10 → %0–%100).</summary>
        public const int VolumeSteps = 10;

        /// <summary>FPS sınırı seçenekleri (0 = sınırsız).</summary>
        public static readonly int[] FpsLimits = { 30, 60, 120, 144, 0 };

        /// <summary>Kenar yumuşatma (MSAA) örnek sayıları.</summary>
        public static readonly int[] MsaaSamples = { 1, 2, 4, 8 };

        /// <summary>Grafik hazır ayarları: gölge, kenar yumuşatma, çözünürlük ölçeği (Düşük, Orta, Yüksek).</summary>
        private static readonly int[,] Presets = { { 1, 0, 7 }, { 2, 1, 9 }, { 3, 2, 10 } };

        /// <summary>Hazır ayara uymayan elle yapılmış grafik seçimi.</summary>
        public const int CustomPreset = 3;

        private sealed class Setting
        {
            public string key;
            public SettingsCategory category;
            public int def, min, max;
            public bool wrap;
            public int value;
        }

        private static readonly Dictionary<SettingId, Setting> settings = new Dictionary<SettingId, Setting>();

        public static event Action Changed;

        static GameSettings()
        {
            // Anahtar, kategori, varsayılan, en az, en çok, döngülü mü
            Def(SettingId.MasterVolume, "bd_vol_master", SettingsCategory.Ses, 10, 0, VolumeSteps);
            Def(SettingId.MusicVolume, "bd_vol_music", SettingsCategory.Ses, 8, 0, VolumeSteps);
            Def(SettingId.SfxVolume, "bd_vol_sfx", SettingsCategory.Ses, 10, 0, VolumeSteps);
            Def(SettingId.AmbienceVolume, "bd_vol_ambience", SettingsCategory.Ses, 8, 0, VolumeSteps);
            Def(SettingId.UiVolume, "bd_vol_ui", SettingsCategory.Ses, 8, 0, VolumeSteps);
            Def(SettingId.MuteInBackground, "bd_mute_bg", SettingsCategory.Ses, 1, 0, 1, true);

            Def(SettingId.WindowMode, "bd_window_mode", SettingsCategory.Goruntu, 0, 0, 2, true);
            Def(SettingId.VSync, "bd_vsync", SettingsCategory.Goruntu, 1, 0, 1, true);
            Def(SettingId.FpsLimit, "bd_fps_limit", SettingsCategory.Goruntu, FpsLimits.Length - 1, 0, FpsLimits.Length - 1, true);
            Def(SettingId.GraphicsPreset, "bd_gfx_preset", SettingsCategory.Goruntu, 2, 0, CustomPreset, true);
            Def(SettingId.Shadows, "bd_gfx_shadows", SettingsCategory.Goruntu, 3, 0, 3, true);
            Def(SettingId.AntiAliasing, "bd_gfx_msaa", SettingsCategory.Goruntu, 2, 0, MsaaSamples.Length - 1, true);
            Def(SettingId.RenderScale, "bd_gfx_scale", SettingsCategory.Goruntu, 10, 5, 10);
            Def(SettingId.Brightness, "bd_brightness", SettingsCategory.Goruntu, 0, -5, 5);
            Def(SettingId.ShowFps, "bd_show_fps", SettingsCategory.Goruntu, 0, 0, 1, true);

            Def(SettingId.DamageNumbers, "bd_damage_numbers", SettingsCategory.Oynanis, 1, 0, 1, true);
            Def(SettingId.EnemyHealthBars, "bd_enemy_bars", SettingsCategory.Oynanis, 1, 0, 1, true);
            Def(SettingId.ShowHints, "bd_hints", SettingsCategory.Oynanis, 1, 0, 1, true);
            Def(SettingId.AimAssist, "bd_aim_assist", SettingsCategory.Oynanis, 2, 0, 2, true);
            Def(SettingId.SkipSeenCinematics, "bd_skip_seen_cine", SettingsCategory.Oynanis, 0, 0, 1, true);

            Def(SettingId.Vibration, "bd_vibration", SettingsCategory.Kontroller, 1, 0, 1, true);
            Def(SettingId.VibrationStrength, "bd_vibration_str", SettingsCategory.Kontroller, 10, 1, 10);
            Def(SettingId.StickDeadzone, "bd_deadzone", SettingsCategory.Kontroller, 2, 1, 5);

            Def(SettingId.ScreenShake, "bd_shake_step", SettingsCategory.Erisilebilirlik, 10, 0, 10);
            Def(SettingId.ReduceFlashes, "bd_reduce_flash", SettingsCategory.Erisilebilirlik, 0, 0, 1, true);
            Def(SettingId.ReduceSlowMotion, "bd_reduce_slowmo", SettingsCategory.Erisilebilirlik, 0, 0, 1, true);
            Def(SettingId.UiScale, "bd_ui_scale", SettingsCategory.Erisilebilirlik, 100, 80, 130);
            Def(SettingId.HighContrastTelegraphs, "bd_contrast_tele", SettingsCategory.Erisilebilirlik, 0, 0, 1, true);
        }

        private static void Def(SettingId id, string key, SettingsCategory category, int def, int min, int max, bool wrap = false)
        {
            settings[id] = new Setting { key = key, category = category, def = def, min = min, max = max, wrap = wrap, value = def };
        }

        // ---------------------------------------------------------------- Genel erişim

        public static int Get(SettingId id) => settings[id].value;
        public static bool IsOn(SettingId id) => settings[id].value != 0;
        public static int Min(SettingId id) => settings[id].min;
        public static int Max(SettingId id) => settings[id].max;
        public static SettingsCategory CategoryOf(SettingId id) => settings[id].category;

        /// <summary>Değeri delta kadar değiştirir (döngülü ayarlar başa sarar, diğerleri sınırda durur).</summary>
        public static void Change(SettingId id, int delta)
        {
            Setting s = settings[id];
            // Arayüz ölçeği yüzde olarak saklanır, %10'luk adımlarla değişir
            int next = s.value + delta * (id == SettingId.UiScale ? 10 : 1);
            if (s.wrap)
            {
                int range = s.max - s.min + 1;
                next = ((next - s.min) % range + range) % range + s.min;
            }
            Set(id, next);
        }

        public static void Set(SettingId id, int value)
        {
            Setting s = settings[id];
            s.value = Mathf.Clamp(value, s.min, s.max);

            // Grafik hazır ayarı alt ayarları belirler; alt ayar değişince hazır ayar yeniden hesaplanır
            if (id == SettingId.GraphicsPreset && s.value != CustomPreset) ApplyPreset(s.value);
            else if (id == SettingId.Shadows || id == SettingId.AntiAliasing || id == SettingId.RenderScale) settings[SettingId.GraphicsPreset].value = MatchPreset();
            else if (id == SettingId.GraphicsPreset) s.value = MatchPreset();

            Save();
        }

        /// <summary>Bir kategorinin bütün ayarlarını varsayılana döndürür.</summary>
        public static void ResetCategory(SettingsCategory category)
        {
            foreach (Setting s in settings.Values)
                if (s.category == category) s.value = s.def;
            if (category == SettingsCategory.Goruntu) ResetResolution();
            if (category == SettingsCategory.Kontroller) KeyBindings.ResetDefaults();
            Save();
        }

        private static void ApplyPreset(int preset)
        {
            settings[SettingId.Shadows].value = Presets[preset, 0];
            settings[SettingId.AntiAliasing].value = Presets[preset, 1];
            settings[SettingId.RenderScale].value = Presets[preset, 2];
        }

        private static int MatchPreset()
        {
            for (int p = 0; p < Presets.GetLength(0); p++)
            {
                if (settings[SettingId.Shadows].value == Presets[p, 0]
                    && settings[SettingId.AntiAliasing].value == Presets[p, 1]
                    && settings[SettingId.RenderScale].value == Presets[p, 2]) return p;
            }
            return CustomPreset;
        }

        // ---------------------------------------------------------------- Ses

        public static int MasterStep => Get(SettingId.MasterVolume);
        public static int MusicStep => Get(SettingId.MusicVolume);
        public static int SfxStep => Get(SettingId.SfxVolume);
        public static int AmbienceStep => Get(SettingId.AmbienceVolume);

        public static float MasterVolume => MasterStep / (float)VolumeSteps;
        public static float MusicVolume => MusicStep / (float)VolumeSteps;
        public static float SfxVolume => SfxStep / (float)VolumeSteps;
        public static float AmbienceVolume => AmbienceStep / (float)VolumeSteps;
        public static float UiVolume => Get(SettingId.UiVolume) / (float)VolumeSteps;
        public static bool MuteInBackground => IsOn(SettingId.MuteInBackground);

        /// <summary>Kaydırıcının ekrandaki hâli: ■■■■■□□□□□ %50</summary>
        public static string VolumeLabel(int step)
        {
            return new string('■', step) + new string('□', VolumeSteps - step) + "  %" + step * 10;
        }

        // ---------------------------------------------------------------- Görüntü

        /// <summary>0 tam ekran, 1 kenarlıksız pencere, 2 pencere.</summary>
        public static int WindowMode => Get(SettingId.WindowMode);
        public static bool VSync => IsOn(SettingId.VSync);
        /// <summary>Hedef kare hızı (0 = sınırsız).</summary>
        public static int FpsLimit => FpsLimits[Get(SettingId.FpsLimit)];
        /// <summary>Gölge kalitesi: 0 kapalı, 1 düşük, 2 orta, 3 yüksek.</summary>
        public static int Shadows => Get(SettingId.Shadows);
        public static int Msaa => MsaaSamples[Get(SettingId.AntiAliasing)];
        public static float RenderScale => Get(SettingId.RenderScale) / 10f;
        /// <summary>Parlaklık adımı (-5..5); 0 dokunulmamış görüntü.</summary>
        public static int Brightness => Get(SettingId.Brightness);
        public static bool ShowFps => IsOn(SettingId.ShowFps);

        private const string ResWidthKey = "bd_res_w";
        private const string ResHeightKey = "bd_res_h";

        /// <summary>Seçili çözünürlük (0 = ekranın kendi çözünürlüğü).</summary>
        public static int ResolutionWidth { get; private set; }
        public static int ResolutionHeight { get; private set; }

        /// <summary>Ekranın desteklediği çözünürlükler (tekrarsız, küçükten büyüğe).</summary>
        public static List<Vector2Int> AvailableResolutions()
        {
            List<Vector2Int> list = new List<Vector2Int>();
            foreach (Resolution r in Screen.resolutions)
            {
                Vector2Int v = new Vector2Int(r.width, r.height);
                if (v.x >= 800 && !list.Contains(v)) list.Add(v);
            }
            if (list.Count == 0) list.Add(new Vector2Int(Screen.currentResolution.width, Screen.currentResolution.height));
            return list;
        }

        /// <summary>Çözünürlüğü listede bir sonraki/önceki seçeneğe geçirir.</summary>
        public static void ChangeResolution(int delta)
        {
            List<Vector2Int> list = AvailableResolutions();
            int index = list.IndexOf(new Vector2Int(ResolutionWidth, ResolutionHeight));
            if (index < 0) index = list.Count - 1;
            index = ((index + delta) % list.Count + list.Count) % list.Count;
            ResolutionWidth = list[index].x;
            ResolutionHeight = list[index].y;
            Save();
        }

        private static void ResetResolution()
        {
            ResolutionWidth = 0;
            ResolutionHeight = 0;
        }

        // ---------------------------------------------------------------- Oynanış

        public static bool DamageNumbers => IsOn(SettingId.DamageNumbers);
        public static bool EnemyHealthBars => IsOn(SettingId.EnemyHealthBars);
        /// <summary>Tuş ipuçları ekranda görünsün mü?</summary>
        public static bool ShowHints => IsOn(SettingId.ShowHints);
        /// <summary>Nişan yardımı seviyesi: 0 kapalı, 1 düşük, 2 normal.</summary>
        public static int AimAssist => Get(SettingId.AimAssist);
        /// <summary>Nişan yardımının açı ve zar mıknatısına uygulanan çarpanı.</summary>
        public static float AimAssistFactor => AimAssist == 0 ? 0f : AimAssist == 1 ? 0.5f : 1f;
        public static bool SkipSeenCinematics => IsOn(SettingId.SkipSeenCinematics);

        // ---------------------------------------------------------------- Kontroller

        /// <summary>Kol titreşimi.</summary>
        public static bool Vibration => IsOn(SettingId.Vibration);
        public static float VibrationStrength => Get(SettingId.VibrationStrength) / 10f;
        /// <summary>Kol çubuklarının ölü bölgesi (0.1–0.5).</summary>
        public static float StickDeadzone => Get(SettingId.StickDeadzone) / 10f;

        // ---------------------------------------------------------------- Erişilebilirlik

        /// <summary>Ekran sarsıntısı çarpanı (0–1).</summary>
        public static float ShakeFactor => Get(SettingId.ScreenShake) / 10f;
        public static bool ReduceFlashes => IsOn(SettingId.ReduceFlashes);
        public static bool ReduceSlowMotion => IsOn(SettingId.ReduceSlowMotion);
        /// <summary>Arayüz ölçeği (0.8–1.3).</summary>
        public static float UiScale => Get(SettingId.UiScale) / 100f;
        public static bool HighContrastTelegraphs => IsOn(SettingId.HighContrastTelegraphs);

        // ---------------------------------------------------------------- Kayıt

        // Eski sürümün 3 kademeli sarsıntı ayarı (0 kapalı, 1 yarım, 2 tam): bir kez yeni ayara aktarılır
        private const string LegacyShakeKey = "bd_screen_shake";

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Load()
        {
            foreach (Setting s in settings.Values)
                s.value = Mathf.Clamp(PlayerPrefs.GetInt(s.key, s.def), s.min, s.max);

            Setting shake = settings[SettingId.ScreenShake];
            if (!PlayerPrefs.HasKey(shake.key) && PlayerPrefs.HasKey(LegacyShakeKey))
                shake.value = Mathf.Clamp(PlayerPrefs.GetInt(LegacyShakeKey, 2), 0, 2) * 5;

            ResolutionWidth = PlayerPrefs.GetInt(ResWidthKey, 0);
            ResolutionHeight = PlayerPrefs.GetInt(ResHeightKey, 0);
            KeyBindings.Load();
            Apply();
        }

        private static void Save()
        {
            foreach (Setting s in settings.Values) PlayerPrefs.SetInt(s.key, s.value);
            PlayerPrefs.SetInt(ResWidthKey, ResolutionWidth);
            PlayerPrefs.SetInt(ResHeightKey, ResolutionHeight);
            PlayerPrefs.Save();
            Apply();
            Changed?.Invoke();
        }

        /// <summary>Tuş atamaları değişince menünün ve ipuçlarının yenilenmesi için.</summary>
        internal static void NotifyChanged() => Changed?.Invoke();

        private static void Apply()
        {
            Haptics.Strength = Vibration ? VibrationStrength : 0f;
        }
    }
}
