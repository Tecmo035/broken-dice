using TMPro;
using UnityEngine;

namespace BrokenDice.UI
{
    /// <summary>Tek bir uçan sayı. Dünya noktasını takip eder, yükselir ve kaybolur.</summary>
    [RequireComponent(typeof(ThemedText))]
    public class DamageNumberView : MonoBehaviour
    {
        [Header("Genel Animasyon")]
        [SerializeField, Tooltip("Sayının toplam görünür kalma süresi (sn).")] private float lifetime = 0.8f;
        [SerializeField, Tooltip("Klasik çıkış anındaki büyüme çarpanı.")] private float popScale = 1.6f;
        [SerializeField, Tooltip("Klasik çıkış büyümesinin normale dönme süresi (sn).")] private float popTime = 0.12f;
        [SerializeField, Tooltip("Sönmeye başladığı an (0-1).")] private float fadeStart = 0.6f;

        [Header("Zar Yüzünden Çıkış")]
        [SerializeField, Min(0.01f), Tooltip("Zar yüzünden çıkarken normal boyuta büyüme ve fırlama süresi (sn).")]
        private float facePopDuration = 0.12f;
        [SerializeField, Min(0f), Tooltip("İlk fırlama sırasında sayının zar yüzünden uzaklaşacağı mesafe (birim).")]
        private float facePopDistance = 0.6f;
        [SerializeField, Range(0.1f, 1.5f), Tooltip("Başlangıçta sayının zar yarıçapına göre görünür boyut oranı.")]
        private float faceStartSizeRadiusRatio = 0.6f;
        [SerializeField, Min(0f), Tooltip("Fırlama yönünde kameraya doğru harekete eklenen yukarı yön ağırlığı.")]
        private float facePopUpBias = 0.75f;
        [SerializeField, Range(0f, 0.5f), Tooltip("Fırlama sonunda normal boyutun üstüne yapılan küçük taşma (pop) oranı.")]
        private float facePopOvershoot = 0.16f;

        private ThemedText themed;
        private RectTransform rect;
        private DamageNumbers owner;
        private Vector3 worldPosition;
        private float age;
        private float baseScale;
        private float rise;
        private float jitter;

        // Zar yüzünden çıkış durumu
        private bool fromDieFace;
        private Transform followTransform;
        private Vector3 followOffset;
        private Vector3 facePopDirection;
        private float faceStartRelativeScale = 0.45f;
        private float horizontalOverlapOffset;

        public void Play(DamageNumbers numbers, Vector3 world, string text, UITextKey key, float scale, float risePixels)
        {
            EnsureComponents();

            owner = numbers;
            worldPosition = world;
            baseScale = scale;
            rise = risePixels;
            jitter = Random.Range(-18f, 18f);
            age = 0f;

            fromDieFace = false;
            followTransform = null;
            followOffset = Vector3.zero;
            facePopDirection = Vector3.up;
            faceStartRelativeScale = 1f;
            horizontalOverlapOffset = 0f;

            ApplyText(text, key);
            gameObject.SetActive(true);
            transform.SetAsLastSibling();
            Refresh();
        }

        /// <summary>
        /// Zarın kameraya dönük sonuç yüzünden fırlayan hasar sayısını oynatır.
        /// İlk fırlama (pop) bittiğinde mevcut yükselme ve solma animasyonuyla devam eder.
        /// </summary>
        public void PlayFromDieFace(
            DamageNumbers numbers,
            Vector3 faceWorldPosition,
            Transform dieTransform,
            Vector3 faceWorldOffset,
            float dieRadius,
            float overlapOffsetPixels,
            string text,
            UITextKey key,
            float scale,
            float risePixels)
        {
            EnsureComponents();

            owner = numbers;
            worldPosition = faceWorldPosition;
            baseScale = scale;
            rise = risePixels;
            jitter = 0f;
            age = 0f;

            fromDieFace = true;
            followTransform = dieTransform;
            followOffset = faceWorldOffset;
            horizontalOverlapOffset = overlapOffsetPixels;

            ApplyText(text, key);
            facePopDirection = ComputeFacePopDirection(faceWorldOffset);
            faceStartRelativeScale = ComputeFaceStartRelativeScale(faceWorldPosition, dieRadius);

            gameObject.SetActive(true);
            transform.SetAsLastSibling();
            Refresh();
        }

        private void EnsureComponents()
        {
            if (themed == null) themed = GetComponent<ThemedText>();
            if (rect == null) rect = (RectTransform)transform;
        }

        private void ApplyText(string text, UITextKey key)
        {
            themed.Key = key;
            themed.Apply();
            themed.Text.text = text;
            themed.Text.alpha = 1f;
        }

