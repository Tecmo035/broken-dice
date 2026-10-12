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
        [SerializeField] private DamageNumberView prefab;
        [SerializeField, Tooltip("Başlangıçta hazırlanacak sayı adedi.")] private int prewarm = 12;

        private static DamageNumbers instance;
        private readonly Stack<DamageNumberView> pool = new Stack<DamageNumberView>();

        public RectTransform Rect { get; private set; }

        private void Awake()
        {
            instance = this;
            Rect = (RectTransform)transform;
            for (int i = 0; i < prewarm; i++) Release(Create());
        }

        private void OnDestroy()
        {
            if (instance == this) instance = null;
        }

        /// <summary>Verilen hasarı gösterir.</summary>
        public static void ShowDamage(Vector3 worldPosition, int amount, bool critical)
        {
            Show(worldPosition, amount.ToString(), critical ? UITextKey.DamageCritical : UITextKey.DamageNormal, critical ? 1.15f : 1f, 70f);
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
