using UnityEngine;

namespace BrokenDice.Combat
{
    /// <summary>
    /// Vuruş anında oyunu çok kısa süre dondurarak darbe hissi verir.
    /// Kullanım: HitStop.Play(0.05f). Sahneye eklemeye gerek yok, ilk çağrıda kendini oluşturur.
    /// </summary>
    public class HitStop : MonoBehaviour
    {
        private static HitStop instance;

        /// <summary>Şu an donma sürüyor mu?</summary>
        public static bool IsActive => instance != null && instance.active;
        private float endTime;
        private bool active;

        /// <summary>Oyunu verilen süre (gerçek zaman, saniye) boyunca dondurur. Üst üste gelirse uzun olan geçerli.</summary>
        public static void Play(float duration)
        {
            // Erişilebilirlik: vuruş donması kısalır
            if (BrokenDice.Core.GameSettings.ReduceSlowMotion) duration *= 0.35f;
            if (duration <= 0f || BrokenDice.Core.GamePause.IsPaused) return;

            if (instance == null)
            {
                GameObject go = new GameObject("[HitStop]");
                instance = go.AddComponent<HitStop>();
            }

            instance.endTime = Mathf.Max(instance.endTime, Time.unscaledTime + duration);

            // Oyun zaten duraklatılmışsa (menü) dokunma
            if (!instance.active && Time.timeScale > 0f)
            {
                instance.active = true;
                Time.timeScale = 0f;
            }
        }

        private void Update()
        {
            if (active && Time.unscaledTime >= endTime)
            {
                active = false;
                Time.timeScale = BrokenDice.Core.GamePause.IsPaused ? 0f : SlowMotion.CurrentScale;
            }
        }

        private void OnDestroy()
        {
            if (active) Time.timeScale = 1f;
            if (instance == this) instance = null;
        }
    }
}
