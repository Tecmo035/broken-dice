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
