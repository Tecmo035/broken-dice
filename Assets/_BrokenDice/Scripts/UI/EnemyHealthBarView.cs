using BrokenDice.Combat;
using UnityEngine;

namespace BrokenDice.UI
{
    /// <summary>
    /// Tek bir düşmanın can barı. Hasar alınca dolu kısım hemen, iz (trail) kısmı gecikmeli azalır.
    /// </summary>
    [RequireComponent(typeof(CanvasGroup))]
    public class EnemyHealthBarView : MonoBehaviour
    {
        [SerializeField, Tooltip("Dolu kısım (sağ anchor ile küçülür).")] private RectTransform fill;
        [SerializeField, Tooltip("Gecikmeli azalan iz.")] private RectTransform trail;
        [SerializeField] private float trailDelay = 0.3f;
        [SerializeField] private float trailSpeed = 1.5f;
        [SerializeField, Tooltip("Can doluyken bar gizlensin mi?")] private bool hideWhenFull = true;

        private EnemyHealthBars owner;
        private Health health;
        private Transform anchor;
        private float height;
        private float ratio = 1f;
        private float trailRatio = 1f;
        private float delayTimer;
        private CanvasGroup group;
        private RectTransform rect;

        /// <summary>Can barının takip ettiği hedef transform.</summary>
        public Transform Anchor => anchor;

        /// <summary>Can barının dünya uzayındaki konumu.</summary>
        public Vector3 WorldPosition => anchor != null ? anchor.position + Vector3.up * height : Vector3.zero;

        /// <summary>Can barı şu an (veya bu karedeki hasar sonrası) görünür durumda mı?</summary>
        public bool IsVisible
        {
            get
            {
                if (!isActiveAndEnabled || anchor == null || owner == null) return false;
                if (hideWhenFull && ratio >= 1f && trailRatio >= 1f) return false;
                return UIWorldUtility.WorldToLocal(owner.Rect, WorldPosition, out _);
            }
        }

        public void Bind(EnemyHealthBars bars, Health target, Transform follow, float offset)
        {
            owner = bars;
            health = target;
            anchor = follow;
            height = offset;
            group = GetComponent<CanvasGroup>();
            rect = (RectTransform)transform;

            ratio = trailRatio = health.Max > 0 ? (float)health.Current / health.Max : 1f;
            health.Changed += OnChanged;
            health.Died += OnDied;
            LateUpdate();
        }

        private void OnDestroy()
        {
            if (owner != null) owner.Unregister(anchor, this);
            if (health != null)
            {
                health.Changed -= OnChanged;
                health.Died -= OnDied;
            }
        }

        private void OnChanged(int current, int max)
        {
            ratio = max > 0 ? (float)current / max : 0f;
            delayTimer = trailDelay;
        }

        private void OnDied()
        {
            ratio = 0f;
            Destroy(gameObject, 0.35f);
        }

        private void LateUpdate()
        {
            if (anchor == null)
            {
                Destroy(gameObject);
                return;
            }

            float dt = Time.unscaledDeltaTime;
            if (delayTimer > 0f) delayTimer -= dt;
            else trailRatio = Mathf.MoveTowards(trailRatio, ratio, trailSpeed * dt);

            UIWorldUtility.SetFill(fill, ratio);
            UIWorldUtility.SetFill(trail, trailRatio);

            bool visible = UIWorldUtility.WorldToLocal(owner.Rect, anchor.position + Vector3.up * height, out Vector2 local);
            if (visible) rect.anchoredPosition = local;

            group.alpha = visible && !(hideWhenFull && ratio >= 1f && trailRatio >= 1f) ? 1f : 0f;
        }
    }
}
