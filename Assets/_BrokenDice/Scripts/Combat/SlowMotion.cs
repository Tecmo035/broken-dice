using UnityEngine;

namespace BrokenDice.Combat
{
    /// <summary>
    /// Kısa ağır çekim (Hades'teki gibi odanın son düşmanı ölünce). Gerçek zamanla sayar.
    /// Kullanım: SlowMotion.Play(0.25f, 0.6f). HitStop ve oyun duraklatma ile çakışmaz.
    /// </summary>
    public class SlowMotion : MonoBehaviour
    {
        private static SlowMotion instance;
        private float endTime;
        private float scale = 1f;

        /// <summary>Şu an geçerli zaman ölçeği (ağır çekim yoksa 1).</summary>
        public static float CurrentScale => instance != null && instance.scale < 1f ? instance.scale : 1f;

        public static void Play(float timeScale, float realDuration)
        {
            if (realDuration <= 0f || BrokenDice.Core.GamePause.IsPaused) return;
            // Erişilebilirlik: ağır çekim hem hafifler hem kısalır
            if (BrokenDice.Core.GameSettings.ReduceSlowMotion)
            {
                timeScale = Mathf.Lerp(timeScale, 1f, 0.6f);
                realDuration *= 0.5f;
            }
            if (instance == null) instance = new GameObject("[SlowMotion]").AddComponent<SlowMotion>();

            instance.scale = Mathf.Clamp(timeScale, 0.05f, 1f);
            instance.endTime = Time.unscaledTime + realDuration;
            if (!HitStop.IsActive) Time.timeScale = instance.scale;
        }

        private void Update()
        {
            if (scale >= 1f) return;

            // Bitişe doğru yumuşakça normale döner
            float left = endTime - Time.unscaledTime;
            if (left <= 0f)
            {
                scale = 1f;
                if (!HitStop.IsActive && !BrokenDice.Core.GamePause.IsPaused) Time.timeScale = 1f;
                return;
            }
            if (!HitStop.IsActive && !BrokenDice.Core.GamePause.IsPaused)
            {
                Time.timeScale = left < 0.2f ? Mathf.Lerp(1f, scale, left / 0.2f) : scale;
            }
        }

        private void OnDestroy()
        {
            if (instance == this)
            {
                instance = null;
                if (scale < 1f && !BrokenDice.Core.GamePause.IsPaused) Time.timeScale = 1f;
            }
        }
    }
}
