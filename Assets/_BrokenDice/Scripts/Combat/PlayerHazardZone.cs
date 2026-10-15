using BrokenDice.Player;
using UnityEngine;

namespace BrokenDice.Combat
{
    /// <summary>
    /// Yerde kalan zehir göleti (Çürük Cadı). Oyuncu içinde yarım saniyeden fazla kalırsa bir zar kaybeder,
    /// sonra kısa süre tekrar vurmaz. Düşmanlara zarar vermez. Görsel: yerde nabız gibi atan yeşil halka.
    /// </summary>
    public class PlayerHazardZone : MonoBehaviour
    {
        private const int Segments = 32;
        private static Material sharedMaterial;

        private float radius;
        private float duration;
        private float age;
        private float insideTime;
        private float cooldown;
        private LineRenderer ring;
        private GameObject source;

        public static void Spawn(Vector3 center, float radius, float duration, GameObject source)
        {
            if (sharedMaterial == null)
            {
                Shader shader = Shader.Find("Sprites/Default");
                if (shader == null) shader = Shader.Find("Universal Render Pipeline/Unlit");
                sharedMaterial = new Material(shader) { name = "Zehir Göleti" };
            }

            GameObject go = new GameObject("[PoisonPool]");
            go.transform.position = new Vector3(center.x, center.y + 0.05f, center.z);
            go.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            PlayerHazardZone zone = go.AddComponent<PlayerHazardZone>();
            zone.radius = radius;
            zone.duration = duration;
            zone.source = source;

            zone.ring = go.AddComponent<LineRenderer>();
            zone.ring.sharedMaterial = sharedMaterial;
            zone.ring.positionCount = Segments;
            zone.ring.loop = true;
            zone.ring.useWorldSpace = true;
            zone.ring.widthMultiplier = 0.22f;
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
            if (cooldown > 0f) cooldown -= Time.deltaTime;

            float life = 1f - Mathf.Clamp01(age / duration);
            Color c = new Color(0.55f, 0.85f, 0.25f, 0.4f + 0.45f * life * (0.7f + 0.3f * Mathf.Sin(Time.time * 6f)));
            ring.startColor = ring.endColor = c;

            PlayerRoot player = PlayerRoot.Instance;
            if (player != null && player.Dice.IsAlive)
            {
                Vector3 d = player.transform.position - transform.position;
                d.y = 0f;
                if (d.magnitude <= radius) insideTime += Time.deltaTime;
                else insideTime = 0f;

                if (insideTime >= 0.5f && cooldown <= 0f)
                {
                    player.Dice.TakeDamage(new DamageInfo(1, player.transform.position + Vector3.up, source != null ? source : gameObject));
                    insideTime = 0f;
                    cooldown = 1f;
                }
            }

            if (age >= duration) Destroy(gameObject);
        }
    }
}
