using UnityEngine;

namespace BrokenDice.VFX
{
    /// <summary>
    /// Havuzda yönetilen tek bir görsel efekt örneği (parçacık ve isteğe bağlı ışık çizgisi).
    /// Tüm alt ParticleSystem referanslarını ve taban değerlerini ilk kullanımda önbelleğe alır;
    /// çalışma zamanında yeni bellek ayırması (allocation) yapmadan renk, boyut, süre ve yoğunluk uygular.
    /// </summary>
    public class PooledVfx : MonoBehaviour
    {
        private struct BurstRecord
        {
            public int systemIndex;
            public int burstIndex;
            public float baseCount;
        }

        [Header("Özel Efekt Seçenekleri")]
        [SerializeField, Tooltip("Kütüphane rengiyle boyanmayıp kendi başlangıç rengini koruyacak alt sistemler (örn. kemik parçaları).")]
        private ParticleSystem[] preserveColorSystems;

        [SerializeField, Tooltip("İki nokta arasına ışık çizgisi çeken isteğe bağlı LineRenderer.")]
        private LineRenderer beamLine;

        [SerializeField, Tooltip("Işık çizgisi baştan sona hızla kayarak mı ilerlesin (SERİ zinciri), yoksa anında açılıp sönsün mü?")]
        private bool animateBeamTravel;

        [SerializeField, Min(0.01f), Tooltip("Işık çizgisinin temel kalınlığı (ölçek ve yoğunlukla çarpılır).")]
        private float baseLineWidth = 0.1f;

        [SerializeField, Tooltip("Döngüsel (loop) bir efekt mi (örn. dönme halkası)?")]
        private bool isLoopingEffect;

        [SerializeField, Range(0.1f, 0.9f), Tooltip("Kayan ışık çizgisinin uca ulaşma oran süresi.")]
        private float travelHeadPhase = 0.45f;

        [SerializeField, Range(0.05f, 0.8f), Tooltip("Kayan ışık çizgisinin kuyruğunun harekete başlama oran süresi.")]
        private float travelTailStart = 0.25f;

        [SerializeField, Range(0.05f, 1f), Tooltip("Işık çizgisi sönerken kalınlığın düşeceği son oran.")]
        private float lineEndWidthRatio = 0.25f;

        private ParticleSystem[] systems;
        private Color[] baseStartColors;
        private bool[] preserveColorFlags;
        private BurstRecord[] burstRecords;
        private float baseDuration = 0.5f;
        private bool cached;

        // Işık çizgisi çalışma durumu (Update/Tick içinde sıfır ayırma)
        private bool lineActive;
        private Vector3 lineStart;
        private Vector3 lineEnd;
        private Color lineBaseColor;
        private float lineTotalDuration = 0.15f;
        private float lineElapsed;
        private float lineBaseWidth;

        /// <summary>Bu örneğin üretildiği kaynak prefab (havuza geri koymak için).</summary>
        public GameObject SourcePrefab { get; internal set; }

        /// <summary>Havuza dönmesine kalan süre (sn).</summary>
        public float RemainingTime { get; internal set; }

        /// <summary>Şu an aktif olarak oynatılıyor mu?</summary>
        public bool IsInUse { get; internal set; }

        /// <summary>Süre dolunca otomatik değil, çağıran bileşen tarafından elle havuza döndürülecek mi?</summary>
        public bool IsManualRelease { get; internal set; }

        private void Awake()
        {
            EnsureCached();
        }

