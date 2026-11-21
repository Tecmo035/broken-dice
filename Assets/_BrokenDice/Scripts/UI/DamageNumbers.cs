using System.Collections.Generic;
using UnityEngine;

namespace BrokenDice.UI
{
    /// <summary>
    /// Hasar sayılarını ve zar sonuçlarını ekranda gösterir (havuzlu).
    /// Kullanım: DamageNumbers.ShowDamage(nokta, 24, kritikMi, hedefTransform)
    /// Görünüşü UITheme'deki DamageNormal / DamageCritical / DieResult stilleri belirler.
    /// </summary>
    [RequireComponent(typeof(RectTransform))]
    public class DamageNumbers : MonoBehaviour
    {
        private struct RecentSpawn
        {
            public bool HasTarget;
            public int TargetId;
            public Vector3 WorldPosition;
            public float Time;
        }

        [SerializeField] private DamageNumberView prefab;
        [SerializeField, Tooltip("Başlangıçta hazırlanacak sayı adedi.")] private int prewarm = 12;

        [Header("Doğuş ve Yükselme")]
        [SerializeField, Min(0f), Tooltip("Zar yüzünden doğan hasar sayısının normal boyuna büyüme süresi (sn).")]
        private float popDuration = 0.12f;

        [SerializeField, Min(0.05f), Tooltip("Zar sonucu hasarında başlangıç görünür boyunun zar yarıçapına oranı.")]
        private float startSizeRadiusRatio = 0.6f;

        [SerializeField, Min(0f), Tooltip("Zar yüzünden büyürken normal boyutun üstüne çıkacağı küçük taşma oranı (0 = taşmasız).")]
        private float popOvershoot = 0.12f;

        [SerializeField, Min(0f), Tooltip("Hasar sayısının ömrü boyunca ekran uzayında dümdüz yukarı yükselme mesafesi (dünya birimi).")]
        private float riseDistance = 1.4f;

        [Header("Ayrışma")]
        [SerializeField, Min(0f), Tooltip("Aynı düşmanda birden fazla hasar sayısının yatay ayrışması için zaman penceresi (sn).")]
        private float separationWindow = 0.2f;

        [SerializeField, Range(0.3f, 0.5f), Tooltip("Aynı düşmanda kısa sürede çıkan ek sayıların sabit yatay ayrışma mesafesi (dünya birimi).")]
        private float separationDistance = 0.4f;

        [SerializeField, Min(0f), Tooltip("Hedef transform verilmediğinde iki sayının aynı düşmanda sayılması için dünya mesafesi eşiği (birim).")]
        private float fallbackGroupRadius = 1.2f;

        [Header("Sıralama")]
        [SerializeField, Tooltip("Hasar sayılarının her zaman zarın ve can barlarının önünde çizilmesi için Canvas sıralama değeri (Sorting Order).")]
        private int sortingOrder = 6;

        private static DamageNumbers instance;
        private readonly Stack<DamageNumberView> pool = new Stack<DamageNumberView>();
        private readonly List<RecentSpawn> recentSpawns = new List<RecentSpawn>(16);
        private Canvas sortingCanvas;

        public RectTransform Rect { get; private set; }

        private void Awake()
        {
            instance = this;
            Rect = (RectTransform)transform;
            recentSpawns.Clear();
            ConfigureSorting();
            for (int i = 0; i < prewarm; i++) Release(Create());
        }

        private void OnEnable()
        {
            ConfigureSorting();
        }

        private void OnValidate()
        {
            if (Application.isPlaying) ConfigureSorting();
        }

        private void OnDestroy()
        {
            recentSpawns.Clear();
            if (instance == this) instance = null;
        }

        /// <summary>
        /// Düşmana çıkan hasarı doğduğu noktadan ekran uzayında dümdüz yukarı yükselterek gösterir.
        /// </summary>
        public static void ShowDamage(Vector3 worldPosition, int amount, bool critical, Transform target = null)
        {
            ShowDamage(
                worldPosition,
                amount,
                critical ? UITextKey.DamageCritical : UITextKey.DamageNormal,
                critical ? 1.15f : 1f,
                target);
        }

        /// <summary>
        /// Özel tema anahtarı ve ölçekle (örn. zehir hasarı) düşman hasar sayısını gösterir.
        /// </summary>
        public static void ShowDamage(Vector3 worldPosition, int amount, UITextKey key, float scale, Transform target = null)
        {
            if (instance == null || instance.prefab == null) return;
            instance.SpawnDamage(worldPosition, amount.ToString(), key, scale, target, false, 0f);
        }

