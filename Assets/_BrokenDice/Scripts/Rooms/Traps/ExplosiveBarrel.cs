using BrokenDice.Combat;
using BrokenDice.Enemies;
using UnityEngine;

namespace BrokenDice.Rooms
{
    /// <summary>
    /// Patlayan fıçı: zar ya da başka bir patlama değince fitili yanar, kısa süre sonra patlar.
    /// Patlama çevresindeki düşmanlara ağır hasar verir; oyuncu da yakınındaysa bir zar kaybeder.
    /// Fitil yanarken yerde patlama alanı görünür, oyuncunun uzaklaşma zamanı olur. Fıçılar zincirleme patlar.
    /// </summary>
    public class ExplosiveBarrel : MonoBehaviour, IDamageable
    {
        [SerializeField] private float radius = 4.2f;
        [SerializeField, Tooltip("Düşmanlara verilen hasar.")] private int enemyDamage = 45;
        [SerializeField, Tooltip("Fitil süresi.")] private float fuseTime = 0.6f;
        [SerializeField] private Renderer body;
        [SerializeField] private Color fuseColor = new Color(1f, 0.4f, 0.1f);

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");

        private bool lit;
        private bool exploded;
        private float timer;
        private Telegraph telegraph;
        private MaterialPropertyBlock block;
        private Vector3 baseScale;

        public bool IsAlive => !lit && !exploded;

        private void Awake()
        {
            block = new MaterialPropertyBlock();
            baseScale = transform.localScale;
        }

        public bool TakeDamage(DamageInfo info)
        {
            if (!IsAlive) return false;
            lit = true;
            timer = fuseTime;
            telegraph = Telegraph.Circle(transform.position, radius, fuseTime);
            return true;
        }

        private void Update()
        {
            if (!lit || exploded) return;

            timer -= Time.deltaTime;
            float p = 1f - Mathf.Clamp01(timer / fuseTime);
            transform.localScale = baseScale * (1f + 0.15f * p + 0.05f * Mathf.Sin(Time.time * 40f));
            if (body != null)
            {
                body.GetPropertyBlock(block);
                block.SetColor(BaseColorId, Color.Lerp(Color.white, fuseColor, p));
                block.SetColor(EmissionId, fuseColor * p * 2f);
                body.SetPropertyBlock(block);
            }

            if (timer <= 0f) Explode();
        }

        private void Explode()
        {
            exploded = true;
            if (telegraph != null) telegraph.Finish();
            foreach (Collider c in GetComponentsInChildren<Collider>()) c.enabled = false;
            CombatUtility.Explode(transform.position, radius, enemyDamage, gameObject, true, this, 0.45f);
            Destroy(gameObject);
        }
    }
}
