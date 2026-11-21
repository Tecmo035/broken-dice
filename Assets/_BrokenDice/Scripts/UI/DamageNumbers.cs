using System.Collections.Generic;
using UnityEngine;

namespace BrokenDice.UI
{
    /// <summary>
    /// Hasar sayılarını ve zar sonuçlarını ekranda gösterir (havuzlu).
    /// Kullanım: DamageNumbers.ShowDamage(nokta, 24, kritikMi)
    /// Görünüşü UITheme'deki DamageNormal / DamageCritical / DieResult stilleri belirler.
    /// </summary>
    [RequireComponent(typeof(RectTransform))]
    public class DamageNumbers : MonoBehaviour
    {
        private struct RecentSpawn
        {
            public Vector3 WorldPosition;
            public float Time;
        }

        [SerializeField] private DamageNumberView prefab;
        [SerializeField, Tooltip("Başlangıçta hazırlanacak sayı adedi.")] private int prewarm = 12;

        [Header("Çakışma Önleme")]
        [SerializeField, Min(0f), Tooltip("Aynı noktaya gelen sayıların yatay kaydırılması için zaman penceresi (sn).")]
        private float overlapWindow = 0.2f;
        [SerializeField, Min(0f), Tooltip("İki sayının aynı noktada sayılması için dünya mesafesi eşiği (birim).")]
        private float overlapWorldRadius = 0.65f;
        [SerializeField, Min(0f), Tooltip("Aynı noktaya kısa sürede gelen sayılara uygulanan yatay kaydırma adımı (UI piksel).")]
        private float overlapHorizontalStep = 46f;

        private static DamageNumbers instance;
        private readonly Stack<DamageNumberView> pool = new Stack<DamageNumberView>();
        private readonly List<RecentSpawn> recentSpawns = new List<RecentSpawn>(16);

        public RectTransform Rect { get; private set; }

        private void Awake()
        {
            instance = this;
            Rect = (RectTransform)transform;
            recentSpawns.Clear();
            for (int i = 0; i < prewarm; i++) Release(Create());
        }

        private void OnDestroy()
        {
            recentSpawns.Clear();
            if (instance == this) instance = null;
        }

        /// <summary>Verilen hasarı gösterir.</summary>
        public static void ShowDamage(Vector3 worldPosition, int amount, bool critical)
        {
            Show(worldPosition, amount.ToString(), critical ? UITextKey.DamageCritical : UITextKey.DamageNormal, critical ? 1.15f : 1f, 70f);
        }

        /// <summary>Zarın kameraya dönük sonuç yüzünden fırlayan hasar sayısını gösterir.</summary>
        public static void ShowDamageFromDieFace(
            Vector3 faceWorldPosition,
            Transform dieTransform,
            Vector3 faceWorldOffset,
            float dieRadius,
            int amount,
            bool critical)
        {
            if (instance == null || instance.prefab == null) return;
            float horizontalOffset = instance.ReserveHorizontalOverlapOffset(faceWorldPosition);
            DamageNumberView view = instance.pool.Count > 0 ? instance.pool.Pop() : instance.Create();
            view.PlayFromDieFace(
                instance,
                faceWorldPosition,
                dieTransform,
                faceWorldOffset,
                dieRadius,
                horizontalOffset,
                amount.ToString(),
                critical ? UITextKey.DamageCritical : UITextKey.DamageNormal,
                critical ? 1.15f : 1f,
                70f);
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

        /// <summary>
        /// Son overlapWindow sn içinde aynı dünya noktası yakınında doğan sayıları sayar
        /// ve üst üste binmemeleri için sırayla 0, +1, -1, +2, -2 adımlı yatay kaydırma döndürür.
        /// </summary>
        private float ReserveHorizontalOverlapOffset(Vector3 worldPosition)
        {
            float now = Time.unscaledTime;
            float radiusSq = overlapWorldRadius * overlapWorldRadius;
            int nearbyCount = 0;

            for (int i = recentSpawns.Count - 1; i >= 0; i--)
            {
                if (now - recentSpawns[i].Time > overlapWindow)
                {
                    recentSpawns.RemoveAt(i);
                    continue;
                }

                if ((recentSpawns[i].WorldPosition - worldPosition).sqrMagnitude <= radiusSq)
                {
                    nearbyCount++;
                }
            }

            recentSpawns.Add(new RecentSpawn { WorldPosition = worldPosition, Time = now });

            if (nearbyCount == 0 || overlapHorizontalStep <= 0f) return 0f;

            int stepIndex = (nearbyCount + 1) / 2;
            float sign = (nearbyCount % 2 == 1) ? 1f : -1f;
            return sign * stepIndex * overlapHorizontalStep;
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
