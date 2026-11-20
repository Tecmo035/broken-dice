#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System.Collections.Generic;
using BrokenDice.Core;
using BrokenDice.Player;
using BrokenDice.UI;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace BrokenDice.DevTools
{
    /// <summary>
    /// Oyun Alanı DPS sayacı ve ekranın sol üstündeki küçük bilgi paneli.
    /// Sadece hedef mankenlerine (TrainingDummy) verilen hasarı sayar:
    /// toplam hasar, son 5 sn DPS, en yüksek tek vuruş, kritik sayısı ve vuruş sayısı.
    /// R tuşu veya geliştirici panelindeki Sıfırla düğmesi ile sıfırlanır.
    /// </summary>
    public class DpsMeter : MonoBehaviour
    {
        private struct DamageSample
        {
            public float time;
            public int amount;
        }

        [Header("Ölçüm")]
        [SerializeField, Tooltip("Kayan DPS hesaplama penceresi (oyun zamanı, sn).")]
        private float windowSeconds = 5f;

        [SerializeField, Tooltip("Panel metinlerinin yenilenme aralığı (gerçek zaman, sn).")]
        private float refreshInterval = 0.1f;

        [Header("Görünüm (1920x1080 referansında)")]
        [SerializeField, Tooltip("Başlık yazı boyutu.")]
        private float titleFontSize = 18f;

        [SerializeField, Tooltip("İstatistik satırı yazı boyutu.")]
        private float fontSize = 17f;

        [SerializeField, Tooltip("Arka plan kutusunun opaklığı.")]
        private float backgroundAlpha = 0.82f;

        [SerializeField, Tooltip("Sol üst köşeden boşluk (zar ve dash göstergelerinin altı).")]
        private Vector2 cornerOffset = new Vector2(32f, 182f);

        private readonly Queue<DamageSample> recentHits = new Queue<DamageSample>(64);

        private TMP_Text totalDamageText;
        private TMP_Text dpsText;
        private TMP_Text maxHitText;
        private TMP_Text critText;
        private TMP_Text hitText;

        private int totalDamage;
        private int windowDamage;
        private int maxSingleHit;
        private int criticalCount;
        private int hitCount;
        private float firstHitTime = -1f;
        private float refreshTimer;
        private bool dirty = true;

        /// <summary>Sahnedeki etkin DPS sayacı (sadece Oyun Alanı sahnesinde bulunur).</summary>
        public static DpsMeter Instance { get; private set; }

        public int TotalDamage => totalDamage;
        public int MaxSingleHit => maxSingleHit;
        public int CriticalCount => criticalCount;
        public int HitCount => hitCount;
        public float CurrentDps => CalculateDps();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => Instance = null;

        /// <summary>Hedef mankeni hasar aldığında sayaca bildirir.</summary>
        public static void RecordDamage(int amount, bool isCritical)
        {
            if (Instance == null || amount <= 0) return;
            Instance.AddSample(amount, isCritical);
        }

        private void Awake()
        {
            Instance = this;
            BuildUI();
            RefreshUI();
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private void Update()
        {
            Keyboard kb = Keyboard.current;
            if (kb != null && kb.rKey.wasPressedThisFrame && CanResetByKey())
            {
                ResetStats();
                return;
            }

            if (PruneExpiredHits()) dirty = true;

            // İlk 5 saniye içinde pencere büyüdükçe DPS değeri canlı güncellensin
            if (windowDamage > 0 && firstHitTime >= 0f && Time.time - firstHitTime < windowSeconds)
            {
                dirty = true;
            }

            refreshTimer -= Time.unscaledDeltaTime;
            if (!dirty || refreshTimer > 0f) return;

            refreshTimer = Mathf.Max(0.05f, refreshInterval);
            RefreshUI();
        }

        /// <summary>Tüm istatistikleri sıfırlar.</summary>
        public void ResetStats()
        {
            recentHits.Clear();
            totalDamage = 0;
            windowDamage = 0;
            maxSingleHit = 0;
            criticalCount = 0;
            hitCount = 0;
            firstHitTime = -1f;
            dirty = true;
            refreshTimer = 0f;
            RefreshUI();
        }

        private void AddSample(int amount, bool isCritical)
        {
            float now = Time.time;
            if (firstHitTime < 0f) firstHitTime = now;

            totalDamage += amount;
            windowDamage += amount;
            hitCount++;
            if (isCritical) criticalCount++;
            if (amount > maxSingleHit) maxSingleHit = amount;

            recentHits.Enqueue(new DamageSample { time = now, amount = amount });
            PruneExpiredHits();
            dirty = true;
        }

        private bool PruneExpiredHits()
        {
            if (recentHits.Count == 0)
            {
                windowDamage = 0;
                return false;
            }

            float cutoff = Time.time - Mathf.Max(0.1f, windowSeconds);
            bool removed = false;
            while (recentHits.Count > 0 && recentHits.Peek().time < cutoff)
            {
                windowDamage -= recentHits.Dequeue().amount;
                removed = true;
            }

            if (recentHits.Count == 0 || windowDamage < 0) windowDamage = 0;
            return removed;
        }

        private float CalculateDps()
        {
            PruneExpiredHits();
            if (windowDamage <= 0 || firstHitTime < 0f) return 0f;

            float window = Mathf.Max(0.1f, windowSeconds);
            float elapsed = Mathf.Clamp(Time.time - firstHitTime, 1f, window);
            return windowDamage / elapsed;
        }

        private static bool CanResetByKey()
        {
            if (GamePause.IsPaused) return false;
            PlayerRoot player = PlayerRoot.Instance;
            return player == null || player.Dice == null || player.Dice.IsAlive;
        }

        // ---------------------------------------------------------------- Arayüz

        private void BuildUI()
        {
            GameObject canvasObj = new GameObject("DpsMeterCanvas", typeof(RectTransform));
            canvasObj.transform.SetParent(transform, false);

            Canvas canvas = canvasObj.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 490; // Oyun HUD'larının üstünde, geliştirici paneli (500) ve karartmanın (1000) altında

            CanvasScaler scaler = canvasObj.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            GameObject box = new GameObject("Box", typeof(RectTransform));
            box.transform.SetParent(canvasObj.transform, false);

            RectTransform rt = (RectTransform)box.transform;
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(cornerOffset.x, -cornerOffset.y);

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
            layout.padding = new RectOffset(12, 12, 8, 8);
            layout.spacing = 3f;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = false;
            layout.childForceExpandHeight = false;
            layout.childAlignment = TextAnchor.UpperLeft;

            ContentSizeFitter fitter = box.AddComponent<ContentSizeFitter>();
            fitter.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            TMP_Text title = NewText("TitleText", box.transform, UITextKey.ScreenTitle, titleFontSize);
            title.SetText("DPS SAYACI  <color=#a89f8d>[R: Sıfırla]</color>");

            totalDamageText = NewText("TotalDamageText", box.transform, UITextKey.Prompt, fontSize);
            dpsText = NewText("DpsText", box.transform, UITextKey.Prompt, fontSize);
            maxHitText = NewText("MaxHitText", box.transform, UITextKey.Prompt, fontSize);
            critText = NewText("CritText", box.transform, UITextKey.Prompt, fontSize);
            hitText = NewText("HitText", box.transform, UITextKey.Prompt, fontSize);
        }

        private static TMP_Text NewText(string objectName, Transform parent, UITextKey key, float size)
        {
            GameObject go = new GameObject(objectName, typeof(RectTransform));
            go.transform.SetParent(parent, false);

            TextMeshProUGUI text = go.AddComponent<TextMeshProUGUI>();
            if (UITheme.Active != null) UITheme.Active.ApplyTo(text, key);
            text.fontSize = size;
            text.alignment = TextAlignmentOptions.Left;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.overflowMode = TextOverflowModes.Overflow;
            text.richText = true;
            text.raycastTarget = false;
            return text;
        }

        private void RefreshUI()
        {
            dirty = false;
            if (totalDamageText == null) return;

            float dps = CalculateDps();
            totalDamageText.SetText("Toplam Hasar: {0:0}", totalDamage);
            dpsText.SetText("Son 5 sn DPS: {0:1}", dps);
            maxHitText.SetText("En Yüksek Vuruş: {0:0}", maxSingleHit);
            critText.SetText("Kritik: {0:0}", criticalCount);
            hitText.SetText("Vuruş: {0:0}", hitCount);
        }
    }
}
#endif
