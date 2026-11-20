#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System.Collections.Generic;
using BrokenDice.Core;
using BrokenDice.Dungeons;
using BrokenDice.Player;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace BrokenDice.DevTools
{
    /// <summary>
    /// Geliştirici panelinin oturumluk durumu. Hiçbiri diske yazılmaz; oyun kapanınca kaybolur.
    /// Sahne değişip yeni oyuncu doğunca ölümsüzlük ve zar listesi ona yeniden uygulanır.
    ///
    /// Geliştirici koşusunda Kırıntı: koşu başlarken miktarın anlık görüntüsü alınır. Koşu sırasında yerden
    /// toplanan Kırıntı hiçbir kayıt anında diske gitmez (SaveSystem bu değeri yazar) ve ölünce, koşu bitince
    /// ya da Sığınak'a dönülünce Kırıntı bu değere geri yüklenir. Paneldeki kalıcı düğmeler görüntüye de eklenir.
    /// </summary>
    public static class DevSession
    {
        /// <summary>Ölümsüzlük: oyuncu hasar almaz (zar çatlamaz).</summary>
        public static bool GodMode { get; set; }

        /// <summary>Panelden ayarlanan zar yüzleri. Boşsa kayıttaki (Loadout) zarlar kullanılır.</summary>
        public static List<int> DiceOverride { get; set; }

        /// <summary>Geliştirici koşusu başladığındaki Kırıntı (+ panelden kalıcı olarak eklenenler). Koşu yoksa boş.</summary>
        public static int? RunCurrencySnapshot { get; private set; }

        /// <summary>ZAMAN sekmesinden seçilen oyun hızı (1 = oyunun kendi hızı, panel dokunmaz).</summary>
        public static float TimeScale { get; set; } = 1f;

        /// <summary>ZAMAN sekmesindeki panel duraklatması açık mı?</summary>
        public static bool TimePaused { get; set; }

        /// <summary>GÖRÜNÜM sekmesi: sağ üstte FPS göstergesi görünsün mü?</summary>
        public static bool ShowFps { get; set; }

        /// <summary>GÖRÜNÜM sekmesi: sağ üstte sahnedeki düşman sayısı görünsün mü?</summary>
        public static bool ShowEnemyCount { get; set; }

        /// <summary>Oyun Alanı sahnesinin adı.</summary>
        public const string PlaygroundSceneName = "OyunAlani";

        /// <summary>Oyun Alanı geliştirici sahnesi şu an etkin mi? (Kırıntı ve ilerleme kayda yazılmaz.)</summary>
        public static bool InPlayground => inPlayground;

        private static PlayerRoot hooked;
        private static bool restoredForDeath;
        private static bool inPlayground;
        private static bool sceneHooked;

        // Panelden kalıcı eklenen Kırıntı, hangi koşuda eklendiği (RunStats.StartTime ile tanınır)
        private static int grantedThisRun;
        private static float grantRunStart = -1f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            GodMode = false;
            DiceOverride = null;
            RunCurrencySnapshot = null;
            TimeScale = 1f;
            TimePaused = false;
            ShowFps = false;
            ShowEnemyCount = false;
            hooked = null;
            restoredForDeath = false;
            inPlayground = false;
            if (sceneHooked)
            {
                SceneManager.sceneLoaded -= OnSceneLoaded;
                sceneHooked = false;
            }
            grantedThisRun = 0;
            grantRunStart = -1f;
        }

        /// <summary>Her karede panel çağırır.</summary>
        public static void Tick()
        {
            EnsureSceneHook();
            PlayerRoot player = PlayerRoot.Instance;
            HookPlayer(player);
            TrackDevRunCurrency(player);
        }

        /// <summary>
        /// Oyun Alanı'na geçerken çağrılır: geliştirici koşusu Kırıntı korumasını etkinleştirir,
        /// böylece sahnede toplanan Kırıntılar diske yazılmaz.
        /// </summary>
        public static void EnterPlayground()
        {
            EnsureSceneHook();
            inPlayground = true;
            BeginDevRunCurrency();
        }

        private static void EnsureSceneHook()
        {
            if (sceneHooked) return;
            sceneHooked = true;
            SceneManager.sceneLoaded += OnSceneLoaded;

            // Editörde doğrudan OyunAlani sahnesinde Play'e basıldıysa koruma hemen devreye girsin
            if (SceneManager.GetActiveScene().name == PlaygroundSceneName)
            {
                inPlayground = true;
                BeginDevRunCurrency();
            }
        }

        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            inPlayground = scene.name == PlaygroundSceneName;
            if (inPlayground) BeginDevRunCurrency();
        }

        /// <summary>Yeni bir oyuncu doğduysa oturum ayarlarını ona uygular.</summary>
        private static void HookPlayer(PlayerRoot player)
        {
            if (player == null || player == hooked || player.Dice == null) return;
            hooked = player;

            // Mevcut dokunulmazlık koşulu (dash) korunur, ölümsüzlük yanına eklenir
            System.Func<bool> previous = player.Dice.ExtraInvulnerability;
            player.Dice.ExtraInvulnerability = () => GodMode || (previous != null && previous());

            if (DiceOverride != null && DiceOverride.Count > 0) player.Dice.DevSetFaces(DiceOverride);
        }

        // ---------------------------------------------------------------- Geliştirici koşusu Kırıntısı

        /// <summary>Geliştirici koşusu başlarken çağrılır. Zaten bir koşu sürüyorsa ilk görüntü korunur.</summary>
        public static void BeginDevRunCurrency()
        {
            if (!RunCurrencySnapshot.HasValue) RunCurrencySnapshot = Currency.Amount;
        }

        /// <summary>Paneldeki kalıcı Kırıntı: geliştirici koşusu sürse de kalıcıdır (görüntüye de eklenir).</summary>
        public static void AddPermanentCurrency(int amount)
        {
            if (amount <= 0) return;

            // Koşu sürüyorsa bu koşunun hediyesi olarak sayılır (ölüm ekranındaki "Toplanan" miktardan düşülür)
            if (RunStats.Active)
            {
                if (grantRunStart != RunStats.StartTime)
                {
                    grantRunStart = RunStats.StartTime;
                    grantedThisRun = 0;
                }
                grantedThisRun += amount;
            }

            Currency.Add(amount);
            if (RunCurrencySnapshot.HasValue) RunCurrencySnapshot = RunCurrencySnapshot.Value + amount;
        }

        /// <summary>
        /// Son koşuda (sürüyor ya da yeni bitti) panelden eklenen Kırıntı. RunStats.CurrencyEarned bunları da sayar;
        /// ölüm ekranı yerden toplananı göstermek için bunu çıkarır.
        /// </summary>
        public static int PanelGrantsInLastRun => grantRunStart == RunStats.StartTime ? grantedThisRun : 0;

        /// <summary>Kırıntı'yı koşu başındaki değere geri yükler. endRun: görüntü bırakılır (koşu bitti).</summary>
        public static void RestoreRunCurrency(bool endRun)
        {
            if (!RunCurrencySnapshot.HasValue) return;
            if (Currency.Amount != RunCurrencySnapshot.Value) Currency.Load(RunCurrencySnapshot.Value);
            if (endRun) RunCurrencySnapshot = null;
        }

        /// <summary>Koşu bitince (Sığınak'a / ana menüye dönüş ya da normal zindana geçiş) ve ölünce geri yükler.</summary>
        private static void TrackDevRunCurrency(PlayerRoot player)
        {
            // Koşu (ya da Oyun Alanı) yoksa görüntü de kalmaz (bitince geri yüklenir ve bırakılır)
            bool devRun = DungeonSession.IsDevRun || inPlayground;
            if (!devRun) RestoreRunCurrency(true);

            // Ölüm: aynı zindan yeniden başlarsa koşu sürer, görüntü korunur
            bool dead = devRun && player != null && player.Dice != null && !player.Dice.IsAlive;
            if (dead && !restoredForDeath) RestoreRunCurrency(false);
            restoredForDeath = dead;
        }
    }
}
#endif
