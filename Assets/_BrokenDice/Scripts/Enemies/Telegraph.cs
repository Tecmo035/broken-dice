using UnityEngine;

namespace BrokenDice.Enemies
{
    /// <summary>
    /// Yerdeki saldırı uyarısı (çember ya da çizgi). İç kısım uyarı süresi boyunca dolar; dolduğu an saldırı gelir.
    /// Görünüşü Prefabs/FX altındaki Telegraph prefablarından değiştirilebilir.
    /// </summary>
    public class Telegraph : MonoBehaviour
    {
        public enum Shape { Circle, Line }

        [SerializeField] private Shape shape = Shape.Circle;
        [SerializeField, Tooltip("Dolan iç kısım.")] private Transform fill;
        [SerializeField, Tooltip("Zeminden yükseklik (z-fighting önlemek için).")] private float groundOffset = 0.03f;

        private float duration = 1f;
        private float age;
        private float length = 1f;
        private float fillThickness = 1f;

        /// <summary>Çember uyarısı oluşturur. Uyarı prefabı yoksa null döner (oyun yine çalışır).</summary>
        public static Telegraph Circle(Vector3 center, float radius, float duration)
        {
            CombatAssets assets = CombatAssets.Instance;
            if (assets == null || assets.telegraphCircle == null) return null;

            Telegraph t = Instantiate(assets.telegraphCircle);
            BrokenDice.Audio.SoundManager.Play(BrokenDice.Audio.SoundId.DusmanUyari, center);
            t.duration = Mathf.Max(0.01f, duration);
            t.SetCircle(center, radius);
            return t;
        }

        /// <summary>Çizgi uyarısı oluşturur.</summary>
        public static Telegraph Line(Vector3 origin, Vector3 direction, float length, float width, float duration)
        {
            CombatAssets assets = CombatAssets.Instance;
            if (assets == null || assets.telegraphLine == null) return null;

            Telegraph t = Instantiate(assets.telegraphLine);
            BrokenDice.Audio.SoundManager.Play(BrokenDice.Audio.SoundId.DusmanUyari, origin);
            t.duration = Mathf.Max(0.01f, duration);
            t.length = length;
            t.transform.localScale = new Vector3(width, 1f, length);
            t.SetLine(origin, direction);
            return t;
        }

        private void Awake()
        {
            if (fill != null) fillThickness = fill.localScale.y;
            ApplyFill(0f);
            if (BrokenDice.Core.GameSettings.HighContrastTelegraphs) ApplyHighContrast();
        }

        /// <summary>
        /// Erişilebilirlik: uyarı rengi zeminden kolay ayrılan parlak sarıya döner (şeffaflık korunur, en az %55).
        /// Malzeme kopyalanmaz; renk MaterialPropertyBlock ile verilir.
        /// </summary>
        private void ApplyHighContrast()
        {
            MaterialPropertyBlock block = new MaterialPropertyBlock();
            foreach (Renderer r in GetComponentsInChildren<Renderer>(true))
            {
                Material m = r.sharedMaterial;
                if (m == null) continue;
                string prop = m.HasProperty("_BaseColor") ? "_BaseColor" : m.HasProperty("_Color") ? "_Color" : null;
                if (prop == null) continue;
                float alpha = Mathf.Max(m.GetColor(prop).a, 0.55f);
                r.GetPropertyBlock(block);
                block.SetColor(prop, new Color(1f, 0.9f, 0f, alpha));
                r.SetPropertyBlock(block);
            }
        }

        public void SetCircle(Vector3 center, float radius)
        {
            transform.position = new Vector3(center.x, groundOffset, center.z);
            transform.localScale = new Vector3(radius * 2f, 1f, radius * 2f);
        }

        public void SetLine(Vector3 origin, Vector3 direction)
        {
            direction.y = 0f;
            if (direction.sqrMagnitude < 0.0001f) return;
            direction.Normalize();

            Vector3 start = new Vector3(origin.x, groundOffset, origin.z);
            transform.position = start + direction * (length * 0.5f);
            transform.rotation = Quaternion.LookRotation(direction, Vector3.up);
        }

        private void Update()
        {
            age += Time.deltaTime;
            ApplyFill(Mathf.Clamp01(age / duration));
        }

        private void ApplyFill(float p)
        {
            if (fill == null) return;

            if (shape == Shape.Circle)
            {
                fill.localScale = new Vector3(p, fillThickness, p);
            }
            else
            {
                // Çizgi başlangıçtan ileri doğru dolar
                fill.localScale = new Vector3(1f, fillThickness, p);
                fill.localPosition = new Vector3(0f, fill.localPosition.y, -0.5f + p * 0.5f);
            }
        }

        /// <summary>Saldırı geldi: uyarıyı kaldırır.</summary>
        public void Finish()
        {
            Destroy(gameObject);
        }
    }
}
