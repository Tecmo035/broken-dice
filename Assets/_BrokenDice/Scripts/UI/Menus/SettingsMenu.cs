using System;
using BrokenDice.Core;
using UnityEngine;
using UnityEngine.InputSystem;

namespace BrokenDice.UI
{
    /// <summary>
    /// Ayarlar menüsü: kategori listesi ve her kategori için ayrı sayfa (Ses, Görüntü, Oynanış, Kontroller, Erişilebilirlik).
    /// Ana menü ve duraklatma menüsü aynı içeriği kullanır. Ayar değerleri GameSettings'te, tuşlar KeyBindings'te tutulur.
    /// Ekrandaki bütün yazılar aşağıdaki Yazilar bölümündedir (ileride çeviri buradan yapılacak).
    /// </summary>
    public static class SettingsMenu
    {
        // ---------------------------------------------------------------- Yazılar

        private static class Yazilar
        {
            public const string Baslik = "AYARLAR";
            public const string AltBaslik = "Bir kategori seç";
            public const string Degistir = "Değiştirmek için sol / sağ";
            public const string Geri = "Geri";
            public const string Varsayilan = "Varsayılana dön";
            public const string VarsayilanOnay = "Emin misin? Tekrar seç";
            public const string Acik = "Açık";
            public const string Kapali = "Kapalı";

            public static readonly string[] Kategoriler = { "Ses", "Görüntü", "Oynanış", "Kontroller", "Erişilebilirlik" };

            // Ses
            public const string GenelSes = "Genel ses";
            public const string Muzik = "Müzik";
            public const string Efektler = "Efektler";
            public const string Ambiyans = "Ambiyans";
            public const string ArayuzSesleri = "Arayüz sesleri";
            public const string ArkaPlandaSessiz = "Oyun arka plandayken sessiz";

            // Görüntü
            public const string EkranModu = "Ekran modu";
            public static readonly string[] EkranModlari = { "Tam ekran", "Kenarlıksız pencere", "Pencere" };
            public const string Cozunurluk = "Çözünürlük";
            public const string EkranCozunurlugu = "Ekranın kendi çözünürlüğü";
            public const string DikeySenkron = "Dikey senkron (VSync)";
            public const string FpsSiniri = "FPS sınırı";
            public const string Sinirsiz = "Sınırsız";
            public const string VsyncAcikNotu = "(dikey senkron açıkken geçersiz)";
            public const string GrafikKalitesi = "Grafik kalitesi";
            public static readonly string[] Kaliteler = { "Düşük", "Orta", "Yüksek", "Özel" };
            public const string Golgeler = "Gölgeler";
            public static readonly string[] GolgeSeviyeleri = { "Kapalı", "Düşük", "Orta", "Yüksek" };
            public const string KenarYumusatma = "Kenar yumuşatma";
            public static readonly string[] KenarSeviyeleri = { "Kapalı", "2x", "4x", "8x" };
            public const string CozunurlukOlcegi = "Çözünürlük ölçeği";
            public const string Parlaklik = "Parlaklık";
            public const string FpsGostergesi = "FPS göstergesi";

            // Oynanış
            public const string HasarSayilari = "Hasar sayıları";
            public const string DusmanCanBarlari = "Düşman can barları";
            public const string TusIpuclari = "Tuş ipuçları";
            public const string NisanYardimi = "Nişan yardımı (kol)";
            public static readonly string[] NisanSeviyeleri = { "Kapalı", "Düşük", "Normal" };
            public const string SinematikAtla = "İzlenmiş sinematikleri atla";

            // Kontroller
            public const string KlavyeBaslik = "Klavye tuşları: seç ve yeni tuşa bas";
            public static readonly string[] Eylemler = { "Kaçınma (dash)", "Etkileşim", "Geri çağırma", "Öfke (ulti)" };
            public const string TusBekleniyor = "Bir tuşa bas...  (Esc: vazgeç)";
            public const string TusAtanamaz = "Bu tuş atanamaz, başka bir tuşa bas";
            public const string SabitTuslar = "Hareket WASD · Zar at sol tık · Geri çağır sağ tık · Menü Esc (sabit)";
            public const string Titresim = "Kol titreşimi";
            public const string TitresimGucu = "Titreşim gücü";
            public const string OluBolge = "Kol ölü bölgesi";

            // Erişilebilirlik
            public const string EkranSarsintisi = "Ekran sarsıntısı";
            public const string ParlamalariAzalt = "Ekran parlamalarını azalt";
            public const string AgirCekimAzalt = "Ağır çekim ve vuruş donmasını azalt";
            public const string ArayuzBoyutu = "Arayüz boyutu";
            public const string YuksekKontrast = "Yüksek kontrastlı saldırı uyarıları";
        }

        private static readonly System.Globalization.CultureInfo Turkce = new System.Globalization.CultureInfo("tr-TR");

