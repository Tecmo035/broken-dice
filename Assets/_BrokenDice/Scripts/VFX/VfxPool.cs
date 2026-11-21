using System.Collections.Generic;
using UnityEngine;

namespace BrokenDice.VFX
{
    /// <summary>
    /// Parçacık ve ışık çizgisi efektlerini önceden ayırıp yeniden kullanan efekt havuzu.
    /// Her atışta Instantiate/Destroy yapmaz; süresi dolan efektleri otomatik olarak havuza döndürür.
    /// Sıralı kombo zincirleri için sabit boyutlu zamanlayıcı kuyruğu kullanır; Update'te bellek ayırmaz.
    /// </summary>
    public class VfxPool : MonoBehaviour
    {
        private struct ScheduledSpawn
        {
            public VfxLibrary library;
            public VfxType type;
            public Vector3 position;
            public Vector3 endPosition;
            public Quaternion rotation;
            public bool isLine;
            public float remainingDelay;
        }

        private const int MaxScheduledSpawns = 32;
        private static VfxPool instance;

        [Header("Havuz Ayarları")]
        [SerializeField, Min(1), Tooltip("Her efekt türü için başlangıçta hazırlanacak örnek sayısı.")]
        private int initialPoolSize = 6;

        [SerializeField, Min(1), Tooltip("Her efekt türü için en fazla üretilebilecek örnek sayısı.")]
        private int maxPoolSize = 24;

        private readonly Dictionary<GameObject, Stack<PooledVfx>> available = new Dictionary<GameObject, Stack<PooledVfx>>(VfxLibrary.EffectCount);
        private readonly Dictionary<GameObject, int> createdCounts = new Dictionary<GameObject, int>(VfxLibrary.EffectCount);
        private readonly List<PooledVfx> active = new List<PooledVfx>(96);
        private readonly ScheduledSpawn[] scheduled = new ScheduledSpawn[MaxScheduledSpawns];
        private int scheduledCount;

        /// <summary>Her efekt türü için ön-hazırlama sayısı.</summary>
        public int InitialPoolSize
        {
            get => initialPoolSize;
            set => initialPoolSize = Mathf.Max(1, value);
        }

        /// <summary>Her efekt türü için üst sınır.</summary>
        public int MaxPoolSize
        {
            get => maxPoolSize;
            set => maxPoolSize = Mathf.Max(1, value);
        }

