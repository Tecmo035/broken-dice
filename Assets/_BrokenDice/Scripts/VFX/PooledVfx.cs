using UnityEngine;

namespace BrokenDice.VFX
{
    /// <summary>
    /// Havuzda yönetilen tek bir parçacık efekti örneği.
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

        private ParticleSystem[] systems;
        private Color[] baseStartColors;
        private BurstRecord[] burstRecords;
        private float baseDuration = 0.5f;
        private bool cached;

        /// <summary>Bu örneğin üretildiği kaynak prefab (havuza geri koymak için).</summary>
        public GameObject SourcePrefab { get; internal set; }

        /// <summary>Havuza dönmesine kalan süre (sn).</summary>
        public float RemainingTime { get; internal set; }

        /// <summary>Şu an aktif olarak oynatılıyor mu?</summary>
        public bool IsInUse { get; internal set; }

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

            int totalBursts = 0;
            float maxDuration = 0.05f;

            for (int i = 0; i < count; i++)
            {
                ParticleSystem ps = systems[i];
                ParticleSystem.MainModule main = ps.main;
                baseStartColors[i] = main.startColor.color;

                float psTotal = main.duration + main.startLifetime.constantMax;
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
        }

        /// <summary>Efekti verilen renk, boyut, süre ve yoğunluk çarpanıyla oynatır (sıfır ayırma).</summary>
        public void Play(Color tintColor, float scale, float duration, float intensity)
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
                Color finalColor = new Color(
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

        /// <summary>Tüm parçacıkları anında durdurur ve temizler.</summary>
        public void StopImmediate()
        {
            EnsureCached();
            for (int i = 0; i < systems.Length; i++)
            {
                systems[i].Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
            }
            RemainingTime = 0f;
        }
    }
}