        // Varsayılana dön onayı bekleyen kategori (-1: yok)
        private static int resetArmed = -1;
        // Tuş bekleyen eylem (-1: yok) ve atanamayan tuşa basıldı mı
        private static int capturingAction = -1;
        private static bool reservedPressed;

        // ---------------------------------------------------------------- Kategori listesi

        public static void Populate(MenuPanel panel, Action back) => ShowRoot(panel, back, 0);

        private static void ShowRoot(MenuPanel panel, Action back, int select)
        {
            panel.Clear();
            panel.SetTitle(Yazilar.Baslik, Yazilar.AltBaslik);
            for (int i = 0; i < Yazilar.Kategoriler.Length; i++)
            {
                SettingsCategory category = (SettingsCategory)i;
                panel.AddButton(Yazilar.Kategoriler[i], () => ShowCategory(panel, back, category, 0));
            }
            panel.AddButton(Yazilar.Geri, back);
            panel.OnBack = back;
            panel.Show();
            panel.Selected = select;
        }

        // ---------------------------------------------------------------- Kategori sayfası

        private static void ShowCategory(MenuPanel panel, Action back, SettingsCategory category, int select)
        {
            resetArmed = -1;
            capturingAction = -1;
            panel.Clear();
            string name = Yazilar.Kategoriler[(int)category];
            panel.SetTitle(name.ToUpper(Turkce), category == SettingsCategory.Kontroller ? Yazilar.KlavyeBaslik : Yazilar.Degistir);

            switch (category)
            {
                case SettingsCategory.Ses: BuildAudio(panel); break;
                case SettingsCategory.Goruntu: BuildDisplay(panel); break;
                case SettingsCategory.Oynanis: BuildGameplay(panel); break;
                case SettingsCategory.Kontroller: BuildControls(panel); break;
                case SettingsCategory.Erisilebilirlik: BuildAccessibility(panel); break;
            }

            Action toRoot = () => ShowRoot(panel, back, (int)category);
            panel.AddValueButton(Yazilar.Varsayilan, () => resetArmed == (int)category ? Yazilar.VarsayilanOnay : "", () =>
            {
                // İlk seçim onay ister, ikincisi sıfırlar
                if (resetArmed != (int)category) { resetArmed = (int)category; return; }
                resetArmed = -1;
                GameSettings.ResetCategory(category);
                int keep = panel.Selected;
                ShowCategory(panel, back, category, keep);
            });
            panel.AddButton(Yazilar.Geri, toRoot);
            panel.OnBack = toRoot;
            panel.Show();
            panel.Selected = select;
        }

        private static void BuildAudio(MenuPanel panel)
        {
            Slider(panel, Yazilar.GenelSes, SettingId.MasterVolume);
            Slider(panel, Yazilar.Muzik, SettingId.MusicVolume);
            Slider(panel, Yazilar.Efektler, SettingId.SfxVolume);
            Slider(panel, Yazilar.Ambiyans, SettingId.AmbienceVolume);
            Slider(panel, Yazilar.ArayuzSesleri, SettingId.UiVolume);
            Toggle(panel, Yazilar.ArkaPlandaSessiz, SettingId.MuteInBackground);
        }

        private static void BuildDisplay(MenuPanel panel)
        {
            Choice(panel, Yazilar.EkranModu, SettingId.WindowMode, Yazilar.EkranModlari);
            panel.AddOption(Yazilar.Cozunurluk, ResolutionLabel, d => GameSettings.ChangeResolution(d));
            Toggle(panel, Yazilar.DikeySenkron, SettingId.VSync);
            panel.AddOption(Yazilar.FpsSiniri, () =>
            {
                int fps = GameSettings.FpsLimit;
                string value = fps > 0 ? fps.ToString() : Yazilar.Sinirsiz;
                return GameSettings.VSync ? $"{value}  <size=70%>{Yazilar.VsyncAcikNotu}</size>" : value;
            }, d => GameSettings.Change(SettingId.FpsLimit, d));
            Choice(panel, Yazilar.GrafikKalitesi, SettingId.GraphicsPreset, Yazilar.Kaliteler);
            Choice(panel, Yazilar.Golgeler, SettingId.Shadows, Yazilar.GolgeSeviyeleri);
            Choice(panel, Yazilar.KenarYumusatma, SettingId.AntiAliasing, Yazilar.KenarSeviyeleri);
            panel.AddOption(Yazilar.CozunurlukOlcegi, () => "%" + GameSettings.Get(SettingId.RenderScale) * 10, d => GameSettings.Change(SettingId.RenderScale, d));
            panel.AddOption(Yazilar.Parlaklik, () =>
            {
                int b = GameSettings.Brightness;
                return GameSettings.VolumeLabel(b + 5).Split(' ')[0] + "  " + (b > 0 ? "+" + b : b.ToString());
            }, d => GameSettings.Change(SettingId.Brightness, d));
            Toggle(panel, Yazilar.FpsGostergesi, SettingId.ShowFps);
        }

