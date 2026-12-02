#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System.Collections;
using BrokenDice.Core;
using BrokenDice.Dungeons;
using BrokenDice.Player;
using BrokenDice.Rooms;
using BrokenDice.UI;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace BrokenDice.DevTools
{
    /// <summary>Geliştirici panelinin bir sekmesi.</summary>
    public interface IDevTab
    {
        string Title { get; }

        /// <summary>Sekmenin satırlarını kurar. Yapı değişince (örn. zindana girildi) panel yeniden çağırır.</summary>
        void Build(DevPanelView view, DevPanel panel);
    }

    /// <summary>
    /// Geliştirici paneli: oyun çalışırken değişiklikleri durdurmadan test etmek ve istenen bölüme atlamak için.
    /// Sadece Editor'de ve Development Build'de vardır; release build'e hiçbir kodu girmez.
    /// Sahneye eklemeye gerek yok: oyun açılınca kendini kurar ve sahneler arasında yaşar.
    ///
    /// Aç/kapa: klavyede F1, kolda Select + Start (önce Select'e bas).
    /// Açıkken oyun durmaz; oyuncu nişan alamaz ve atış yapamaz (kolla geziliyorsa hareket de kilitlenir).
    /// </summary>
    [DefaultExecutionOrder(-200)] // Oyuncu girdisinden (-100) önce: engelleme aynı karede geçerli olsun
    public class DevPanel : MonoBehaviour
    {
        [SerializeField, Tooltip("Zindan sahnesinin adı (Build Settings'te olmalı).")] private string dungeonScene = "TestDungeon";
        [SerializeField, Tooltip("Oyun Alanı sahnesinin adı (Build Settings'te olmalı).")] private string playgroundScene = DevSession.PlaygroundSceneName;
        [SerializeField, Tooltip("Değişen değerlerin (oda numarası, can...) yenilenme aralığı (gerçek zaman, sn).")] private float labelRefreshInterval = 0.25f;
        [SerializeField, Tooltip("Zindana geçerken ekran kararma süresi.")] private float fadeTime = 0.3f;

        private static DevPanel instance;

        private DevPanelView view;
        private IDevTab[] tabs;
        private int activeTab;
        private bool open;
        private bool loading;
        private float refreshTimer;
        private PlayerRoot blockedPlayer;
        private bool hadRun;
        private bool hadDpsMeter;
        private PlayerRoot lastPlayer;
        private int lastDiceCount = -1;
        private DevSpawnCursor spawnCursor;
        private DevEnemyTab enemyTab;

        public bool IsOpen => open;
        public DevPanelView View => view;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => instance = null;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            if (instance != null) return;
            GameObject go = new GameObject("[DevPanel]");
            DontDestroyOnLoad(go);
            go.AddComponent<DevPanel>();
        }

        private void Awake()
        {
            instance = this;
            view = DevPanelView.Create(transform);

            // Düşmanların doğacağı noktayı gösteren işaret (DÜŞMAN sekmesi açıkken)
            spawnCursor = new GameObject("DevSpawnCursor").AddComponent<DevSpawnCursor>();
            spawnCursor.transform.SetParent(transform, false);
            spawnCursor.IsOverPanel = view.ContainsScreenPoint;
            enemyTab = new DevEnemyTab(spawnCursor);

            // Zaman ölçeği uygulayıcı ve sağ üst göstergesi ([DevPanel] altında sahneler arası yaşar)
            GameObject timeScaleObj = new GameObject("DevTimeScale");
            timeScaleObj.transform.SetParent(transform, false);
            timeScaleObj.AddComponent<DevTimeScale>();

            DevOverlay.Create(transform);

            tabs = new IDevTab[]
            {
                new DevWorldTab(),
                new DevPlayerTab(),
                enemyTab,
                new DevBoonTab(),
                new DevTimeTab(),
                new DevViewTab(),
            };

            string[] names = new string[tabs.Length];
            for (int i = 0; i < tabs.Length; i++) names[i] = tabs[i].Title;
            view.SetTabs(names, SelectTab);
            view.SetActiveTab(0);
        }

        private void OnDestroy()
        {
            ReleaseInput();
            if (instance == this) instance = null;
        }

        // ---------------------------------------------------------------- Ana döngü

        private void Update()
        {
            DevSession.Tick();

            if (TogglePressed()) SetOpen(!open);
            UpdateInputBlock();
            spawnCursor.Shown = open && tabs[activeTab] == enemyTab;
            if (!open) return;

            // Zindana girildi/çıkıldı ya da oyuncu değişti: sekmenin yapısı değişir
            // Zar sayısı başka yerden değişti (Dayanıklılık eşiği / hikâye zarı, Kayda dön): zar satırları yeniden kurulur
            bool hasRun = DungeonRun.Current != null;
            bool hasDpsMeter = DpsMeter.Instance != null;
            if (hasRun != hadRun || hasDpsMeter != hadDpsMeter || PlayerRoot.Instance != lastPlayer || DiceCount() != lastDiceCount) Rebuild(true);

            view.HandleInput();

            refreshTimer -= Time.unscaledDeltaTime;
            if (refreshTimer <= 0f)
            {
                refreshTimer = labelRefreshInterval;
                view.RefreshLabels();
            }

            view.SetFooter(UIInput.UsingGamepad
                ? "Select+Start kapat · LB/RB sekme · D-pad gez · A seç"
                : "F1 kapat · PageUp/PageDown sekme · oklar gez · Enter seç · fare");
        }

        private static int DiceCount()
        {
            PlayerRoot player = PlayerRoot.Instance;
            return player != null && player.Dice != null ? player.Dice.SlotFaces.Count : -1;
        }

        private static bool TogglePressed()
        {
            Keyboard kb = Keyboard.current;
            if (kb != null && kb.f1Key.wasPressedThisFrame) return true;

            Gamepad pad = Gamepad.current;
            return pad != null
                && ((pad.selectButton.isPressed && pad.startButton.wasPressedThisFrame)
                    || (pad.startButton.isPressed && pad.selectButton.wasPressedThisFrame));
        }

        /// <summary>Paneli kapatır (ör. panelden başlatılan bir sahne oynarken).</summary>
        public void Close()
        {
            if (open) SetOpen(false);
        }

        private void SetOpen(bool value)
        {
            open = value;
            view.SetVisible(open);
            if (open) Rebuild(true);
        }

        /// <summary>Panel açıkken oyuncu nişan/atış girdisi almaz; kolla geziliyorsa hareket de kilitlenir.</summary>
        private void UpdateInputBlock()
        {
            PlayerRoot player = PlayerRoot.Instance;
            if (blockedPlayer != null && blockedPlayer != player) ReleaseInput();
            if (player == null || player.Input == null) return;

            player.Input.DevBlockCombat = open;
            player.Input.DevBlockAll = open && UIInput.UsingGamepad;
            blockedPlayer = player;
        }

        private void ReleaseInput()
        {
            if (blockedPlayer != null && blockedPlayer.Input != null)
            {
                blockedPlayer.Input.DevBlockCombat = false;
                blockedPlayer.Input.DevBlockAll = false;
            }
            blockedPlayer = null;
        }

        // ---------------------------------------------------------------- Sekmeler

        private void SelectTab(int index)
        {
            if (index < 0 || index >= tabs.Length) return;
            bool same = index == activeTab;
            activeTab = index;
            view.SetActiveTab(index);
            Rebuild(same);
        }

        /// <summary>Etkin sekmeyi baştan kurar (yapısı değişen düğmeler çağırır).</summary>
        public void Rebuild(bool keepSelection = true)
        {
            hadRun = DungeonRun.Current != null;
            hadDpsMeter = DpsMeter.Instance != null;
            lastPlayer = PlayerRoot.Instance;
            lastDiceCount = DiceCount();
            view.Clear(keepSelection);
            tabs[activeTab].Build(view, this);
            view.RefreshLabels();
        }

        // ---------------------------------------------------------------- Ortak işlemler

        /// <summary>
        /// Verilen numaralı bölümü (1 = 1-1, 9 = 1-9, 10 = 2-1 ...) "geliştirici koşusu" olarak başlatır.
        /// Açık olup olmadığına bakılmaz; kayıt yazılmaz, bitince ilerleme ve ödül verilmez.
        /// </summary>
        public void StartDungeon(int number)
        {
            if (loading) return;
            DungeonDefinition dungeon = WorldGenerator.CreateDungeon(number);
            if (dungeon == null)
            {
                Debug.LogError("[Broken Dice] DevPanel: Zindan üretilemedi. Resources/Dungeons/WorldCatalog dosyasını kontrol et.");
                return;
            }
            if (!Application.CanStreamedLevelBeLoaded(dungeonScene))
            {
                Debug.LogError($"[Broken Dice] DevPanel: '{dungeonScene}' sahnesi Build Settings'te yok.");
                return;
            }
            StartCoroutine(LoadDungeon(dungeon));
        }

        private IEnumerator LoadDungeon(DungeonDefinition dungeon)
        {
            loading = true;
            SetOpen(false);
            PlayerRoot player = PlayerRoot.Instance;
            if (player != null) player.Input.Locked = true;

            // Koşu sırasında toplanan Kırıntı kayda gitmesin: başlangıçtaki miktar saklanır
            DevSession.BeginDevRunCurrency();
            DungeonSession.Selected = dungeon;
            DungeonSession.DevRunDungeon = dungeon;

            yield return ScreenFader.FadeOut(fadeTime);
            GamePause.Clear();
            SceneManager.LoadScene(dungeonScene);
            loading = false;
        }

        /// <summary>
        /// Oyun Alanı test sahnesini (hedef mankenleri + DPS sayacı) geliştirici koşusu kuralıyla yükler;
        /// kayda yazılmaz.
        /// </summary>
        public void OpenPlayground()
        {
            if (loading) return;
            if (!Application.CanStreamedLevelBeLoaded(playgroundScene))
            {
                Debug.LogError($"[Broken Dice] DevPanel: '{playgroundScene}' sahnesi Build Settings'te yok. Menü: Broken Dice > Geliştirici > Oyun Alanı Oluştur");
                return;
            }
            StartCoroutine(LoadPlayground());
        }

        private IEnumerator LoadPlayground()
        {
            loading = true;
            SetOpen(false);
            PlayerRoot player = PlayerRoot.Instance;
            if (player != null) player.Input.Locked = true;

            // Geliştirici koşusu kuralı: Oyun Alanı'nda toplanan Kırıntı ve ilerleme kayda yazılmaz
            DevSession.EnterPlayground();
            DungeonSession.Selected = null;
            DungeonSession.DevRunDungeon = null;

            yield return ScreenFader.FadeOut(fadeTime);
            GamePause.Clear();
            SceneManager.LoadScene(playgroundScene);
            loading = false;
        }
    }
}
#endif