        /// <summary>
        /// Zarın kameraya dönük sonuç yüzünden doğan hasar sayısını, zar yarıçapına oranlı
        /// başlangıç boyundan ease-out ve küçük taşmayla büyüterek dümdüz yukarı yükseltir.
        /// </summary>
        public static void ShowDamageFromDieFace(
            Vector3 faceWorldPosition,
            Transform dieTransform,
            Vector3 faceWorldOffset,
            float dieRadius,
            int amount,
            bool critical,
            Transform target = null)
        {
            if (instance == null || instance.prefab == null) return;
            instance.SpawnDamage(
                faceWorldPosition,
                amount.ToString(),
                critical ? UITextKey.DamageCritical : UITextKey.DamageNormal,
                critical ? 1.15f : 1f,
                target,
                dieRadius > 0f,
                dieRadius);
        }

        /// <summary>Zarın attığı sonucu gösterir (en yüksek yüz biraz daha büyük).</summary>
        public static void ShowRoll(Vector3 worldPosition, int roll, bool isMax)
        {
            Show(worldPosition, roll.ToString(), UITextKey.DieResult, isMax ? 1.3f : 1f, 35f);
        }

        /// <summary>Serbest yazı gösterir (örn. "+1 ZAR").</summary>
        public static void Show(Vector3 worldPosition, string text, UITextKey key, float scale = 1f, float rise = 60f)
        {
            if (instance == null || instance.prefab == null) return;
            DamageNumberView view = instance.pool.Count > 0 ? instance.pool.Pop() : instance.Create();
            view.Play(instance, worldPosition, text, key, scale, rise);
        }

        private void SpawnDamage(
            Vector3 worldOrigin,
            string text,
            UITextKey key,
            float scale,
            Transform target,
            bool fromDieFace,
            float dieRadius)
        {
            float signedSeparationOffset = ReserveSeparationOffset(worldOrigin, target);
            DamageNumberView view = pool.Count > 0 ? pool.Pop() : Create();
            view.PlayDamage(
                this,
                worldOrigin,
                signedSeparationOffset,
                riseDistance,
                fromDieFace,
                dieRadius,
                popDuration,
                startSizeRadiusRatio,
                popOvershoot,
                text,
                key,
                scale);
        }

        /// <summary>
        /// Aynı düşmanda separationWindow içinde birden fazla sayı çıktığında sabit yatay ayrışma ofsetini hesaplar.
        /// İlk sayı ortada kalır (0), sonrakiler sırayla sağ (+d), sol (-d), sağ (+d), sol (-d) ayrışır.
        /// </summary>
        private float ReserveSeparationOffset(Vector3 worldPosition, Transform target)
        {
            float now = Time.unscaledTime;
            bool hasTarget = target != null;
            int targetId = hasTarget ? target.GetInstanceID() : 0;
            float radiusSq = fallbackGroupRadius * fallbackGroupRadius;
            int separationIndex = 0;

            for (int i = recentSpawns.Count - 1; i >= 0; i--)
            {
                if (now - recentSpawns[i].Time > separationWindow)
                {
                    recentSpawns.RemoveAt(i);
                    continue;
                }

                bool sameEnemy = hasTarget && recentSpawns[i].HasTarget
                    ? recentSpawns[i].TargetId == targetId
                    : (recentSpawns[i].WorldPosition - worldPosition).sqrMagnitude <= radiusSq;

                if (sameEnemy)
                {
                    separationIndex++;
                }
            }

            recentSpawns.Add(new RecentSpawn
            {
                HasTarget = hasTarget,
                TargetId = targetId,
                WorldPosition = worldPosition,
                Time = now,
            });

            return DamageNumberArcUtility.ComputeSignedSeparationOffset(separationIndex, separationDistance);
        }

        /// <summary>
        /// Hasar sayıları katmanını kendi Canvas sıralamasıyla zar ve can barlarının önüne alır.
        /// </summary>
        private void ConfigureSorting()
        {
            transform.SetAsLastSibling();

            if (sortingCanvas == null) sortingCanvas = GetComponent<Canvas>();
            if (sortingCanvas == null) sortingCanvas = gameObject.AddComponent<Canvas>();

            sortingCanvas.overrideSorting = true;
            sortingCanvas.sortingOrder = sortingOrder;
        }

        private DamageNumberView Create()
        {
            DamageNumberView view = Instantiate(prefab, transform);
            view.gameObject.SetActive(false);
            return view;
        }

        public void Release(DamageNumberView view)
        {
            view.gameObject.SetActive(false);
            pool.Push(view);
        }
    }
}
