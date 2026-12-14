using UnityEngine;

namespace BrokenDice.Sanctuary
{
    /// <summary>
    /// Işığa canlılık verir: yumuşak nabız (kutsal zar) ya da alev titremesi (fener, mum).
    /// Yoğunluk taban değerin çevresinde sinüs + Perlin gürültüsüyle oynar.
    /// </summary>
    [RequireComponent(typeof(Light))]
    public class LightFlicker : MonoBehaviour
    {
        [SerializeField, Tooltip("Taban yoğunluk. 0 ise başlangıçtaki ışık yoğunluğu kullanılır.")] private float baseIntensity = 0f;
        [SerializeField, Tooltip("Sinüs nabzının genliği (taban yoğunluğun oranı).")] private float pulseAmount = 0.15f;
        [SerializeField, Tooltip("Nabız hızı (devir/sn).")] private float pulseSpeed = 0.5f;
        [SerializeField, Tooltip("Alev titremesi genliği (taban yoğunluğun oranı). 0 = titreme yok.")] private float flickerAmount = 0f;
        [SerializeField, Tooltip("Titreme hızı.")] private float flickerSpeed = 8f;

        private Light target;
        private float seed;

        private void Awake()
        {
            target = GetComponent<Light>();
            if (baseIntensity <= 0f) baseIntensity = target.intensity;
            // Yan yana fenerler aynı anda titremesin
            seed = Random.value * 100f;
        }

        private void Update()
        {
            float t = Time.time;
            float pulse = Mathf.Sin((t + seed) * pulseSpeed * Mathf.PI * 2f) * pulseAmount;
            float flicker = flickerAmount > 0f ? (Mathf.PerlinNoise(seed, t * flickerSpeed) - 0.5f) * 2f * flickerAmount : 0f;
            target.intensity = Mathf.Max(0f, baseIntensity * (1f + pulse + flicker));
        }
    }
}
