using System.Collections;
using BrokenDice.CameraSystem;
using BrokenDice.Core;
using BrokenDice.Player;
using BrokenDice.UI;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace BrokenDice.Sanctuary
{
    /// <summary>
    /// Demo sonu: demonun son bossu (varsayılan 2-9 Çürük Cadı) yenilip Sığınak'a dönüldüğünde
    /// kamera yavaşça Parça Sunağı'na döner, metin satır satır belirir, altında "Sığınak'a Dön" ve "Ana Menü".
    /// Bir kez gösterilir ve kaydedilir; geliştirici panelinden (F1) tekrar tetiklenebilir.
    /// Klavye/fare ve oyun koluyla gezilir (MenuPanel).
    /// </summary>
    public class DemoEndSequence : MonoBehaviour
    {
        [Header("Koşul")]
        [SerializeField, Tooltip("Demonun son bölüm numarası (18 = 2-9). Bu bölüm bitince demo sonu gösterilir.")] private int demoFinalDungeonNumber = 18;

        [Header("Metin")]
        [SerializeField, TextArea] private string[] lines =
        {
            "Bir yüz daha geri döndü.",
            "Ama gökyüzünde hâlâ sayısız sönük yıldız var...",
            "— DEMO SONU —",
        };
        [SerializeField] private string returnLabel = "Sığınak'a Dön";
        [SerializeField] private string mainMenuLabel = "Ana Menü";
        [SerializeField, Tooltip("Ana menü sahnesinin adı.")] private string mainMenuScene = PauseMenu.MainMenuScene;

        [Header("Süreler (gerçek zaman, sn)")]
        [SerializeField, Tooltip("Sahne açıldıktan (ve parça oturduktan) sonraki bekleme.")] private float startDelay = 0.8f;
        [SerializeField, Tooltip("Kameranın sunağa dönüş yumuşaklığı (büyüdükçe yavaşlar).")] private float cameraSmooth = 1.2f;
        [SerializeField, Tooltip("Kameranın sunakta yakınlaştığı ortografik boyut (≤0: değişmez).")] private float cameraOrthoSize = 6.5f;
        [SerializeField, Tooltip("Kamera döndükten sonra yazıya geçmeden bekleme.")] private float cameraHold = 2.2f;
        [SerializeField, Tooltip("Her satırın belirme süresi.")] private float lineFadeTime = 1.2f;
        [SerializeField, Tooltip("Satırlar arası bekleme.")] private float lineGap = 1.1f;
        [SerializeField, Tooltip("Son satırdan sonra seçenekler çıkmadan bekleme.")] private float optionsDelay = 0.8f;

        /// <summary>Şu an demo sonu oynuyor mu?</summary>
        public static bool IsRunning { get; private set; }

        public static DemoEndSequence Instance { get; private set; }

        private MenuPanel panel;
        private TMP_Text[] lineTexts;
        private bool paused;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => IsRunning = false;

        private void Awake() => Instance = this;

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
            if (paused) GamePause.Resume(this);
            IsRunning = false;
        }

        private IEnumerator Start()
        {
            if (!ShouldShow()) yield break;
            yield return Run();
        }

        /// <summary>Demo sonu gösterilmeli mi? (Son demo bölümü bitti ve daha önce gösterilmedi.)</summary>
        private bool ShouldShow() => !GameProgress.DemoEndSeen && GameProgress.HighestUnlockedDungeon > demoFinalDungeonNumber;

        /// <summary>Geliştirici panelinden: demo sonunu hemen oynatır.</summary>
        public void Play()
        {
            if (IsRunning) return;
            StartCoroutine(Run());
        }

        private IEnumerator Run()
        {
            IsRunning = true;
            PlayerRoot player = PlayerRoot.Instance;
            if (player != null) player.Input.Locked = true;

            // Bir kez gösterilir: başlar başlamaz kaydedilir (oyuncu ortada çıksa da tekrar çıkmaz)
            GameProgress.SetDemoEndSeen(true);
            SaveSystem.Save();

            yield return new WaitForSecondsRealtime(startDelay);

            // Yeni parça yerine oturuyorsa önce o bitsin
            ShardAltar altar = ShardAltar.Instance;
            while (altar != null && altar.IsPlacing) yield return null;

            // Kamera yavaşça sunağa döner
            IsometricCameraRig rig = IsometricCameraRig.Main;
            Transform focus = altar != null ? altar.transform : transform;
            if (rig != null) rig.SetFocus(focus, cameraSmooth, cameraOrthoSize);
            yield return new WaitForSecondsRealtime(cameraHold);

            // Yazı ekranı: oyun duraklar (duraklatma menüsü açılmasın)
            GamePause.Pause(this);
            paused = true;
            BuildPanel();
            panel.Show();

            for (int i = 0; i < lineTexts.Length; i++)
            {
                yield return FadeText(lineTexts[i], lineFadeTime);
                if (i < lineTexts.Length - 1) yield return new WaitForSecondsRealtime(lineGap);
            }
            yield return new WaitForSecondsRealtime(optionsDelay);

            panel.AddButton(returnLabel, ReturnToSanctuary);
            panel.AddButton(mainMenuLabel, () => StartCoroutine(GoToMainMenu()));
            panel.Show();
        }

        private void BuildPanel()
        {
            if (panel != null)
            {
                panel.Clear();
                foreach (TMP_Text t in lineTexts) if (t != null) t.alpha = 0f;
                return;
            }

            panel = MenuPanel.Create("DemoEndCanvas", 55, true);
            panel.transform.SetParent(transform, false);
            panel.SetTitle("", "");
            panel.SetListTop(-90f);

            lineTexts = new TMP_Text[lines.Length];
            float y = 230f;
            for (int i = 0; i < lines.Length; i++)
            {
                bool last = i == lines.Length - 1;
                GameObject go = new GameObject("Line" + i, typeof(RectTransform));
                go.transform.SetParent(panel.transform, false);
                RectTransform rt = (RectTransform)go.transform;
                rt.anchorMin = new Vector2(0f, 0.5f);
                rt.anchorMax = new Vector2(1f, 0.5f);
                float h = last ? 90f : 60f;
                if (last) y -= 30f; // "DEMO SONU" biraz ayrı dursun
                rt.offsetMin = new Vector2(0f, y - h);
                rt.offsetMax = new Vector2(0f, y);
                y -= h + 10f;

                TextMeshProUGUI text = go.AddComponent<TextMeshProUGUI>();
                text.text = lines[i];
                text.alignment = TextAlignmentOptions.Center;
                text.textWrappingMode = TextWrappingModes.NoWrap;
                text.raycastTarget = false;
                ThemedText themed = go.AddComponent<ThemedText>();
                themed.Key = last ? UITextKey.ScreenTitle : UITextKey.Body;
                themed.Apply();
                text.alpha = 0f;
                lineTexts[i] = text;
            }
        }

        private static IEnumerator FadeText(TMP_Text text, float duration)
        {
            float t = 0f;
            while (t < duration)
            {
                t += Time.unscaledDeltaTime;
                text.alpha = Mathf.Clamp01(t / Mathf.Max(0.01f, duration));
                yield return null;
            }
            text.alpha = 1f;
        }

        private void ReturnToSanctuary()
        {
            panel.Hide();
            if (paused) { GamePause.Resume(this); paused = false; }
            if (IsometricCameraRig.Main != null) IsometricCameraRig.Main.ClearFocus(cameraSmooth * 0.5f);
            PlayerRoot player = PlayerRoot.Instance;
            if (player != null) player.Input.Locked = false;
            IsRunning = false;
        }

        private IEnumerator GoToMainMenu()
        {
            panel.Hide();
            SaveSystem.Save();
            yield return ScreenFader.FadeOut(0.6f);
            if (paused) { GamePause.Resume(this); paused = false; }
            GamePause.Clear();
            IsRunning = false;
            if (Application.CanStreamedLevelBeLoaded(mainMenuScene)) SceneManager.LoadScene(mainMenuScene);
            else
            {
                Debug.LogWarning($"[Broken Dice] DemoEndSequence: '{mainMenuScene}' sahnesi Build Settings'te yok; Sığınak'ta kalındı.", this);
                yield return ScreenFader.FadeIn(0.4f);
                ReturnToSanctuary();
            }
        }
    }
}
