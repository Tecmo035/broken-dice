using BrokenDice.Combat;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace BrokenDice.UI
{
    /// <summary>
    /// Boss arayüzü: ekranın üstünde adıyla birlikte büyük can barı (aşama çizgileriyle) ve dövüş başında giriş kartı
    /// ("ÇÜRÜK CADI — Çürüyüp yeniden büyüyen"). Prefab gerekmez; ilk çağrıda kendini kurar.
    /// Görünüşü UITheme'den gelir (EnemyBarBack / EnemyBarFill / EnemyBarTrail, Title / Body yazı stilleri).
    /// Kullanım: BossHealthBar.Show(health, "AD", "alt yazı", aşama eşikleri).
    /// </summary>
    public class BossHealthBar : MonoBehaviour
    {
        private const float BarWidth = 900f;
        private const float BarHeight = 22f;

        private static BossHealthBar instance;

        private CanvasGroup barGroup;
        private CanvasGroup introGroup;
        private RectTransform fill;
        private RectTransform trail;
        private TMP_Text nameText;
        private TMP_Text introTitle;
        private TMP_Text introSubtitle;
        private Health health;
        private float trailValue = 1f;
        private float introTimer = -1f;
        private float hideTimer = -1f;

        private const float IntroDuration = 2.4f;

        public static void Show(Health bossHealth, string title, string subtitle, float[] phaseThresholds)
        {
            if (instance == null) instance = Build();
            instance.Bind(bossHealth, title, subtitle, phaseThresholds);
            BrokenDice.Audio.SoundManager.Play(BrokenDice.Audio.SoundId.BossGirisKarti);
            BrokenDice.Audio.SoundManager.EnterBoss();
        }

        /// <summary>Giriş kartını tekrar oynatmadan faz çizgilerini değiştirir (ör. boss 2. faza geçince).</summary>
        public static void SetPhaseThresholds(float[] phaseThresholds)
        {
            if (instance != null) instance.BuildPhaseMarks(phaseThresholds);
        }

        /// <summary>Boss ölünce bar kısa süre sonra kaybolur.</summary>
        public static void HideSoon(float delay = 1.5f)
        {
            BrokenDice.Audio.SoundManager.ExitBoss();
            if (instance != null) instance.hideTimer = delay;
        }

        /// <summary>Verilen boss sağlığı için ekran üstü can barı şu an aktif ve görünür mü?</summary>
        public static bool IsShowingFor(Health target)
        {
            if (instance == null || target == null || !instance.isActiveAndEnabled) return false;
            if (instance.health != target || instance.barGroup == null) return false;
            return instance.barGroup.alpha > 0.01f || instance.introTimer >= 0f;
        }

        private void Bind(Health bossHealth, string title, string subtitle, float[] thresholds)
        {
            if (health != null) health.Changed -= OnChanged;
            health = bossHealth;
            if (health != null) health.Changed += OnChanged;

            nameText.text = title;
            introTitle.text = title;
            introSubtitle.text = subtitle;
            trailValue = 1f;
            UIWorldUtility.SetFill(fill, 1f);
            UIWorldUtility.SetFill(trail, 1f);
            BuildPhaseMarks(thresholds);

            barGroup.alpha = 0f;
            introTimer = 0f;
            hideTimer = -1f;
        }

        private void OnDestroy()
        {
            if (health != null) health.Changed -= OnChanged;
            if (instance == this) instance = null;
        }

        private void OnChanged(int current, int max)
        {
            UIWorldUtility.SetFill(fill, max > 0 ? (float)current / max : 0f);
        }

        private void Update()
        {
            float dt = Time.unscaledDeltaTime;

            // Giriş kartı: belirir, durur, söner; bar onunla birlikte görünür olur
            if (introTimer >= 0f)
            {
                introTimer += dt;
                float t = introTimer / IntroDuration;
                introGroup.alpha = t < 0.2f ? t / 0.2f : t > 0.75f ? Mathf.Clamp01((1f - t) / 0.25f) : 1f;
                barGroup.alpha = Mathf.Clamp01((introTimer - 0.6f) / 0.4f);
                if (introTimer >= IntroDuration) { introTimer = -1f; introGroup.alpha = 0f; barGroup.alpha = 1f; }
            }

            // Arka iz hasarı yavaşça takip eder
            if (fill != null && trail != null)
            {
                float target = fill.anchorMax.x;
                trailValue = trailValue > target ? Mathf.MoveTowards(trailValue, target, dt * 0.35f) : target;
                UIWorldUtility.SetFill(trail, trailValue);
            }

            if (hideTimer >= 0f)
            {
                hideTimer -= dt;
                barGroup.alpha = Mathf.Clamp01(hideTimer / 0.5f);
                if (hideTimer <= 0f) { hideTimer = -1f; barGroup.alpha = 0f; }
            }
        }

        // ---------------------------------------------------------------- Kurulum

        private RectTransform barRoot;

        private static BossHealthBar Build()
        {
            GameObject go = new GameObject("[BossHealthBar]", typeof(RectTransform));
            Canvas canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 5;
            CanvasScaler scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            BossHealthBar bar = go.AddComponent<BossHealthBar>();

            // Üstteki bar
            GameObject barObj = UI("Bar", go.transform);
            RectTransform b = (RectTransform)barObj.transform;
            b.anchorMin = b.anchorMax = b.pivot = new Vector2(0.5f, 1f);
            b.anchoredPosition = new Vector2(0f, -70f);
            b.sizeDelta = new Vector2(BarWidth, BarHeight);
            bar.barGroup = barObj.AddComponent<CanvasGroup>();
            bar.barGroup.blocksRaycasts = false;
            bar.barRoot = b;
            Themed(barObj, UIImageKey.EnemyBarBack);

            bar.trail = Stretch(UI("Trail", barObj.transform), 3f);
            Themed(bar.trail.gameObject, UIImageKey.EnemyBarTrail);
            bar.fill = Stretch(UI("Fill", barObj.transform), 3f);
            Themed(bar.fill.gameObject, UIImageKey.EnemyBarFill);

            bar.nameText = Text(UI("Name", barObj.transform), UITextKey.EliteLabel, "BOSS");
            RectTransform n = (RectTransform)bar.nameText.transform;
            n.anchorMin = new Vector2(0f, 1f);
            n.anchorMax = new Vector2(1f, 1f);
            n.pivot = new Vector2(0.5f, 0f);
            n.anchoredPosition = new Vector2(0f, 6f);
            n.sizeDelta = new Vector2(0f, 34f);
            bar.nameText.fontSize = 28f;

            // Giriş kartı (ekran ortası)
            GameObject intro = UI("Intro", go.transform);
            RectTransform ir = Stretch(intro, 0f);
            bar.introGroup = intro.AddComponent<CanvasGroup>();
            bar.introGroup.alpha = 0f;
            bar.introGroup.blocksRaycasts = false;

            bar.introTitle = Text(UI("Title", ir), UITextKey.Title, "BOSS");
            Band(bar.introTitle.rectTransform, 40f, 140f);
            bar.introSubtitle = Text(UI("Subtitle", ir), UITextKey.Body, "");
            Band(bar.introSubtitle.rectTransform, -20f, 40f);

            return bar;
        }

        private void BuildPhaseMarks(float[] thresholds)
        {
            foreach (Transform child in barRoot) if (child.name == "PhaseMark") Destroy(child.gameObject);
            if (thresholds == null) return;
            foreach (float t in thresholds)
            {
                GameObject mark = UI("PhaseMark", barRoot);
                RectTransform r = (RectTransform)mark.transform;
                r.anchorMin = new Vector2(t, 0f);
                r.anchorMax = new Vector2(t, 1f);
                r.sizeDelta = new Vector2(3f, 8f);
                Image img = mark.AddComponent<Image>();
                img.color = new Color(1f, 1f, 1f, 0.8f);
                img.raycastTarget = false;
            }
        }

        private static GameObject UI(string name, Transform parent)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return go;
        }

        private static RectTransform Stretch(GameObject go, float inset)
        {
            RectTransform rt = (RectTransform)go.transform;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(inset, inset);
            rt.offsetMax = new Vector2(-inset, -inset);
            return rt;
        }

        private static void Band(RectTransform rt, float yMin, float yMax)
        {
            rt.anchorMin = new Vector2(0f, 0.5f);
            rt.anchorMax = new Vector2(1f, 0.5f);
            rt.offsetMin = new Vector2(0f, yMin);
            rt.offsetMax = new Vector2(0f, yMax);
        }

        private static void Themed(GameObject go, UIImageKey key)
        {
            Image image = go.AddComponent<Image>();
            image.raycastTarget = false;
            ThemedImage themed = go.AddComponent<ThemedImage>();
            themed.Key = key;
            themed.Apply();
        }

        private static TMP_Text Text(GameObject go, UITextKey key, string value)
        {
            TextMeshProUGUI text = go.AddComponent<TextMeshProUGUI>();
            text.text = value;
            text.alignment = TextAlignmentOptions.Center;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.raycastTarget = false;
            ThemedText themed = go.AddComponent<ThemedText>();
            themed.Key = key;
            themed.Apply();
            return text;
        }
    }
}
