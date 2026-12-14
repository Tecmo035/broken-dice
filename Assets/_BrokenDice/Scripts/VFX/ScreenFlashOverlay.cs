using UnityEngine;
using UnityEngine.UI;

namespace BrokenDice.VFX
{
    /// <summary>
    /// ÜÇLÜ kombo gibi zirve anlarında çok kısa, düşük alfalı tam ekran parlama oynatır.
    /// Bir kez oluşturulup yeniden kullanılır; pasifken Canvas kapalıdır ve Update içinde bellek ayırmaz.
    /// </summary>
    public class ScreenFlashOverlay : MonoBehaviour
    {
        private const int OverlaySortOrder = 900;
        private const float MaxSafeAlpha = 0.55f;

        private static ScreenFlashOverlay instance;

        private Canvas overlayCanvas;
        private Image flashImage;
        private Color baseColor = Color.white;
        private float peakAlpha;
        private float totalDuration = 0.14f;
        private float elapsed;
        private bool active;

        /// <summary>Sahnedeki ekran parlama katmanı (yoksa otomatik oluşturulur).</summary>
        public static ScreenFlashOverlay Instance
        {
            get
            {
                if (instance == null)
                {
                    instance = FindFirstObjectByType<ScreenFlashOverlay>();
                    if (instance == null)
                    {
                        GameObject go = new GameObject("[ScreenFlashOverlay]");
                        instance = go.AddComponent<ScreenFlashOverlay>();
                    }
                }
                return instance;
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatic()
        {
            instance = null;
        }

        private void Awake()
        {
            if (instance == null) instance = this;
            EnsureOverlay();
        }

        private void OnDestroy()
        {
            if (instance == this) instance = null;
        }

        /// <summary>Verilen renk, şeffaflık, süre ve yoğunluk çarpanıyla tek seferlik tam ekran parlama başlatır.</summary>
        public void Flash(Color color, float maxAlpha, float duration, float intensity = 1f)
        {
            // Erişilebilirlik: ekran parlamalarını azalt
            if (BrokenDice.Core.GameSettings.ReduceFlashes) intensity *= 0.25f;
            float clampedIntensity = Mathf.Clamp(intensity, 0f, 2f);
            float effectiveAlpha = Mathf.Clamp(maxAlpha * clampedIntensity, 0f, MaxSafeAlpha);
            if (effectiveAlpha <= 0.001f || duration <= 0.001f) return;

            EnsureOverlay();

            baseColor = color;
            peakAlpha = effectiveAlpha;
            totalDuration = Mathf.Max(0.02f, duration);
            elapsed = 0f;
            active = true;

            overlayCanvas.enabled = true;
            ApplyAlpha(peakAlpha);
        }

        private void Update()
        {
            if (!active) return;

            // ÜÇLÜ kombo kısa ağır çekim tetiklediği için gerçek zamanla (unscaledDeltaTime) sönümlenir
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / totalDuration);
            float fade = (1f - t) * (1f - t);
            ApplyAlpha(peakAlpha * fade);

            if (t >= 1f)
            {
                active = false;
                if (overlayCanvas != null) overlayCanvas.enabled = false;
            }
        }

        private void EnsureOverlay()
        {
            if (overlayCanvas != null && flashImage != null) return;

            overlayCanvas = GetComponent<Canvas>();
            if (overlayCanvas == null) overlayCanvas = gameObject.AddComponent<Canvas>();
            overlayCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            overlayCanvas.sortingOrder = OverlaySortOrder;
            overlayCanvas.enabled = false;

            GameObject child = new GameObject("FlashImage", typeof(RectTransform), typeof(Image));
            child.transform.SetParent(transform, false);

            RectTransform rect = child.GetComponent<RectTransform>();
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;

            flashImage = child.GetComponent<Image>();
            flashImage.raycastTarget = false;
            flashImage.color = new Color(1f, 1f, 1f, 0f);
        }

        private void ApplyAlpha(float alpha)
        {
            if (flashImage == null) return;
            flashImage.color = new Color(baseColor.r, baseColor.g, baseColor.b, alpha);
        }
    }
}
