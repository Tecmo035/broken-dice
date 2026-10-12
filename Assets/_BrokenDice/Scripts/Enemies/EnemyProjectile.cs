using BrokenDice.Combat;
using BrokenDice.Player;
using UnityEngine;

namespace BrokenDice.Enemies
{
    /// <summary>Düşman mermisi: düz gider, oyuncuya değerse bir zar çatlatır, duvara değerse yok olur. Düşmanlardan geçer.</summary>
    public class EnemyProjectile : MonoBehaviour
    {
        [SerializeField] private float radius = 0.3f;
        [SerializeField] private float lifetime = 4f;
        [SerializeField, Tooltip("Dönen görsel (isteğe bağlı).")] private Transform visual;

        private static readonly RaycastHit[] Hits = new RaycastHit[8];

        private Vector3 direction;
        private float speed;
        private int damage;
        private GameObject source;
        private float age;

        public void Launch(Vector3 dir, float projectileSpeed, int projectileDamage, GameObject owner)
        {
            direction = dir.normalized;
            speed = projectileSpeed;
            damage = projectileDamage;
            source = owner;
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            age += dt;
            if (age >= lifetime) { Destroy(gameObject); return; }

            if (visual != null) visual.Rotate(0f, 0f, 720f * dt, Space.Self);

            float step = speed * dt;
            int count = Physics.SphereCastNonAlloc(transform.position, radius, direction, Hits, step, ~0, QueryTriggerInteraction.Ignore);

            float best = float.MaxValue;
            Collider bestCollider = null;
            for (int i = 0; i < count; i++)
            {
                Collider c = Hits[i].collider;
                if (c == null || c.GetComponentInParent<EnemyController>() != null) continue; // düşmanlardan geçer
                if (Hits[i].distance < best) { best = Hits[i].distance; bestCollider = c; }
            }

            if (bestCollider != null)
            {
                PlayerRoot player = bestCollider.GetComponentInParent<PlayerRoot>();
                if (player != null)
                {
                    player.Dice.TakeDamage(new DamageInfo(damage, transform.position, source != null ? source : gameObject));
                }
                Destroy(gameObject);
                return;
            }

            transform.position += direction * step;
        }
    }
}
