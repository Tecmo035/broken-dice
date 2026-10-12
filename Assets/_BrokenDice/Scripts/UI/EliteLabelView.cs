using BrokenDice.Combat;
using UnityEngine;

namespace BrokenDice.UI
{
    /// <summary>Elit düşmanın üstünde özelliklerini yazan etiket (örn. "ELİT · Hızlı · Zırhlı").</summary>
    [RequireComponent(typeof(ThemedText))]
    public class EliteLabelView : MonoBehaviour
    {
        private EnemyHealthBars owner;
        private Health health;
        private Transform anchor;
        private float height;
        private RectTransform rect;

        public void Bind(EnemyHealthBars bars, Health target, Transform follow, float offset, string text)
        {
            owner = bars;
            health = target;
            anchor = follow;
            height = offset;
            rect = (RectTransform)transform;
            GetComponent<ThemedText>().Text.text = text;
            health.Died += OnDied;
            LateUpdate();
        }

        private void OnDestroy()
        {
            if (health != null) health.Died -= OnDied;
        }

        private void OnDied()
        {
            Destroy(gameObject);
        }

        private void LateUpdate()
        {
            if (anchor == null)
            {
                Destroy(gameObject);
                return;
            }

            if (UIWorldUtility.WorldToLocal(owner.Rect, anchor.position + Vector3.up * height, out Vector2 local))
            {
                rect.anchoredPosition = local;
            }
        }
    }
}
