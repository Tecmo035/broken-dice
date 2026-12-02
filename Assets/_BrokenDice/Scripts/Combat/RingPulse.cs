using UnityEngine;

namespace BrokenDice.Combat
{
    /// <summary>
    /// Yerde genişleyip sönen halka: patlama, zincir ve tuzak efektleri için gri kutu görseli.
    /// Kullanım: RingPulse.Spawn(merkez, yarıçap, renk, süre). Prefab gerekmez.
    /// </summary>
    public class RingPulse : MonoBehaviour
    {
        private const int Segments = 40;
        private static Material sharedMaterial;

        private LineRenderer line;
        private Vector3 center;
        private float radius;
        private float duration;
        private float age;
        private Color color;

        public static void Spawn(Vector3 center, float radius, Color color, float duration = 0.35f, float width = 0.18f)
        {
            if (sharedMaterial == null)
            {
                Shader shader = Shader.Find("Sprites/Default");
                if (shader == null) shader = Shader.Find("Universal Render Pipeline/Unlit");
                sharedMaterial = new Material(shader) { name = "Halka Efekti" };
            }

            GameObject go = new GameObject("[RingPulse]");
            RingPulse pulse = go.AddComponent<RingPulse>();
            pulse.line = go.AddComponent<LineRenderer>();
            pulse.line.sharedMaterial = sharedMaterial;
            pulse.line.positionCount = Segments;
            pulse.line.loop = true;
            pulse.line.useWorldSpace = true;
            pulse.line.widthMultiplier = width;
            pulse.line.alignment = LineAlignment.TransformZ;
            pulse.line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            go.transform.rotation = Quaternion.Euler(90f, 0f, 0f);

            pulse.center = new Vector3(center.x, center.y + 0.08f, center.z);
            pulse.radius = radius;
            pulse.duration = Mathf.Max(0.05f, duration);
            pulse.color = color;
            pulse.Apply(0f);
        }

        private void Update()
        {
            // Sinematik sırasında (oyun durmuşken) gerçek zamanla büyür
            age += BrokenDice.Cinematics.CinematicPlayer.DeltaTime;
            float t = Mathf.Clamp01(age / duration);
            Apply(t);
            if (t >= 1f) Destroy(gameObject);
        }

        private void Apply(float t)
        {
            // Hızlı açılır, yavaş söner
            float r = radius * (0.35f + 0.65f * (1f - (1f - t) * (1f - t)));
            for (int i = 0; i < Segments; i++)
            {
                float a = i / (float)Segments * Mathf.PI * 2f;
                line.SetPosition(i, center + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * r);
            }
            Color c = color;
            c.a *= 1f - t;
            line.startColor = line.endColor = c;
        }
    }
}
