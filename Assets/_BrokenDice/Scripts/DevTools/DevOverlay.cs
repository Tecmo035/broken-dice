#if UNITY_EDITOR || DEVELOPMENT_BUILD
using BrokenDice.Enemies;
using BrokenDice.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace BrokenDice.DevTools
{
    /// <summary>
    /// Ekranın sağ üst köşesindeki küçük geliştirici göstergesi (FPS ve sahnedeki düşman sayısı).
    /// Kendi tuvalini taşır; panel kapalıyken de açık seçilen göstergeler görünür ve [DevPanel] altında sahneler arası yaşar.
    /// FPS unscaledDeltaTime ile yumuşatılmış hesaplanır; metin her kare değil belirli aralıkla güncellenir.
    /// </summary>
    public class DevOverlay : MonoBehaviour
    {
        [Header("Güncelleme")]
        [SerializeField, Tooltip("Gösterge metinlerinin yenilenme aralığı (gerçek zaman, sn).")] private float refreshInterval = 0.25f;
        [SerializeField, Tooltip("FPS yumuşatma penceresi (gerçek zaman, sn).")] private float fpsSmoothingWindow = 0.25f;

        [Header("Görünüm (1920x1080 referansında)")]
        [SerializeField, Tooltip("Gösterge yazı boyutu.")] private float fontSize = 18f;
        [SerializeField, Tooltip("Arka plan kutusunun opaklığı.")] private float backgroundAlpha = 0.78f;
        [SerializeField, Tooltip("Sağ üst köşeden boşluk (x: sağdan, y: üstten).")] private Vector2 cornerOffset = new Vector2(16f, 16f);

        private GameObject box;
        private TMP_Text fpsText;
        private TMP_Text enemyText;
        private float smoothedDelta;
        private float refreshTimer;
        private int lastDisplayedFps = -1;
        private int lastEnemyCount = -1;

        /// <summary>Kendi tuvaliyle sağ üst bilgi göstergesini oluşturur.</summary>
        public static DevOverlay Create(Transform parent)
        {
            GameObject go = new GameObject("DevOverlayCanvas", typeof(RectTransform));
            go.transform.SetParent(parent, false);

            Canvas canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 490; // Oyun HUD'larının üstünde, geliştirici paneli (500) ve karartmanın (1000) altında

            CanvasScaler scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            DevOverlay overlay = go.AddComponent<DevOverlay>();
            overlay.Build();
            return overlay;
        }

        private void Build()
        {
            box = new GameObject("Box", typeof(RectTransform));
            box.transform.SetParent(transform, false);

            RectTransform rt = (RectTransform)box.transform;
            rt.anchorMin = Vector2.one;
            rt.anchorMax = Vector2.one;
            rt.pivot = Vector2.one;
            rt.anchoredPosition = new Vector2(-cornerOffset.x, -cornerOffset.y);

            Image bg = box.AddComponent<Image>();
            bg.raycastTarget = false;
            if (UITheme.Active != null)
            {
                UITheme.Active.ApplyTo(bg, UIImageKey.PanelBackground);
            }
            else
            {
                bg.color = new Color(0.08f, 0.08f, 0.1f, backgroundAlpha);
            }
            Color bgColor = bg.color;
            bgColor.a = backgroundAlpha;
            bg.color = bgColor;

            VerticalLayoutGroup layout = box.AddComponent<VerticalLayoutGroup>();
            layout.padding = new RectOffset(10, 10, 6, 6);
            layout.spacing = 2f;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = false;
            layout.childForceExpandHeight = false;
            layout.childAlignment = TextAnchor.UpperRight;

            ContentSizeFitter fitter = box.AddComponent<ContentSizeFitter>();
            fitter.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            fpsText = NewText("FpsText", box.transform);
            enemyText = NewText("EnemyCountText", box.transform);

            fpsText.gameObject.SetActive(false);
            enemyText.gameObject.SetActive(false);
            box.SetActive(false);
        }

        private TMP_Text NewText(string objectName, Transform parent)
        {
            GameObject go = new GameObject(objectName, typeof(RectTransform));
            go.transform.SetParent(parent, false);

            TextMeshProUGUI text = go.AddComponent<TextMeshProUGUI>();
            if (UITheme.Active != null) UITheme.Active.ApplyTo(text, UITextKey.Prompt);
            text.fontSize = fontSize;
            text.alignment = TextAlignmentOptions.Right;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.overflowMode = TextOverflowModes.Overflow;
            text.raycastTarget = false;
            return text;
        }

        private void Update()
        {
            bool showFps = DevSession.ShowFps;
            bool showEnemies = DevSession.ShowEnemyCount;
            bool anyVisible = showFps || showEnemies;

            if (box.activeSelf != anyVisible) box.SetActive(anyVisible);
            if (!anyVisible)
            {
                smoothedDelta = 0f;
                lastDisplayedFps = -1;
                lastEnemyCount = -1;
                refreshTimer = 0f;
                return;
            }

            bool toggledOn = false;
            if (fpsText.gameObject.activeSelf != showFps)
            {
                fpsText.gameObject.SetActive(showFps);
                if (showFps)
                {
                    smoothedDelta = 0f;
                    lastDisplayedFps = -1;
                    toggledOn = true;
                }
            }

            if (enemyText.gameObject.activeSelf != showEnemies)
            {
                enemyText.gameObject.SetActive(showEnemies);
                if (showEnemies)
                {
                    lastEnemyCount = -1;
                    toggledOn = true;
                }
            }

            // FPS unscaledDeltaTime ile üstel hareketli ortalama olarak yumuşatılır
            float dt = Time.unscaledDeltaTime;
            if (showFps && dt > 0f)
            {
                float clampedDt = Mathf.Min(dt, 0.5f);
                float window = Mathf.Max(0.01f, fpsSmoothingWindow);
                float alpha = 1f - Mathf.Exp(-clampedDt / window);
                smoothedDelta = smoothedDelta <= 0f ? clampedDt : Mathf.Lerp(smoothedDelta, clampedDt, alpha);
            }

            // Metin her kare yeniden kurulmaz; belirli aralıkla (veya yeni açıldığında) güncellenir
            refreshTimer -= dt;
            if (!toggledOn && refreshTimer > 0f) return;
            refreshTimer = Mathf.Max(0.05f, refreshInterval);

            if (showFps)
            {
                int fps = smoothedDelta > 0f ? Mathf.RoundToInt(1f / smoothedDelta) : 0;
                if (fps != lastDisplayedFps)
                {
                    lastDisplayedFps = fps;
                    fpsText.SetText("FPS: {0:0}", fps);
                }
            }

            if (showEnemies)
            {
                int enemyCount = EnemyController.Active.Count;
                if (enemyCount != lastEnemyCount)
                {
                    lastEnemyCount = enemyCount;
                    enemyText.SetText("Düşman: {0:0}", enemyCount);
                }
            }
        }
    }
}
#endif
