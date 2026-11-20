#if UNITY_EDITOR || DEVELOPMENT_BUILD
namespace BrokenDice.DevTools
{
    /// <summary>
    /// GÖRÜNÜM sekmesi: ekranın sağ üst köşesindeki FPS ve düşman sayısı göstergelerini ayrı ayrı açıp kapatır.
    /// Açık seçilen göstergeler panel kapalıyken ve sahneler arasında görünmeye devam eder; kayda yazılmaz.
    /// </summary>
    public class DevViewTab : IDevTab
    {
        public string Title => "GÖRÜNÜM";

        public void Build(DevPanelView view, DevPanel panel)
        {
            view.AddHeader("SAĞ ÜST GÖSTERGE · panel kapalıyken de görünür · kayda yazılmaz");
            view.AddOption("FPS göstergesi",
                () => DevSession.ShowFps ? "AÇIK" : "KAPALI",
                _ => DevSession.ShowFps = !DevSession.ShowFps);
            view.AddOption("Düşman sayısı",
                () => DevSession.ShowEnemyCount ? "AÇIK" : "KAPALI",
                _ => DevSession.ShowEnemyCount = !DevSession.ShowEnemyCount);

            if (DpsMeter.Instance != null)
            {
                view.AddHeader("DPS SAYACI · Oyun Alanı (R tuşuyla da sıfırlanır)");
                view.AddButton("DPS Sayacını Sıfırla", () => DpsMeter.Instance?.ResetStats());
            }
        }
    }
}
#endif
