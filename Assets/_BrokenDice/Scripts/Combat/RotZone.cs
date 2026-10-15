using BrokenDice.Enemies;
using UnityEngine;

namespace BrokenDice.Combat
{
    /// <summary>
    /// Çürüme alanı (Çürük Cadı'nın yüzü: Çürüme gücü). Zarın değdiği yerde kısa süre kalır;
    /// içindeki düşmanlar zehirlenir. Oyuncuya zarar vermez. Görsel: yerde yeşil halka.
    /// </summary>
    public class RotZone : MonoBehaviour
    {
        private const int Segments = 32;
        private static Material sharedMaterial;

        private float radius;
        private float duration;
        private float damagePerSecond;
        private float age;
        private float tick;
        private LineRenderer ring;

        public static void Spawn(Vector3 center, float radius, float duration, float damagePerSecond)
        {
            if (sharedMaterial == null)
            {
                Shader shader = Shader.Find("Sprites/Default");
                if (shader == null) shader = Shader.Find("Universal Render Pipeline/Unlit");
                sharedMaterial = new Material(shader) { name = "Çürüme Alanı" };
            }

            GameObject go = new GameObject("[RotZone]");
            go.transform.position = new Vector3(center.x, center.y + 0.06f, center.z);
            go.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            RotZone zone = go.AddComponent<RotZone>();
            zone.radius = radius;
            zone.duration = duration;
            zone.damagePerSecond = damagePerSecond;

            zone.ring = go.AddComponent<LineRenderer>();
            zone.ring.sharedMaterial = sharedMaterial;
            zone.ring.positionCount = Segments;
            zone.ring.loop = true;
            zone.ring.useWorldSpace = true;
            zone.ring.widthMultiplier = 0.12f;
            zone.ring.alignment = LineAlignment.TransformZ;
            zone.ring.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            for (int i = 0; i < Segments; i++)
            {
                float a = i / (float)Segments * Mathf.PI * 2f;
                zone.ring.SetPosition(i, go.transform.position + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * radius);
            }
        }

        private void Update()
        {
            age += Time.deltaTime;
            float life = 1f - Mathf.Clamp01(age / duration);
            Color c = CombatUtility.PoisonColor;
            c.a *= 0.35f + 0.5f * life * (0.75f + 0.25f * Mathf.Sin(Time.time * 8f));
            ring.startColor = ring.endColor = c;

            tick -= Time.deltaTime;
            if (tick <= 0f)
            {
                tick = 0.4f;
                foreach (EnemyController e in EnemyController.Active.ToArray())
                {
                    if (e == null || e.IsDead) continue;
                    Vector3 d = e.transform.position - transform.position;
                    d.y = 0f;
                    if (d.magnitude <= radius) EnemyStatusEffects.Poison(e, damagePerSecond, 1.2f);
                }
            }

            if (age >= duration) Destroy(gameObject);
        }
    }
}