        /// <summary>Sahnedeki etkin efekt havuzu (yoksa otomatik oluşturulur).</summary>
        public static VfxPool Instance
        {
            get
            {
                if (instance == null)
                {
                    instance = FindFirstObjectByType<VfxPool>();
                    if (instance == null)
                    {
                        GameObject go = new GameObject("[VfxPool]");
                        instance = go.AddComponent<VfxPool>();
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
        }

        private void OnDestroy()
        {
            if (instance == this) instance = null;
            available.Clear();
            createdCounts.Clear();
            active.Clear();
            ClearScheduled();
        }

        private void Update()
        {
            Tick(Time.deltaTime);
        }

        /// <summary>Zamanlanmış ve aktif efektleri günceller, süresi bitenleri havuza döndürür (sıfır ayırma).</summary>
        public void Tick(float deltaTime)
        {
            for (int i = scheduledCount - 1; i >= 0; i--)
            {
                scheduled[i].remainingDelay -= deltaTime;
                if (scheduled[i].remainingDelay > 0f) continue;

                ScheduledSpawn job = scheduled[i];
                int last = scheduledCount - 1;
                scheduled[i] = scheduled[last];
                scheduled[last] = default;
                scheduledCount = last;

                if (job.library == null) continue;
                if (job.isLine) SpawnLine(job.library, job.type, job.position, job.endPosition);
                else Spawn(job.library, job.type, job.position, job.rotation);
            }

            for (int i = active.Count - 1; i >= 0; i--)
            {
                PooledVfx item = active[i];
                if (item == null)
                {
                    active.RemoveAt(i);
                    continue;
                }

                item.TickVisual(deltaTime);

                if (item.IsManualRelease) continue;

                item.RemainingTime -= deltaTime;
                if (item.RemainingTime <= 0f)
                {
                    ReleaseAtIndex(i);
                }
            }
        }

        /// <summary>Kütüphanedeki tüm efekt türlerini başlangıç sayısı kadar önceden hazırlar.</summary>
        public void PrewarmLibrary(VfxLibrary library)
        {
            if (library == null) return;

            for (int i = 0; i < VfxLibrary.EffectCount; i++)
            {
                PrewarmEntry(library.GetEntry((VfxType)i));
            }
        }

        /// <summary>Verilen prefab için havuzda en az count adet örnek hazır olmasını sağlar.</summary>
        public void Prewarm(GameObject prefab, int count)
        {
            if (prefab == null || count <= 0) return;

            int target = Mathf.Min(count, maxPoolSize);
            int created = GetCreatedCount(prefab);
            Stack<PooledVfx> stack = GetOrCreateStack(prefab);

            while (created < target)
            {
                PooledVfx vfx = CreateInstance(prefab);
                if (vfx == null) break;

                vfx.gameObject.SetActive(false);
                vfx.IsInUse = false;
                stack.Push(vfx);
                created++;
                createdCounts[prefab] = created;
            }
        }

        /// <summary>Kütüphaneden verilen efekt türünü güncel Inspector ayarlarıyla oynatır.</summary>
        public PooledVfx Spawn(VfxLibrary library, VfxType type, Vector3 position, Quaternion rotation)
        {
            return Spawn(library, type, position, rotation, 1f);
        }

        /// <summary>Kütüphaneden verilen efekt türünü isteğe bağlı süre çarpanıyla oynatır.</summary>
        public PooledVfx Spawn(VfxLibrary library, VfxType type, Vector3 position, Quaternion rotation, float durationMultiplier)
        {
            if (library == null) return null;

            float intensity = library.IntensityMultiplier;
            if (intensity <= 0.001f) return null;

            if (!library.TryGetEntry(type, out VfxEntry entry)) return null;

            float duration = Mathf.Max(0.05f, entry.Duration * Mathf.Max(0.1f, durationMultiplier));
            return Spawn(entry.Prefab, position, rotation, entry.Color, entry.Scale, duration, intensity);
        }

        /// <summary>Verilen prefabı havuzdan alıp konumlandırır ve oynatır.</summary>
        public PooledVfx Spawn(
            GameObject prefab,
            Vector3 position,
            Quaternion rotation,
            Color color,
            float scale,
            float duration,
            float intensity = 1f)
        {
            if (prefab == null || intensity <= 0.001f) return null;

            PooledVfx vfx = Acquire(prefab);
            if (vfx == null) return null;

            Transform t = vfx.transform;
            t.SetPositionAndRotation(position, rotation);
            vfx.gameObject.SetActive(true);
            vfx.IsInUse = true;
            vfx.IsManualRelease = false;
            vfx.Play(color, scale, duration, intensity);
            active.Add(vfx);
            return vfx;
        }

        /// <summary>İki dünya noktası arasına ışık çizgisi + parçacık efekti oynatır.</summary>
        public PooledVfx SpawnLine(VfxLibrary library, VfxType type, Vector3 from, Vector3 to)
        {
            if (library == null) return null;

            float intensity = library.IntensityMultiplier;
            if (intensity <= 0.001f) return null;

            if (!library.TryGetEntry(type, out VfxEntry entry)) return null;

            return SpawnLine(entry.Prefab, from, to, entry.Color, entry.Scale, entry.Duration, intensity);
        }

        /// <summary>Verilen prefabı havuzdan alıp iki nokta arasında çizgi efekti olarak oynatır.</summary>
        public PooledVfx SpawnLine(
            GameObject prefab,
            Vector3 from,
            Vector3 to,
            Color color,
            float scale,
            float duration,
            float intensity = 1f)
        {
            if (prefab == null || intensity <= 0.001f) return null;

            PooledVfx vfx = Acquire(prefab);
            if (vfx == null) return null;

            vfx.gameObject.SetActive(true);
            vfx.IsInUse = true;
            vfx.IsManualRelease = false;
            vfx.PlayLine(from, to, color, scale, duration, intensity);
            active.Add(vfx);
            return vfx;
        }

        /// <summary>Döngüsel bir efekti (örn. dönme halkası) elle Return edilene kadar açık kalacak biçimde başlatır.</summary>
        public PooledVfx SpawnLoop(VfxLibrary library, VfxType type, Vector3 position, Quaternion rotation)
        {
            if (library == null) return null;

            float intensity = library.IntensityMultiplier;
            if (intensity <= 0.001f) return null;

            if (!library.TryGetEntry(type, out VfxEntry entry)) return null;

            PooledVfx vfx = Acquire(entry.Prefab);
            if (vfx == null) return null;

            Transform t = vfx.transform;
            t.SetPositionAndRotation(position, rotation);
            vfx.gameObject.SetActive(true);
            vfx.IsInUse = true;
            vfx.IsManualRelease = true;
            vfx.Play(entry.Color, entry.Scale, entry.Duration, intensity);
            active.Add(vfx);
            return vfx;
        }

        /// <summary>Verilen efekti gecikmeli olarak oynatılmak üzere sabit kuyruğa ekler (sıfır ayırma).</summary>
        public void ScheduleSpawn(VfxLibrary library, VfxType type, Vector3 position, Quaternion rotation, float delay)
        {
            if (library == null) return;
            if (delay <= 0.0001f)
            {
                Spawn(library, type, position, rotation);
                return;
            }
            if (scheduledCount >= MaxScheduledSpawns) return;

            scheduled[scheduledCount++] = new ScheduledSpawn
            {
                library = library,
                type = type,
                position = position,
                rotation = rotation,
                isLine = false,
                remainingDelay = delay,
            };
        }

        /// <summary>İki nokta arası çizgi efektini gecikmeli olarak oynatılmak üzere sabit kuyruğa ekler (sıfır ayırma).</summary>
        public void ScheduleLine(VfxLibrary library, VfxType type, Vector3 from, Vector3 to, float delay)
        {
            if (library == null) return;
            if (delay <= 0.0001f)
            {
                SpawnLine(library, type, from, to);
                return;
            }
            if (scheduledCount >= MaxScheduledSpawns) return;

            scheduled[scheduledCount++] = new ScheduledSpawn
            {
                library = library,
                type = type,
                position = from,
                endPosition = to,
                rotation = Quaternion.identity,
                isLine = true,
                remainingDelay = delay,
            };
        }

        /// <summary>Bir efekt örneğini erken durdurup hemen havuza döndürür.</summary>
        public void Return(PooledVfx vfx)
        {
            if (vfx == null || !vfx.IsInUse) return;

            for (int i = active.Count - 1; i >= 0; i--)
            {
                if (active[i] == vfx)
                {
                    ReleaseAtIndex(i);
                    return;
                }
            }

            ReturnInternal(vfx);
        }

        /// <summary>Belirli bir prefab için havuzda bekleyen hazır örnek sayısını döndürür.</summary>
        public int GetAvailableCount(GameObject prefab)
        {
            if (prefab == null) return 0;
            return available.TryGetValue(prefab, out Stack<PooledVfx> stack) ? stack.Count : 0;
        }

        /// <summary>Belirli bir prefab için toplam üretilmiş örnek sayısını döndürür.</summary>
        public int GetCreatedCount(GameObject prefab)
        {
            if (prefab == null) return 0;
            return createdCounts.TryGetValue(prefab, out int count) ? count : 0;
        }

        /// <summary>Şu an sahnede oynatılan toplam aktif efekt sayısını döndürür.</summary>
        public int GetActiveCount() => active.Count;

        /// <summary>Bekleyen gecikmeli efekt sayısını döndürür.</summary>
        public int GetScheduledCount() => scheduledCount;

        /// <summary>Havuzdaki, aktif ve zamanlanmış tüm efekt örneklerini temizler.</summary>
        public void Clear()
        {
            ClearScheduled();

            for (int i = active.Count - 1; i >= 0; i--)
            {
                DestroyPooledObject(active[i]);
            }
            active.Clear();

            foreach (KeyValuePair<GameObject, Stack<PooledVfx>> pair in available)
            {
                Stack<PooledVfx> stack = pair.Value;
                while (stack.Count > 0)
                {
                    DestroyPooledObject(stack.Pop());
                }
            }

            available.Clear();
            createdCounts.Clear();
        }

        private void ClearScheduled()
        {
            for (int i = 0; i < scheduledCount; i++)
            {
                scheduled[i] = default;
            }
            scheduledCount = 0;
        }

        private void PrewarmEntry(VfxEntry entry)
        {
            if (entry == null || entry.Prefab == null) return;
            if (GetCreatedCount(entry.Prefab) > 0) return;
            Prewarm(entry.Prefab, initialPoolSize);
        }

        private PooledVfx Acquire(GameObject prefab)
        {
            Stack<PooledVfx> stack = GetOrCreateStack(prefab);
            while (stack.Count > 0)
            {
                PooledVfx pooled = stack.Pop();
                if (pooled != null) return pooled;
            }

            int created = GetCreatedCount(prefab);
            if (created < maxPoolSize)
            {
                PooledVfx fresh = CreateInstance(prefab);
                if (fresh != null)
                {
                    createdCounts[prefab] = created + 1;
                    return fresh;
                }
            }

            // Üst sınıra ulaşıldıysa aynı prefabın en eski aktif örneğini geri dönüştür (yeni üretim yapma)
            for (int i = 0; i < active.Count; i++)
            {
                PooledVfx candidate = active[i];
                if (candidate != null && candidate.SourcePrefab == prefab && !candidate.IsManualRelease)
                {
                    active.RemoveAt(i);
                    candidate.StopImmediate();
                    candidate.IsInUse = false;
                    return candidate;
                }
            }

            return null;
        }

        private PooledVfx CreateInstance(GameObject prefab)
        {
            GameObject go = Instantiate(prefab, transform);
            go.name = prefab.name + "_Pooled";
            PooledVfx vfx = go.GetComponent<PooledVfx>();
            if (vfx == null) vfx = go.AddComponent<PooledVfx>();
            vfx.SourcePrefab = prefab;
            vfx.EnsureCached();
            return vfx;
        }

        private void ReleaseAtIndex(int index)
        {
            PooledVfx vfx = active[index];
            active.RemoveAt(index);
            ReturnInternal(vfx);
        }

        private void ReturnInternal(PooledVfx vfx)
        {
            if (vfx == null) return;

            vfx.StopImmediate();
            vfx.IsInUse = false;
            vfx.gameObject.SetActive(false);

            if (vfx.SourcePrefab != null)
            {
                GetOrCreateStack(vfx.SourcePrefab).Push(vfx);
            }
        }

        private Stack<PooledVfx> GetOrCreateStack(GameObject prefab)
        {
            if (!available.TryGetValue(prefab, out Stack<PooledVfx> stack))
            {
                stack = new Stack<PooledVfx>(initialPoolSize);
                available.Add(prefab, stack);
            }
            return stack;
        }

        private static void DestroyPooledObject(PooledVfx vfx)
        {
            if (vfx == null) return;
            if (Application.isPlaying) Destroy(vfx.gameObject);
            else DestroyImmediate(vfx.gameObject);
        }
    }
}
