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

        public RectTransform Rect { get; private set; }

        private void Awake()
        {
            instance = this;
            Rect = (RectTransform)transform;
        }

        private void OnDestroy()
        {
            if (instance == this) instance = null;
        }

        /// <summary>Bir düşman için can barı oluşturur.</summary>
        public static void Register(Health health, Transform anchor, float height)
        {
            if (instance == null || instance.prefab == null || health == null) return;
            EnemyHealthBarView view = Instantiate(instance.prefab, instance.transform);
            view.Bind(instance, health, anchor, height);
        }

        /// <summary>Elit düşmanın üstüne özellik yazısı ekler.</summary>
        public static void RegisterLabel(Health health, Transform anchor, float height, string text)
        {
            if (instance == null || instance.labelPrefab == null || health == null) return;
            EliteLabelView view = Instantiate(instance.labelPrefab, instance.transform);
            view.Bind(instance, health, anchor, height, text);
        }
    }
}
