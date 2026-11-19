#if UNITY_EDITOR || DEVELOPMENT_BUILD
using UnityEngine;

namespace BrokenDice.DevTools
{
    /// <summary>
    /// ZAMAN sekmesi: oyun hızı seçenekleri (0.25x, 0.5x, 1x, 2x) ve panelin kendi duraklatma düğmesi.
    /// Seçili değerler DevSession içinde tutulur; panel kapansa veya sahne değişse de oturum boyunca korunur.
    /// Hiçbir şey kayda yazılmaz.
    /// </summary>
    public class DevTimeTab : IDevTab
    {
        private static readonly float[] Speeds = { 0.25f, 0.5f, 1f, 2f };
        private static readonly string[] SpeedLabels = { "0.25x", "0.5x", "1x", "2x" };
        private static readonly string[] SelectedSpeedLabels =
        {
            "0.25x  [SEÇİLİ]",
            "0.5x  [SEÇİLİ]",
            "1x  [SEÇİLİ]",
            "2x  [SEÇİLİ]",
        };
        private static readonly string[] ResumeLabels =
        {
            "Devam et (0.25x)",
            "Devam et (0.5x)",
            "Devam et (1x)",
            "Devam et (2x)",
        };
        private static readonly string[] StatusLabels =
        {
            "OTURUM · kayda yazılmaz\nŞU AN: 0.25x",
            "OTURUM · kayda yazılmaz\nŞU AN: 0.5x",
            "OTURUM · kayda yazılmaz\nŞU AN: 1x (panel zamana dokunmaz)",
            "OTURUM · kayda yazılmaz\nŞU AN: 2x",
        };
        private static readonly string[] PausedStatusLabels =
        {
            "OTURUM · kayda yazılmaz\nŞU AN: DURAKLATILDI (dönüş: 0.25x)",
            "OTURUM · kayda yazılmaz\nŞU AN: DURAKLATILDI (dönüş: 0.5x)",
            "OTURUM · kayda yazılmaz\nŞU AN: DURAKLATILDI (dönüş: 1x)",
            "OTURUM · kayda yazılmaz\nŞU AN: DURAKLATILDI (dönüş: 2x)",
        };

        private const string PauseLabel = "Duraklat";
        private const string GameOverrideStatus = "OTURUM · oyun kendi zamanını yönetiyor (bitince seçili hız uygulanır)";

        public string Title => "ZAMAN";

        public void Build(DevPanelView view, DevPanel panel)
        {
            view.AddHeader(StatusHeader);

            view.AddHeader("OYUN HIZI · 1x seçiliyken panel zamana dokunmaz");
            for (int i = 0; i < Speeds.Length; i++)
            {
                int index = i;
                view.AddButton(() => SpeedButtonLabel(index), () => DevSession.TimeScale = Speeds[index]);
            }

            view.AddHeader("DURAKLATMA · panelin kendi duraklatması, tekrar basınca seçili hıza döner");
            view.AddButton(PauseButtonLabel, () => DevSession.TimePaused = !DevSession.TimePaused);
        }

        private static int CurrentSpeedIndex()
        {
            float current = DevSession.TimeScale;
            for (int i = 0; i < Speeds.Length; i++)
            {
                if (Mathf.Abs(current - Speeds[i]) < 0.01f) return i;
            }
            return 2; // Varsayılan: 1x
        }

        private static string SpeedButtonLabel(int index)
        {
            return index == CurrentSpeedIndex() ? SelectedSpeedLabels[index] : SpeedLabels[index];
        }

        private static string PauseButtonLabel()
        {
            return DevSession.TimePaused ? ResumeLabels[CurrentSpeedIndex()] : PauseLabel;
        }

        private static string StatusHeader()
        {
            if (DevTimeScale.IsGameOverriding) return GameOverrideStatus;
            int index = CurrentSpeedIndex();
            return DevSession.TimePaused ? PausedStatusLabels[index] : StatusLabels[index];
        }
    }
}
#endif