        private static void BuildGameplay(MenuPanel panel)
        {
            Toggle(panel, Yazilar.HasarSayilari, SettingId.DamageNumbers);
            Toggle(panel, Yazilar.DusmanCanBarlari, SettingId.EnemyHealthBars);
            Toggle(panel, Yazilar.TusIpuclari, SettingId.ShowHints);
            Choice(panel, Yazilar.NisanYardimi, SettingId.AimAssist, Yazilar.NisanSeviyeleri);
            Toggle(panel, Yazilar.SinematikAtla, SettingId.SkipSeenCinematics);
        }

        private static void BuildControls(MenuPanel panel)
        {
            for (int i = 0; i < KeyBindings.Count; i++)
            {
                int action = i;
                panel.AddValueButton(Yazilar.Eylemler[i], () => KeyLabel(action), () => BeginRebind(panel, action));
            }
            panel.AddOption(Yazilar.Titresim, () => OnOff(GameSettings.Vibration), _ =>
            {
                GameSettings.Change(SettingId.Vibration, 1);
                if (GameSettings.Vibration) Haptics.UiConfirm();
            });
            panel.AddOption(Yazilar.TitresimGucu, () => GameSettings.VolumeLabel(GameSettings.Get(SettingId.VibrationStrength)), d =>
            {
                GameSettings.Change(SettingId.VibrationStrength, d);
                Haptics.UiConfirm(); // yeni gücü hissettir
            });
            panel.AddOption(Yazilar.OluBolge, () => "%" + GameSettings.Get(SettingId.StickDeadzone) * 10, d => GameSettings.Change(SettingId.StickDeadzone, d));
            panel.SetTitle(Yazilar.Kategoriler[(int)SettingsCategory.Kontroller].ToUpper(Turkce), Yazilar.KlavyeBaslik + "\n<size=75%>" + Yazilar.SabitTuslar + "</size>");
        }

        private static void BuildAccessibility(MenuPanel panel)
        {
            panel.AddOption(Yazilar.EkranSarsintisi, () => GameSettings.VolumeLabel(GameSettings.Get(SettingId.ScreenShake)), d => GameSettings.Change(SettingId.ScreenShake, d));
            Toggle(panel, Yazilar.ParlamalariAzalt, SettingId.ReduceFlashes);
            Toggle(panel, Yazilar.AgirCekimAzalt, SettingId.ReduceSlowMotion);
            panel.AddOption(Yazilar.ArayuzBoyutu, () => "%" + GameSettings.Get(SettingId.UiScale), d => GameSettings.Change(SettingId.UiScale, d));
            Toggle(panel, Yazilar.YuksekKontrast, SettingId.HighContrastTelegraphs);
        }

        // ---------------------------------------------------------------- Tuş atama

        private static string KeyLabel(int action)
        {
            if (capturingAction != action) return KeyBindings.DisplayName((BindAction)action);
            return reservedPressed ? Yazilar.TusAtanamaz : Yazilar.TusBekleniyor;
        }

        private static void BeginRebind(MenuPanel panel, int action)
        {
            capturingAction = action;
            reservedPressed = false;
            panel.BeginCapture(() =>
            {
                Keyboard kb = Keyboard.current;
                Gamepad pad = Gamepad.current;
                bool cancel = (kb != null && kb.escapeKey.wasPressedThisFrame) || (pad != null && pad.buttonEast.wasPressedThisFrame);
                if (cancel)
                {
                    capturingAction = -1;
                    Haptics.UiMove();
                    return true;
                }
                if (!KeyBindings.TryReadPressedKey(out Key key)) return false;
                if (!KeyBindings.Set((BindAction)action, key))
                {
                    reservedPressed = true;
                    Haptics.UiDenied();
                    panel.Refresh();
                    return false;
                }
                capturingAction = -1;
                Haptics.UiConfirm();
                return true;
            });
        }

        // ---------------------------------------------------------------- Satır yardımcıları

        private static string OnOff(bool on) => on ? Yazilar.Acik : Yazilar.Kapali;

        private static void Slider(MenuPanel panel, string label, SettingId id)
        {
            panel.AddOption(label, () => GameSettings.VolumeLabel(GameSettings.Get(id)), d => GameSettings.Change(id, d));
        }

        private static void Toggle(MenuPanel panel, string label, SettingId id)
        {
            panel.AddOption(label, () => OnOff(GameSettings.IsOn(id)), _ => GameSettings.Change(id, 1));
        }

        private static void Choice(MenuPanel panel, string label, SettingId id, string[] names)
        {
            panel.AddOption(label, () => names[Mathf.Clamp(GameSettings.Get(id) - GameSettings.Min(id), 0, names.Length - 1)], d => GameSettings.Change(id, d));
        }

        private static string ResolutionLabel()
        {
            int w = GameSettings.ResolutionWidth;
            int h = GameSettings.ResolutionHeight;
            if (w <= 0 || h <= 0) return $"{Yazilar.EkranCozunurlugu} ({Screen.currentResolution.width}x{Screen.currentResolution.height})";
            return $"{w}x{h}";
        }
    }
}
