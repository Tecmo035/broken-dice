using TMPro;
using UnityEngine;

namespace BrokenDice.UI
{
    /// <summary>Tek bir uçan sayı. Dünya noktasını takip eder, yükselir ve kaybolur.</summary>
    [RequireComponent(typeof(ThemedText))]
    public class DamageNumberView : MonoBehaviour
    {
        [SerializeField] private float lifetime = 0.8f;
        [SerializeField, Tooltip("Çıkış anındaki büyüme.")] private float popScale = 1.6f;
        [SerializeField] private float popTime = 0.12f;
        [SerializeField, Tooltip("Sönmeye başladığı an (0-1).")] private float fadeStart = 0.6f;

        private ThemedText themed;
        private RectTransform rect;
        private DamageNumbers owner;
        private Vector3 worldPosition;
        private float age;
        private float baseScale;
        private float rise;
        private float jitter;

        public void Play(DamageNumbers numbers, Vector3 world, string text, UITextKey key, float scale, float risePixels)
        {
            if (themed == null) themed = GetComponent<ThemedText>();
            if (rect == null) rect = (RectTransform)transform;

            owner = numbers;
            worldPosition = world;
            baseScale = scale;
            rise = risePixels;
            jitter = Random.Range(-18f, 18f);
            age = 0f;

            themed.Key = key;
            themed.Apply();
            themed.Text.text = text;
            themed.Text.alpha = 1f;

            gameObject.SetActive(true);
            transform.SetAsLastSibling();
            Refresh();
        }

        private void Update()
        {
            // Hit-stop sırasında da akıcı kalsın diye gerçek zaman kullanılır
            age += Time.unscaledDeltaTime;
            if (age >= lifetime)
            {
                owner.Release(this);
                return;
            }
            Refresh();
        }

        private void Refresh()
        {
            float t = age / lifetime;

            if (UIWorldUtility.WorldToLocal(owner.Rect, worldPosition, out Vector2 local))
            {
                float eased = 1f - (1f - t) * (1f - t);
                rect.anchoredPosition = local + new Vector2(jitter, rise * eased);
            }

            float pop = age < popTime ? Mathf.Lerp(popScale, 1f, age / popTime) : 1f;
            rect.localScale = Vector3.one * (baseScale * pop);

            themed.Text.alpha = t < fadeStart ? 1f : 1f - (t - fadeStart) / (1f - fadeStart);
        }
    }
}
