using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace BrokenDice.UI
{
    /// <summary>
    /// Kalıcı yeni zar kazanıldığında (örn. 1-1 ilk bitirişi) ekran ortasında kısa süreli
    /// "YENİ ZAR" yazısı ve ölçek/parlama vurgusu gösterir.
    /// Sahneye eklemeye gerek yoktur; ilk çağrıda kendini kurar ve UITheme stillerini kullanır.
    /// Kullanım: float sure = NewDieBanner.Show();
    /// </summary>
    public class NewDieBanner : MonoBehaviour
    {
        [Header("Metin ve Tema")]
        [SerializeField] private string defaultMessage = "YENİ ZAR";
        [SerializeField] private UITextKey textStyleKey = UITextKey.DieResult;
        [SerializeField] private UIImageKey panelStyleKey = UIImageKey.PanelBackground;
        [SerializeField] private UIImageKey glowStyleKey = UIImageKey.CardHighlight;
        [SerializeField] private float titleFontSize = 68f;
        [SerializeField] private Color fallbackTextColor = new Color(0.95f, 0.76f, 0.31f, 1f);
        [SerializeField] private Color flashColor = Color.white;

        [Header("Zamanlama ve Animasyon")]
        [SerializeField, Tooltip("Yazının ekranda kalma süresi (sn).")] private float duration = 1.5f;
        [SerializeField, Tooltip("İlk görünme (fade-in) süresi (sn).")] private float fadeInDuration = 0.12f;
        [SerializeField, Tooltip("Büyüme (pop-in) süresi (sn).")] private float popDuration = 0.22f;
        [SerializeField, Tooltip("Tepeden normal ölçeğe oturma süresi (sn).")] private float settleDuration = 0.16f;
        [SerializeField, Tooltip("Metin parlama renginin normale dönme süresi (sn).")] private float flashDuration = 0.45f;
        [SerializeField, Tooltip("Sönmenin başladığı oran (0-1)."), Range(0.1f, 0.95f)] private float fadeOutStart = 0.72f;
        [SerializeField] private float startScale = 0.6f;
        [SerializeField] private float popScale = 1.35f;
        [SerializeField, Tooltip("Arka parlama katmanının tepe saydamlığı.")] [Range(0f, 1f)] private float glowPeakAlpha = 0.75f;
        [SerializeField, Tooltip("Arka parlama katmanının temel saydamlığı.")] [Range(0f, 1f)] private float glowBaseAlpha = 0.28f;
        [SerializeField] private float glowPulseSpeed = 6f;
        [SerializeField] private float glowPulseAmount = 0.08f;

        [Header("Yerleşim (Kodla Kurulum)")]
        [SerializeField] private int canvasSortingOrder = 20;
        [SerializeField] private Vector2 referenceResolution = new Vector2(1920f, 1080f);
        [SerializeField, Range(0f, 1f)] private float matchWidthOrHeight = 0.5f;
        [SerializeField] private float verticalOffset = 120f;
        [SerializeField] private Vector2 bannerSize = new Vector2(560f, 120f);
        [SerializeField] private Vector2 glowPadding = new Vector2(44f, 26f);

        [Header("Sahne Referansları (İsteğe Bağlı)")]
        [SerializeField] private CanvasGroup canvasGroup;
        [SerializeField] private RectTransform contentRoot;
        [SerializeField] private RectTransform glowRect;
        [SerializeField] private Image glowImage;
        [SerializeField] private ThemedImage themedGlow;
        [SerializeField] private TMP_Text titleText;
        [SerializeField] private ThemedText themedTitle;

        private static NewDieBanner instance;

        private Color baseTextColor;
        private Color baseGlowColor;
        private float age;
        private bool playing;

        private void Awake()
        {
            if (instance == null) instance = this;
            CacheReferences();
            HideImmediate();
        }

        private void OnDestroy()
        {
            if (instance == this) instance = null;
        }

        /// <summary>
        /// Ekranda yeni zar vurgusunu oynatır. Sahnedeki nesne yoksa kodla oluşturur.
        /// </summary>
        /// <param name="message">Gösterilecek metin (boşsa "YENİ ZAR").</param>
        /// <returns>Animasyonun toplam süresi (sn).</returns>
        public static float Show(string message = null)
        {
            if (instance == null) instance = Build();
            string finalMessage = string.IsNullOrEmpty(message) ? instance.defaultMessage : message;
            instance.Play(finalMessage);
            return instance.duration;
        }

        private void CacheReferences()
        {
            if (canvasGroup == null) canvasGroup = GetComponent<CanvasGroup>();
            if (titleText == null) titleText = GetComponentInChildren<TMP_Text>(true);
            if (themedTitle == null && titleText != null) themedTitle = titleText.GetComponent<ThemedText>();
            if (themedGlow == null && glowImage != null) themedGlow = glowImage.GetComponent<ThemedImage>();
            if (contentRoot == null) contentRoot = (RectTransform)transform;
        }

        private void Play(string message)
        {
            ApplyThemeStyles();

            if (titleText != null)
            {
                titleText.text = message;
                titleText.fontSize = titleFontSize;
                titleText.color = flashColor;
            }

            age = 0f;
            playing = true;

            if (canvasGroup != null)
            {
                canvasGroup.alpha = 0f;
                canvasGroup.blocksRaycasts = false;
                canvasGroup.interactable = false;
            }

            if (contentRoot != null) contentRoot.localScale = Vector3.one * startScale;
            if (glowRect != null) glowRect.localScale = Vector3.one;

            RefreshVisuals();
        }

        private void ApplyThemeStyles()
        {
            if (themedTitle != null)
            {
                themedTitle.Key = textStyleKey;
                themedTitle.Apply();
            }

            if (themedGlow != null)
            {
                themedGlow.Key = glowStyleKey;
                themedGlow.Apply();
            }

            baseTextColor = titleText != null && UITheme.Active != null ? titleText.color : fallbackTextColor;
            if (titleText != null && UITheme.Active == null)
            {
                titleText.color = baseTextColor;
                titleText.fontStyle = FontStyles.Bold;
            }

            baseGlowColor = glowImage != null ? glowImage.color : fallbackTextColor;
        }

        private void Update()
        {
            if (!playing) return;

            // Hit-stop veya zaman ölçeğinden etkilenmemesi için gerçek zaman kullanılır
            age += Time.unscaledDeltaTime;
            if (age >= duration)
            {
                HideImmediate();
                return;
            }

            RefreshVisuals();
        }

        private void RefreshVisuals()
        {
            float safeDuration = Mathf.Max(0.01f, duration);
            float normalizedTime = Mathf.Clamp01(age / safeDuration);

            // Ölçek vurgusu: hızlıca büyüyüp (popScale) normal boyuta (1) oturur
            float scale;
            if (popDuration > 0f && age < popDuration)
            {
                float t = age / popDuration;
                float eased = 1f - (1f - t) * (1f - t);
                scale = Mathf.Lerp(startScale, popScale, eased);
            }
            else if (settleDuration > 0f && age < popDuration + settleDuration)
            {
                float t = (age - popDuration) / settleDuration;
                float eased = 1f - (1f - t) * (1f - t);
                scale = Mathf.Lerp(popScale, 1f, eased);
            }
            else
            {
                scale = 1f;
            }

            if (contentRoot != null) contentRoot.localScale = Vector3.one * scale;

            // Saydamlık: hızlı açılır, ortada net kalır, sonda yumuşakça söner
            float alpha = 1f;
            if (fadeInDuration > 0f && age < fadeInDuration)
            {
                alpha = Mathf.Clamp01(age / fadeInDuration);
            }
            else if (normalizedTime > fadeOutStart)
            {
                alpha = Mathf.Clamp01(1f - (normalizedTime - fadeOutStart) / Mathf.Max(0.01f, 1f - fadeOutStart));
            }

            if (canvasGroup != null) canvasGroup.alpha = alpha;

            // Parlama: metin beyaz-altın geçişi yapar, arka hale titreşerek parlar
            float flashT = flashDuration > 0f ? Mathf.Clamp01(age / flashDuration) : 1f;
            float flashEased = 1f - (1f - flashT) * (1f - flashT);
            if (titleText != null) titleText.color = Color.Lerp(flashColor, baseTextColor, flashEased);

            if (glowImage != null)
            {
                float glowAlpha = Mathf.Lerp(glowPeakAlpha, glowBaseAlpha, flashEased);
                Color c = baseGlowColor;
                c.a = glowAlpha;
                glowImage.color = c;
            }

            if (glowRect != null)
            {
                float pulse = 1f + Mathf.Sin(age * glowPulseSpeed) * glowPulseAmount;
                glowRect.localScale = Vector3.one * pulse;
            }
        }

        private void HideImmediate()
        {
            playing = false;
            if (canvasGroup != null)
            {
                canvasGroup.alpha = 0f;
                canvasGroup.blocksRaycasts = false;
                canvasGroup.interactable = false;
            }
        }

        // ---------------------------------------------------------------- Kodla kurulum

        private static NewDieBanner Build()
        {
            GameObject root = new GameObject("[NewDieBanner]", typeof(RectTransform));
            NewDieBanner banner = root.AddComponent<NewDieBanner>();

            Canvas canvas = root.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = banner.canvasSortingOrder;

            CanvasScaler scaler = root.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = banner.referenceResolution;
            scaler.matchWidthOrHeight = banner.matchWidthOrHeight;

            // Ekran ortasının biraz üstünde banner kökü
            GameObject holder = CreateUI("Banner", root.transform);
            RectTransform holderRect = (RectTransform)holder.transform;
            holderRect.anchorMin = holderRect.anchorMax = holderRect.pivot = new Vector2(0.5f, 0.5f);
            holderRect.anchoredPosition = new Vector2(0f, banner.verticalOffset);
            holderRect.sizeDelta = banner.bannerSize;

            CanvasGroup group = holder.AddComponent<CanvasGroup>();
            group.alpha = 0f;
            group.blocksRaycasts = false;
            group.interactable = false;

            // Arka altın parlama katmanı
            GameObject glowObj = CreateUI("Glow", holder.transform);
            RectTransform glowRt = (RectTransform)glowObj.transform;
            glowRt.anchorMin = glowRt.anchorMax = glowRt.pivot = new Vector2(0.5f, 0.5f);
            glowRt.anchoredPosition = Vector2.zero;
            glowRt.sizeDelta = banner.bannerSize + banner.glowPadding;
            Image glowImg = AddThemedImage(glowObj, banner.glowStyleKey, out ThemedImage glowThemed);

            // Koyu yarı saydam arka panel (yazının okunabilirliği için)
            GameObject panelObj = CreateUI("Panel", holder.transform);
            RectTransform panelRt = (RectTransform)panelObj.transform;
            panelRt.anchorMin = Vector2.zero;
            panelRt.anchorMax = Vector2.one;
            panelRt.offsetMin = Vector2.zero;
            panelRt.offsetMax = Vector2.zero;
            AddThemedImage(panelObj, banner.panelStyleKey, out _);

            // "YENİ ZAR" başlık yazısı (DamageNumbers/DieResult teması)
            GameObject labelObj = CreateUI("Label", holder.transform);
            RectTransform labelRt = (RectTransform)labelObj.transform;
            labelRt.anchorMin = Vector2.zero;
            labelRt.anchorMax = Vector2.one;
            labelRt.offsetMin = Vector2.zero;
            labelRt.offsetMax = Vector2.zero;

            TextMeshProUGUI tmp = labelObj.AddComponent<TextMeshProUGUI>();
            tmp.text = banner.defaultMessage;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.textWrappingMode = TextWrappingModes.NoWrap;
            tmp.raycastTarget = false;

            ThemedText themed = labelObj.AddComponent<ThemedText>();
            themed.Key = banner.textStyleKey;
            themed.Apply();
            tmp.fontSize = banner.titleFontSize;

            banner.canvasGroup = group;
            banner.contentRoot = holderRect;
            banner.glowRect = glowRt;
            banner.glowImage = glowImg;
            banner.themedGlow = glowThemed;
            banner.titleText = tmp;
            banner.themedTitle = themed;
            banner.HideImmediate();

            return banner;
        }

        private static GameObject CreateUI(string name, Transform parent)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return go;
        }

        private static Image AddThemedImage(GameObject go, UIImageKey key, out ThemedImage themed)
        {
            Image image = go.AddComponent<Image>();
            image.raycastTarget = false;
            themed = go.AddComponent<ThemedImage>();
            themed.Key = key;
            themed.Apply();
            return image;
        }
    }
}