        /// <summary>Alt parçacık sistemlerini ve başlangıç ayarlarını yalnızca bir kez önbelleğe alır.</summary>
        public void EnsureCached()
        {
            if (cached) return;
            cached = true;

            systems = GetComponentsInChildren<ParticleSystem>(true);
            int count = systems.Length;
            baseStartColors = new Color[count];
            preserveColorFlags = new bool[count];

            int totalBursts = 0;
            float maxDuration = 0.05f;

            for (int i = 0; i < count; i++)
            {
                ParticleSystem ps = systems[i];
                ParticleSystem.MainModule main = ps.main;
                baseStartColors[i] = main.startColor.color;
                preserveColorFlags[i] = ShouldPreserveColor(ps);

                float psTotal = isLoopingEffect
                    ? Mathf.Max(0.05f, main.duration)
                    : main.duration + main.startLifetime.constantMax;
                if (psTotal > maxDuration) maxDuration = psTotal;

                totalBursts += ps.emission.burstCount;
            }

            baseDuration = maxDuration;
            burstRecords = totalBursts > 0 ? new BurstRecord[totalBursts] : System.Array.Empty<BurstRecord>();

            int cursor = 0;
            for (int i = 0; i < count; i++)
            {
                ParticleSystem.EmissionModule emission = systems[i].emission;
                int bCount = emission.burstCount;
                for (int b = 0; b < bCount; b++)
                {
                    ParticleSystem.Burst burst = emission.GetBurst(b);
                    float rawCount = burst.count.constantMax > 0f ? burst.count.constantMax : burst.count.constant;
                    burstRecords[cursor++] = new BurstRecord
                    {
                        systemIndex = i,
                        burstIndex = b,
                        baseCount = Mathf.Max(1f, rawCount),
                    };
                }
            }

            if (beamLine == null)
            {
                beamLine = GetComponentInChildren<LineRenderer>(true);
            }
        }

        /// <summary>Efekti verilen renk, boyut, süre ve yoğunluk çarpanıyla oynatır (sıfır ayırma).</summary>
        public void Play(Color tintColor, float scale, float duration, float intensity)
        {
            DisableBeamLine();
            PlayParticlesInternal(tintColor, scale, duration, intensity);
        }

        /// <summary>İki dünya noktası arasında ışık çizgisi + parçacık efektini oynatır (sıfır ayırma).</summary>
        public void PlayLine(Vector3 from, Vector3 to, Color tintColor, float scale, float duration, float intensity)
        {
            Vector3 delta = to - from;
            Quaternion orient = delta.sqrMagnitude > 0.0001f
                ? Quaternion.LookRotation(delta.normalized, Vector3.up)
                : Quaternion.identity;
            transform.SetPositionAndRotation(from, orient);

            PlayParticlesInternal(tintColor, scale, duration, intensity);

            if (beamLine == null) return;

            float clampedIntensity = Mathf.Clamp(intensity, 0f, 2f);
            float scaleFactor = Mathf.Lerp(0.6f, 1.4f, clampedIntensity * 0.5f);
            float rgbBoost = clampedIntensity > 1f
                ? Mathf.Lerp(1f, 1.45f, clampedIntensity - 1f)
                : Mathf.Clamp01(clampedIntensity);
            float alphaFactor = Mathf.Clamp01(clampedIntensity);

            lineStart = from;
            lineEnd = to;
            lineTotalDuration = Mathf.Max(0.05f, duration);
            lineElapsed = 0f;
            lineBaseWidth = Mathf.Max(0.01f, baseLineWidth * scale * scaleFactor);
            lineBaseColor = new Color(
                tintColor.r * rgbBoost,
                tintColor.g * rgbBoost,
                tintColor.b * rgbBoost,
                Mathf.Clamp01(tintColor.a * alphaFactor));

            beamLine.useWorldSpace = true;
            if (beamLine.positionCount != 2) beamLine.positionCount = 2;
            beamLine.enabled = true;
            lineActive = true;
            ApplyLineAtProgress(0f);
        }

        /// <summary>VfxPool tarafından her kare çağrılır; aktif ışık çizgisini ilerletir ve söndürür (sıfır ayırma).</summary>
        public void TickVisual(float deltaTime)
        {
            if (!lineActive || beamLine == null) return;

            lineElapsed += deltaTime;
            float t = Mathf.Clamp01(lineElapsed / lineTotalDuration);
            ApplyLineAtProgress(t);
            if (t >= 1f)
            {
                DisableBeamLine();
            }
        }

        /// <summary>Tüm parçacıkları ve ışık çizgisini anında durdurur ve temizler.</summary>
        public void StopImmediate()
        {
            EnsureCached();
            DisableBeamLine();
            for (int i = 0; i < systems.Length; i++)
            {
                systems[i].Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
            }
            RemainingTime = 0f;
            IsManualRelease = false;
        }

