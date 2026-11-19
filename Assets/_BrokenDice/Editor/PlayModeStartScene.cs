using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace BrokenDice.EditorTools
{
    /// <summary>
    /// Play'e basınca hangi sahne açık olursa olsun oyunun Build Settings'teki
    /// ilk sahneden (MainMenu) başlamasını sağlayan aç/kapa geliştirici ayarı.
    /// </summary>
    [InitializeOnLoad]
    public static class PlayModeStartScene
    {
        private const string MenuYolu = "Broken Dice/Geliştirici/Play Ana Menüden Başlasın";
        private const string PrefAnahtari = "BrokenDice.PlayAnaMenudenBaslasin";

        // Tercih EditorPrefs'te saklanır; varsayılan açık
        private static bool Acik
        {
            get => EditorPrefs.GetBool(PrefAnahtari, true);
            set => EditorPrefs.SetBool(PrefAnahtari, value);
        }

        static PlayModeStartScene()
        {
            // Editor açılışında / domain reload sonrası ayarı hemen uygula
            Uygula(uyar: false);
            // İlk açılışta asset veritabanı henüz hazır değilse sahne null gelebilir;
            // bu yüzden bir kare sonra bir kez daha uygula (menü işareti de o zaman kesinleşir)
            EditorApplication.delayCall += () => Uygula(uyar: true);
        }

        [MenuItem(MenuYolu, priority = 50)]
        private static void Degistir()
        {
            Acik = !Acik;
            Uygula(uyar: true);
        }

        // Menüdeki işaret durumunu her açılışta güncel tutar
        [MenuItem(MenuYolu, true)]
        private static bool DegistirDogrula()
        {
            Menu.SetChecked(MenuYolu, Acik);
            return true;
        }

        // uyar: sahne bulunamazsa Console'a uyarı yazılsın mı
        private static void Uygula(bool uyar)
        {
            Menu.SetChecked(MenuYolu, Acik);

            if (!Acik)
            {
                EditorSceneManager.playModeStartScene = null;
                return;
            }

            SceneAsset ilkSahne = IlkSahneyiBul();
            EditorSceneManager.playModeStartScene = ilkSahne;

            if (ilkSahne == null && uyar)
                Debug.LogWarning("[PlayModeStartScene] Build Settings'te etkin sahne bulunamadı; Play açık sahneden başlayacak.");
        }

        // Build Settings'teki ilk etkin sahneyi döndürür (normalde MainMenu)
        private static SceneAsset IlkSahneyiBul()
        {
            foreach (EditorBuildSettingsScene sahne in EditorBuildSettings.scenes)
            {
                if (!sahne.enabled || string.IsNullOrEmpty(sahne.path))
                    continue;

                return AssetDatabase.LoadAssetAtPath<SceneAsset>(sahne.path);
            }
            return null;
        }
    }
}