        private Vector3 ComputeFacePopDirection(Vector3 fallbackDir)
        {
            Camera cam = Camera.main;
            if (cam != null)
            {
                Vector3 dir = -cam.transform.forward + cam.transform.up * facePopUpBias;
                if (dir.sqrMagnitude > 0.0001f) return dir.normalized;
            }

            Vector3 fallback = (fallbackDir.sqrMagnitude > 0.0001f ? fallbackDir.normalized : Vector3.up) + Vector3.up * facePopUpBias;
            return fallback.sqrMagnitude > 0.0001f ? fallback.normalized : Vector3.up;
        }

        /// <summary>
        /// Başlangıç görünür yüksekliğini zar yarıçapının faceStartSizeRadiusRatio katına yaklaştıran
        /// göreli ölçeği (baseScale'a oranla) hesaplar.
        /// </summary>
        private float ComputeFaceStartRelativeScale(Vector3 worldOrigin, float dieRadius)
        {
            Camera cam = Camera.main;
            float fontSize = themed != null && themed.Text != null ? themed.Text.fontSize : 36f;
            if (cam == null || owner == null || owner.Rect == null || dieRadius <= 0.0001f || fontSize <= 0.001f || baseScale <= 0.001f)
            {
                return 0.45f;
            }

            float desiredWorldHeight = dieRadius * faceStartSizeRadiusRatio;
            if (!UIWorldUtility.WorldToLocal(owner.Rect, worldOrigin, out Vector2 localBottom)
                || !UIWorldUtility.WorldToLocal(owner.Rect, worldOrigin + cam.transform.up * desiredWorldHeight, out Vector2 localTop))
            {
                return 0.45f;
            }

            float desiredLocalHeight = Vector2.Distance(localBottom, localTop);
            // TextMeshPro rakamlarının görünür yüksekliği fontSize'ın yaklaşık 0,72 katıdır
            float normalVisibleHeight = fontSize * 0.72f * baseScale;
            if (normalVisibleHeight <= 0.001f) return 0.45f;

            return Mathf.Clamp(desiredLocalHeight / normalVisibleHeight, 0.18f, 1f);
        }

        private void Update()
        {
            // Hit-stop sırasında da akıcı kalsın diye gerçek zaman kullanılır
            age += Time.unscaledDeltaTime;
            float totalLifetime = fromDieFace ? facePopDuration + lifetime : lifetime;
            if (age >= totalLifetime)
            {
                followTransform = null;
                owner.Release(this);
                return;
            }
            Refresh();
        }

        private void Refresh()
        {
            if (fromDieFace)
            {
                RefreshFromDieFace();
                return;
            }

            float t = age / lifetime;

            if (UIWorldUtility.WorldToLocal(owner.Rect, worldPosition, out Vector2 local))
            {
                float eased = 1f - (1f - t) * (1f - t);
                rect.anchoredPosition = local + new Vector2(jitter, rise * eased);
            }

            float pop = age < popTime ? Mathf.Lerp(popScale, 1f, age / popTime) : 1f;
            rect.localScale = Vector3.one * (baseScale * pop);

            themed.Text.alpha = t < fadeStart ? 1f : 1f - (t - fadeStart) / (1f - fadeStart);
        }

        private void RefreshFromDieFace()
        {
            float popDur = Mathf.Max(0.001f, facePopDuration);
            bool inPop = age < popDur;

            if (inPop && followTransform != null && followTransform.gameObject.activeInHierarchy)
            {
                // Fırlama süresince zar can barının üstüne süzülüyorsa çıkış tabanı zarın yüzünü takip eder
                worldPosition = followTransform.position + followOffset;
            }
            else if (!inPop)
            {
                // Pop bittiğinde zardan ayrıl; zar geri dönerken sayı dünyada yükselip solmaya devam etsin
                followTransform = null;
            }

            float popP = Mathf.Clamp01(age / popDur);
            float inv = 1f - popP;
            float popEaseOut = 1f - inv * inv * inv;
            Vector3 displayWorld = worldPosition + facePopDirection * (facePopDistance * popEaseOut);

            float postT = inPop ? 0f : Mathf.Clamp01((age - popDur) / Mathf.Max(0.001f, lifetime));
            if (UIWorldUtility.WorldToLocal(owner.Rect, displayWorld, out Vector2 local))
            {
                float riseEased = 1f - (1f - postT) * (1f - postT);
                float xOffset = horizontalOverlapOffset * popEaseOut;
                rect.anchoredPosition = local + new Vector2(xOffset, rise * riseEased);
            }

            float scaleFactor;
            if (inPop)
            {
                // Ease-out ile normal boyuta büyür, arada küçük bir taşma (pop) yapıp 1'e oturur
                float overshootBump = Mathf.Sin(popP * Mathf.PI) * popP * 1.725f * facePopOvershoot;
                scaleFactor = Mathf.Lerp(faceStartRelativeScale, 1f, popEaseOut) + overshootBump;
            }
            else
            {
                scaleFactor = 1f;
            }

            rect.localScale = Vector3.one * (baseScale * scaleFactor);
            themed.Text.alpha = postT < fadeStart ? 1f : 1f - (postT - fadeStart) / (1f - fadeStart);
        }
    }
}
