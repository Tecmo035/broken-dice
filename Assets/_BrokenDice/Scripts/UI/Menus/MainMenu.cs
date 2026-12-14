using BrokenDice.Core;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace BrokenDice.UI
{
    /// <summary>
    /// Ana menü (MainMenu sahnesi): Devam Et (son oynanan yuvada kayıt varsa) · Kayıt Yuvaları · Ayarlar · Oyundan Çık.
    /// Kayıt Yuvaları 4 yuvayı yan yana kartlar olarak gösterir: dolu yuva devam eder, boş yuva yeni oyun başlatır.
    /// Ayarlar kayıttan bağımsızdır, silinmez. Oyun her zaman Sığınak'ta başlar.
    /// </summary>
    public class MainMenu : MonoBehaviour
    {
        [SerializeField] private string sanctuaryScene = PauseMenu.SanctuaryScene;

        private MenuPanel panel;
        private SaveSlotScreen slots;

        private void Start()
        {
            GamePause.Clear();
            Time.timeScale = 1f;
            panel = MenuPanel.Create("MainMenuCanvas", 10, false);
            panel.transform.SetParent(transform, false);
            slots = SaveSlotScreen.Create(transform, 11);
            ShowMain();
        }

        private void ShowMain()
        {
            slots.Close();
            panel.Clear();
            panel.SetTitle("BROKEN DICE", "Sonsuz yüzlü zarın kırık parçaları");
            int active = SaveSystem.ActiveSlot;
            if (SaveSystem.HasSave(active)) panel.AddButton($"Devam Et  <size=70%><color=#8a7f6a>(Yuva {active + 1})</color></size>", () => PlaySlot(active));
            panel.AddButton("Kayıt Yuvaları", ShowSlots);
            panel.AddButton("Ayarlar", () => SettingsMenu.Populate(panel, ShowMain));
            panel.AddButton("Oyundan Çık", Quit);
            panel.OnBack = null;
            panel.Show();
        }

        private void ShowSlots()
        {
            panel.Hide();
            slots.Open(PlaySlot, ShowMain);
        }

        /// <summary>Dolu yuva kaldığı yerden devam eder, boş yuva yeni oyun başlatır.</summary>
        private void PlaySlot(int slot)
        {
            bool existed = SaveSystem.HasSave(slot);
            SaveSystem.SelectSlot(slot);
            if (!existed)
            {
                SaveSystem.Delete();
                SaveSystem.Save();
            }
            LoadSanctuary();
        }

        private void LoadSanctuary()
        {
            if (!Application.CanStreamedLevelBeLoaded(sanctuaryScene))
            {
                Debug.LogError($"[Broken Dice] MainMenu: '{sanctuaryScene}' sahnesi Build Settings'te yok. Önce Sığınak Oluştur menüsünü çalıştır.", this);
                return;
            }
            BrokenDice.Dungeons.DungeonSession.Selected = null;
            SceneManager.LoadScene(sanctuaryScene);
        }

        private static void Quit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }
    }
}
