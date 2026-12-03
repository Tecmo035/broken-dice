using System;
using BrokenDice.Core;

namespace BrokenDice.UI
{
    /// <summary>Ayarlar sayfası: ana menü ve duraklatma menüsü aynı içeriği kullanır.</summary>
    public static class SettingsMenu
    {
        public static void Populate(MenuPanel panel, Action back)
        {
            panel.Clear();
            panel.SetTitle("AYARLAR", "Değiştirmek için sol / sağ");
            panel.AddOption("Genel ses", () => GameSettings.VolumeLabel(GameSettings.MasterStep), d => GameSettings.SetMasterStep(GameSettings.MasterStep + d));
            panel.AddOption("Müzik", () => GameSettings.VolumeLabel(GameSettings.MusicStep), d => GameSettings.SetMusicStep(GameSettings.MusicStep + d));
            panel.AddOption("Efektler", () => GameSettings.VolumeLabel(GameSettings.SfxStep), d => GameSettings.SetSfxStep(GameSettings.SfxStep + d));
            panel.AddOption("Ambiyans", () => GameSettings.VolumeLabel(GameSettings.AmbienceStep), d => GameSettings.SetAmbienceStep(GameSettings.AmbienceStep + d));
            panel.AddOption("Titreşim", () => GameSettings.Vibration ? "Açık" : "Kapalı", _ =>
            {
                GameSettings.SetVibration(!GameSettings.Vibration);
                if (GameSettings.Vibration) Haptics.UiConfirm();
            });
            panel.AddOption("Nişan yardımı", () => GameSettings.AimAssistLabels[GameSettings.AimAssist], d => GameSettings.SetAimAssist(GameSettings.AimAssist + d));
            panel.AddOption("Ekran sarsıntısı", () => GameSettings.ShakeLabels[GameSettings.ScreenShake], d => GameSettings.SetScreenShake(GameSettings.ScreenShake + d));
            panel.AddOption("Tuş ipuçları", () => GameSettings.ShowHints ? "Açık" : "Kapalı", _ => GameSettings.SetShowHints(!GameSettings.ShowHints));
            panel.AddButton("Geri", back);
            panel.OnBack = back;
            panel.Show();
        }
    }
}