        private void PlayParticlesInternal(Color tintColor, float scale, float duration, float intensity)
        {
            EnsureCached();

            float clampedIntensity = Mathf.Clamp(intensity, 0f, 2f);
            float scaleFactor = Mathf.Lerp(0.6f, 1.4f, clampedIntensity * 0.5f);
            float finalScale = Mathf.Max(0.05f, scale * scaleFactor);
            transform.localScale = new Vector3(finalScale, finalScale, finalScale);

            float safeDuration = Mathf.Max(0.05f, duration);
            float simSpeed = baseDuration / safeDuration;
            float rgbBoost = clampedIntensity > 1f
                ? Mathf.Lerp(1f, 1.45f, clampedIntensity - 1f)
                : Mathf.Clamp01(clampedIntensity);
            float alphaFactor = Mathf.Clamp01(clampedIntensity);

            for (int i = 0; i < systems.Length; i++)
            {
                ParticleSystem ps = systems[i];
                ParticleSystem.MainModule main = ps.main;
                main.simulationSpeed = simSpeed;

                Color baseColor = baseStartColors[i];
                Color finalColor = preserveColorFlags[i]
                    ? new Color(
                        baseColor.r * rgbBoost,
                        baseColor.g * rgbBoost,
                        baseColor.b * rgbBoost,
                        Mathf.Clamp01(baseColor.a * alphaFactor))
                    : new Color(
                        baseColor.r * tintColor.r * rgbBoost,
                        baseColor.g * tintColor.g * rgbBoost,
                        baseColor.b * tintColor.b * rgbBoost,
                        Mathf.Clamp01(baseColor.a * tintColor.a * alphaFactor));
                main.startColor = finalColor;
            }

            for (int i = 0; i < burstRecords.Length; i++)
            {
                BurstRecord rec = burstRecords[i];
                ParticleSystem ps = systems[rec.systemIndex];
                ParticleSystem.EmissionModule emission = ps.emission;
                ParticleSystem.Burst burst = emission.GetBurst(rec.burstIndex);
                int maxParticles = Mathf.Max(1, ps.main.maxParticles);
                int scaledCount = Mathf.Clamp(Mathf.RoundToInt(rec.baseCount * clampedIntensity), 1, maxParticles);
                burst.count = new ParticleSystem.MinMaxCurve(scaledCount);
                emission.SetBurst(rec.burstIndex, burst);
            }

            for (int i = 0; i < systems.Length; i++)
            {
                systems[i].Clear(false);
                systems[i].Play(false);
            }

            RemainingTime = safeDuration;
        }

        private void ApplyLineAtProgress(float t)
        {
            if (animateBeamTravel)
            {
                float headPhase = Mathf.Max(0.05f, travelHeadPhase);
                float tailSpan = Mathf.Max(0.05f, 1f - travelTailStart);
                float headT = Mathf.Clamp01(t / headPhase);
                float tailT = Mathf.Clamp01((t - travelTailStart) / tailSpan);
                beamLine.SetPosition(0, Vector3.Lerp(lineStart, lineEnd, tailT));
                beamLine.SetPosition(1, Vector3.Lerp(lineStart, lineEnd, headT));
            }
            else
            {
                beamLine.SetPosition(0, lineStart);
                beamLine.SetPosition(1, lineEnd);
            }

            float fade = 1f - t * t;
            Color c = lineBaseColor;
            c.a *= fade;
            beamLine.startColor = c;
            beamLine.endColor = c;
            beamLine.widthMultiplier = lineBaseWidth * Mathf.Lerp(1f, lineEndWidthRatio, t);
        }

        private void DisableBeamLine()
        {
            lineActive = false;
            if (beamLine != null) beamLine.enabled = false;
        }

        private bool ShouldPreserveColor(ParticleSystem ps)
        {
            if (preserveColorSystems == null) return false;
            for (int i = 0; i < preserveColorSystems.Length; i++)
            {
                if (preserveColorSystems[i] == ps) return true;
            }
            return false;
        }
    }
}
