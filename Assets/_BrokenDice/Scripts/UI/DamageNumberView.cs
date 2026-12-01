using UnityEngine;

namespace BrokenDice.UI
{
    /// <summary>
    /// Tek bir uçan sayı veya yazı.
    /// Hasar sayıları ekran uzayında dümdüz yukarı yükselir (aynı düşmanda kısa sürede çıkan ek sayılar
    /// sabit yatay ayrışma alır); zar sonucu hasarı zar yarıçapına oranlı boydan ease-out taşmayla büyür.
    /// Serbest yazılar mevcut dikey yükselme ve popScale davranışını korur.
    /// </summary>
    [RequireComponent(typeof(ThemedText))]
    public class DamageNumberView : MonoBehaviour
    {
        [Header("Genel Animasyon")]
        [SerializeField, Tooltip("Sayının toplam görünür kalma süresi (sn).")] private float lifetime = 0.8f;
        [SerializeField, Tooltip("Zar dışı kaynaklarda çıkış anındaki büyüme çarpanı.")] private float popScale = 1.6f;
        [SerializeField, Tooltip("Zar dışı kaynaklarda çıkış büyümesinin normale dönme süresi (sn).")] private float popTime = 0.12f;
        [SerializeField, Tooltip("Sönmeye başladığı an (0-1).")] private float fadeStart = 0.6f;

        private ThemedText themed;
        private RectTransform rect;
        private DamageNumbers owner;
        private Vector3 worldPosition;
        private float age;
        private float baseScale;
        private float rise;
        private float jitter;

        // Hasar sayısı hareketi: sabit yatay ayrışma, ekran uzayında dümdüz yükselme ve zar yüzü pop'u
        private bool useDamageMotion;
        private float separationWorldOffset;
        private float riseWorldDistance;
        private bool useDiePop;
        private float diePopDuration;
        private float diePopStartScaleFactor = 1f;
        private float diePopOvershoot;

        /// <summary>Serbest yazı veya zar sonucu gibi hasar dışındaki uçan metinleri oynatır.</summary>
        public void Play(DamageNumbers numbers, Vector3 world, string text, UITextKey key, float scale, float risePixels)
        {
            EnsureComponents();

            owner = numbers;
            worldPosition = world;
            baseScale = scale;
            rise = risePixels;
            jitter = Random.Range(-18f, 18f);
            age = 0f;

            useDamageMotion = false;
            separationWorldOffset = 0f;
            riseWorldDistance = 0f;
            useDiePop = false;
            diePopDuration = 0f;
            diePopStartScaleFactor = 1f;
            diePopOvershoot = 0f;

            ApplyText(text, key);
            gameObject.SetActive(true);
            transform.SetAsLastSibling();
            Refresh();
        }

