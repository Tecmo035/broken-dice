using System.Collections.Generic;
using BrokenDice.Combat;
using UnityEngine;

namespace BrokenDice.UI
{
    /// <summary>
    /// Düşman can barlarını üreten katman. Düşmanlar Start'ta kendini kaydeder.
    /// Görünüşü EnemyHealthBar prefabı ve UITheme (EnemyBarBack/Fill/Trail) belirler.
    /// </summary>
    [RequireComponent(typeof(RectTransform))]
    public class EnemyHealthBars : MonoBehaviour
    {
        [SerializeField] private EnemyHealthBarView prefab;
        [SerializeField, Tooltip("Elit düşmanların üstündeki yazı.")] private EliteLabelView labelPrefab;

        private static EnemyHealthBars instance;
        private readonly Dictionary<Transform, EnemyHealthBarView> barsByAnchor = new Dictionary<Transform, EnemyHealthBarView>();

        public RectTransform Rect { get; private set; }

        private CanvasGroup group;

        private void Awake()
        {
            instance = this;
            Rect = (RectTransform)transform;
            group = GetComponent<CanvasGroup>();
            if (group == null) group = gameObject.AddComponent<CanvasGroup>();
            group.blocksRaycasts = false;
            ApplySetting();
            BrokenDice.Core.GameSettings.Changed += ApplySetting;
        }

        /// <summary>Ayarlar > Oynanış > Düşman can barları.</summary>
        private void ApplySetting()
        {
            if (group != null) group.alpha = BrokenDice.Core.GameSettings.EnemyHealthBars ? 1f : 0f;
        }

        private void OnDestroy()
        {
            BrokenDice.Core.GameSettings.Changed -= ApplySetting;
            barsByAnchor.Clear();
            if (instance == this) instance = null;
        }

        /// <summary>Bir düşman için can barı oluşturur.</summary>
        public static void Register(Health health, Transform anchor, float height)
        {
            if (instance == null || instance.prefab == null || health == null) return;
            EnemyHealthBarView view = Instantiate(instance.prefab, instance.transform);
            view.Bind(instance, health, anchor, height);
            if (anchor != null) instance.barsByAnchor[anchor] = view;
        }

        /// <summary>Elit düşmanın üstüne özellik yazısı ekler.</summary>
        public static void RegisterLabel(Health health, Transform anchor, float height, string text)
        {
            if (instance == null || instance.labelPrefab == null || health == null) return;
            EliteLabelView view = Instantiate(instance.labelPrefab, instance.transform);
            view.Bind(instance, health, anchor, height, text);
        }

        /// <summary>
        /// Verilen hedefe ait görünür bir can barı varsa dünya konumunu döndürür.
        /// Can barı yoksa veya gizliyse false döner.
        /// </summary>
        public static bool TryGetVisibleHealthBarWorldPosition(Transform anchor, out Vector3 worldPosition)
        {
            worldPosition = Vector3.zero;
            if (instance == null || anchor == null) return false;
            if (!instance.barsByAnchor.TryGetValue(anchor, out EnemyHealthBarView view) || view == null) return false;
            if (!view.IsVisible) return false;

            worldPosition = view.WorldPosition;
            return true;
        }

        /// <summary>Yok edilen can barını takip sözlüğünden çıkarır.</summary>
        internal void Unregister(Transform anchor, EnemyHealthBarView view)
        {
            if (anchor == null) return;
            if (barsByAnchor.TryGetValue(anchor, out EnemyHealthBarView existing) && existing == view)
            {
                barsByAnchor.Remove(anchor);
            }
        }
    }
}
