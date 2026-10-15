using BrokenDice.Core;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace BrokenDice.UI
{
    /// <summary>
    /// Ana menü (MainMenu sahnesi): Devam Et (kayıt varsa) · Yeni Oyun · Ayarlar · Oyundan Çık.
    /// Yeni Oyun kayıt varsa önce onay ister; ayarlar silinmez. Her iki yol da Sığınak'a götürür.
    /// </summary>
    public class MainMenu : MonoBehaviour
    {
        [SerializeField] private string sanctuaryScene = PauseMenu.SanctuaryScene;

        private MenuPanel panel;

        private void Start()
        {
            GamePause.Clear();
            Time.timeScale = 1f;
            panel = MenuPanel.Create("MainMenuCanvas", 10, false);
            panel.transform.SetParent(transform, false);
            ShowMain();
        }

        private void ShowMain()
        {
            panel.Clear();
            panel.SetTitle("BROKEN DICE", "Sonsuz yüzlü zarın kırık parçaları");
            bool hasSave = System.IO.File.Exists(SaveSystem.FilePath);
            if (hasSave) panel.AddButton("Devam Et", Continue);
            panel.AddButton("Yeni Oyun", () =>
            {
                if (hasSave) ConfirmNewGame();
                else NewGame();
            });
            panel.AddButton("Ayarlar", () => SettingsMenu.Populate(panel, ShowMain));
            panel.AddButton("Oyundan Çık", Quit);
            panel.OnBack = null;
            panel.Show();
        }

        private void ConfirmNewGame()
        {
            panel.Clear();
            panel.SetTitle("YENİ OYUN", "Kayıtlı ilerlemen silinecek (Kırıntılar, statlar, zarlar, eşyalar, açılan bölümler).");
            panel.AddButton("Vazgeç", ShowMain);
            panel.AddButton("Sil ve başla", NewGame);
            panel.OnBack = ShowMain;
            panel.Show();
        }

        private void Continue()
        {
            SaveSystem.Load();
            LoadSanctuary();
        }

        private void NewGame()
        {
            SaveSystem.Delete();
            SaveSystem.Save();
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