        /// <summary>
        /// Hasar sayısını ekran uzayında dümdüz yukarı yükselterek oynatır.
        /// Aynı düşmanda kısa sürede çıkan ek sayılar için sabit yatay ayrışma uygular;
        /// zar sonucu hasarında zar yarıçapına oranlı başlangıç boyundan ease-out ve küçük taşmayla büyür.
        /// Mevcut renk, kritik görünümü ve solma süresini korur.
        /// </summary>
        public void PlayDamage(
            DamageNumbers numbers,
            Vector3 worldOrigin,
            float separationOffset,
            float riseDistance,
            bool fromDieFace,
            float dieRadius,
            float popDuration,
            float startSizeRadiusRatio,
            float popOvershoot,
            string text,
            UITextKey key,
            float scale)
        {
            EnsureComponents();

            owner = numbers;
            worldPosition = worldOrigin;
            baseScale = scale;
            rise = 0f;
            jitter = 0f;
            age = 0f;

            useDamageMotion = true;
            separationWorldOffset = separationOffset;
            riseWorldDistance = Mathf.Max(0f, riseDistance);
            useDiePop = fromDieFace && dieRadius > 0f;
            diePopDuration = Mathf.Max(0f, popDuration);
            diePopOvershoot = Mathf.Max(0f, popOvershoot);

            ApplyText(text, key);
            diePopStartScaleFactor = useDiePop
                ? ComputeDieStartScaleFactor(worldOrigin, dieRadius, startSizeRadiusRatio, scale)
                : 1f;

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

        private void Update()
        {
            // Hit-stop sırasında da akıcı kalsın diye gerçek zaman kullanılır
            age += Time.unscaledDeltaTime;
            if (age >= lifetime)
            {
                owner.Release(this);
                return;
            }
            Refresh();
        }

        private void Refresh()
        {
            float safeLifetime = Mathf.Max(0.001f, lifetime);
            float t = Mathf.Clamp01(age / safeLifetime);

            if (useDamageMotion)
            {
                RefreshDamagePosition();
            }
            else if (UIWorldUtility.WorldToLocal(owner.Rect, worldPosition, out Vector2 local))
            {
                float eased = 1f - (1f - t) * (1f - t);
                rect.anchoredPosition = local + new Vector2(jitter, rise * eased);
            }

            float pop;
            if (useDiePop)
            {
                pop = DamageNumberArcUtility.ComputeDiePopScaleFactor(
                    age,
                    diePopDuration,
                    diePopStartScaleFactor,
                    diePopOvershoot);
            }
            else
            {
                pop = popTime > 0f && age < popTime ? Mathf.Lerp(popScale, 1f, age / popTime) : 1f;
            }

            rect.localScale = Vector3.one * (baseScale * pop);

            float fadeDenom = Mathf.Max(0.001f, 1f - fadeStart);
            themed.Text.alpha = t < fadeStart ? 1f : 1f - (t - fadeStart) / fadeDenom;
        }

        private void RefreshDamagePosition()
        {
            // Sabit yatay ayrışma kameranın sağ vektörüyle, dümdüz yükselme kameranın yukarı vektörüyle hesaplanır
            Camera cam = Camera.main;
            Vector3 screenRight = cam != null ? cam.transform.right : Vector3.right;
            Vector3 screenUp = cam != null ? cam.transform.up : Vector3.up;

            float verticalOffset = DamageNumberArcUtility.ComputeVerticalRiseOffset(
                age,
                lifetime,
                riseWorldDistance);

            Vector3 displayWorld = worldPosition
                + screenRight * (separationWorldOffset * DamageNumberArcUtility.ComputeVerticalRiseOffset(age, lifetime * 0.5f, 1f))
                + screenUp * verticalOffset;

            if (UIWorldUtility.WorldToLocal(owner.Rect, displayWorld, out Vector2 local))
            {
                rect.anchoredPosition = local;
            }
        }

        /// <summary>
        /// Zar yüzünden doğan sayının başlangıç görünür boyunu (zar yarıçapı × oran) UI yerel uzayına
        /// yansıtarak normal ölçeğe göre başlangıç ölçek çarpanını hesaplar.
        /// </summary>
        private float ComputeDieStartScaleFactor(
            Vector3 worldOrigin,
            float dieRadius,
            float startSizeRadiusRatio,
            float normalScale)
        {
            if (dieRadius <= 0f || startSizeRadiusRatio <= 0f || themed == null || themed.Text == null || owner == null)
            {
                return 1f;
            }

            Camera cam = Camera.main;
            Vector3 screenUp = cam != null ? cam.transform.up : Vector3.up;
            float desiredWorldHeight = dieRadius * startSizeRadiusRatio;

            if (!UIWorldUtility.WorldToLocal(owner.Rect, worldOrigin, out Vector2 originLocal)
                || !UIWorldUtility.WorldToLocal(owner.Rect, worldOrigin + screenUp * desiredWorldHeight, out Vector2 topLocal))
            {
                return 1f;
            }

            float targetLocalHeight = Vector2.Distance(originLocal, topLocal);
            if (targetLocalHeight <= 0.001f)
            {
                return 1f;
            }

            float normalLocalHeight = Mathf.Max(1f, themed.Text.fontSize * Mathf.Max(0.01f, normalScale));
            return Mathf.Clamp(targetLocalHeight / normalLocalHeight, 0.05f, 1.5f);
        }
    }
}
