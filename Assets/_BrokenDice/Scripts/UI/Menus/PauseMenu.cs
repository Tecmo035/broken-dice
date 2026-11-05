using BrokenDice.Core;
using BrokenDice.Player;
using BrokenDice.Rooms;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace BrokenDice.UI
{
    /// <summary>
    /// Duraklatma menüsü (Esc / kolda Start). Ana menü dışındaki her sahneye kendiliğinden eklenir.
    /// Devam Et · Ayarlar · Sığınak'a Dön (sadece zindanda) · Ana Menü · Oyundan Çık
    /// Başka bir ekran açıkken (Lütuf seçimi, Sığınak ekranları) ya da oyuncu ölüyken açılmaz.
    /// Aynı sahne kurulumunda tuş ipuçlarını ve dash göstergesini de ekler.
    /// </summary>
    public class PauseMenu : MonoBehaviour
    {
        public const string MainMenuScene = "MainMenu";
        public const string SanctuaryScene = "Sanctuary";

        private MenuPanel panel;
        private bool open;

        // ---------------------------------------------------------------- Kendiliğinden kurulum

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
            OnSceneLoaded(SceneManager.GetActiveScene(), LoadSceneMode.Single);
        }

        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (scene.name == MainMenuScene || FindAnyObjectByType<PauseMenu>() != null) return;
            GameObject go = new GameObject("[PauseMenu]");
            go.AddComponent<PauseMenu>();
            go.AddComponent<ControlsHint>();
            go.AddComponent<DashChargesHUD>();
        }

        private void Awake()
        {
            panel = MenuPanel.Create("PauseMenuCanvas", 60, true);
            panel.transform.SetParent(transform, false);
        }

        private void OnDestroy()
        {
            if (open) GamePause.Resume(this);
        }

        private void Update()
        {
            if (open) return;

            Keyboard kb = Keyboard.current;
            Gamepad pad = Gamepad.current;
            bool pressed = (kb != null && kb.escapeKey.wasPressedThisFrame) || (pad != null && pad.startButton.wasPressedThisFrame);
            if (!pressed) return;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            // Select + Start geliştirici panelini açar, duraklatma menüsünü değil
            if (pad != null && pad.selectButton.isPressed && pad.startButton.wasPressedThisFrame) return;
#endif

            // Başka bir ekran bu tuşla az önce kapandıysa ya da açıksa duraklatma açılmaz
            if (GamePause.IsPaused || GamePause.LastChangeFrame == Time.frameCount) return;
            PlayerRoot player = PlayerRoot.Instance;
            if (player != null && !player.Dice.IsAlive) return;

            Open();
        }

        private void Open()
        {
            open = true;
            GamePause.Pause(this);
            ShowMain();
        }

        private void Close()
        {
            open = false;
            panel.Hide();
            GamePause.Resume(this);
        }

        // ---------------------------------------------------------------- Sayfalar

        private void ShowMain()
        {
            panel.Clear();
            bool inDungeon = DungeonRun.Current != null;
            string where = inDungeon && DungeonRun.Current.Dungeon != null ? DungeonRun.Current.Dungeon.displayName : "";
            panel.SetTitle("DURAKLATILDI", where);
            panel.AddButton("Devam Et", Close);
            panel.AddButton("Ayarlar", () => SettingsMenu.Populate(panel, ShowMain));
            if (inDungeon && Application.CanStreamedLevelBeLoaded(SanctuaryScene))
            {
                panel.AddButton("Sığınak'a Dön", () => Confirm("Koşu bitecek. Kırıntıların korunur.", () => LoadScene(SanctuaryScene)));
            }
            if (Application.CanStreamedLevelBeLoaded(MainMenuScene))
            {
                panel.AddButton("Ana Menü", () => Confirm(inDungeon ? "Koşu bitecek. Kırıntıların korunur." : "İlerlemen kaydedilecek.", () => LoadScene(MainMenuScene)));
            }
            panel.AddButton("Oyundan Çık", () => Confirm(inDungeon ? "Koşu bitecek. Kırıntıların korunur." : "İlerlemen kaydedilecek.", Quit));
            panel.OnBack = Close;
            panel.Show();
        }

        private void Confirm(string message, System.Action yes)
        {
            panel.Clear();
            panel.SetTitle("EMİN MİSİN?", message);
            panel.AddButton("Hayır", ShowMain);
            panel.AddButton("Evet", yes);
            panel.OnBack = ShowMain;
            panel.Show();
        }

        private void LoadScene(string scene)
        {
            SaveSystem.Save();
            BrokenDice.Dungeons.DungeonSession.Selected = null;
            open = false;
            GamePause.Clear();
            SceneManager.LoadScene(scene);
        }

        private static void Quit()
        {
            SaveSystem.Save();
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }
    }
}
