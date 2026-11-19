#if UNITY_EDITOR || DEVELOPMENT_BUILD
using BrokenDice.Combat;
using BrokenDice.Core;
using UnityEngine;

namespace BrokenDice.DevTools
{
    /// <summary>
    /// ZAMAN sekmesinde seçilen oyun hızını (veya panel duraklatmasını) uygular.
    /// GamePause, HitStop ve SlowMotion bitince Time.timeScale değerini 1'e çektiği için,
    /// o sınıflara dokunmadan her karenin sonunda (yüksek yürütme sırası + LateUpdate) seçili hızı yeniden uygular.
    ///
    /// Oyun kendi duraklatmasını, hitstop'u veya ağır çekimi uygularken bu adım atlanır;
    /// 1x seçiliyken (ve panel duraklatması kapalıyken) Time.timeScale değerine hiç dokunulmaz.
    /// </summary>
    [DefaultExecutionOrder(1000)]
    public class DevTimeScale : MonoBehaviour
    {
        private const float NormalScale = 1f;
        private const float ScaleEpsilon = 0.001f;

        private bool overriding;

        /// <summary>Oyunun kendi zaman kontrolü (GamePause, HitStop veya SlowMotion) şu an etkin mi?</summary>
        public static bool IsGameOverriding =>
            GamePause.IsPaused || HitStop.IsActive || SlowMotion.CurrentScale < 1f;

        private void LateUpdate()
        {
            // Oyun kendi zaman ölçeğini yönetiyorken (duraklatma, hitstop, ağır çekim) araya girme
            if (IsGameOverriding) return;

            bool wantOverride = DevSession.TimePaused || Mathf.Abs(DevSession.TimeScale - NormalScale) > ScaleEpsilon;
            if (!wantOverride)
            {
                // Panel daha önce hız/duraklatma uyguladıysa 1x'e dönüşte bir kez normale çek, sonra hiç dokunma
                if (overriding)
                {
                    if (!Mathf.Approximately(Time.timeScale, NormalScale)) Time.timeScale = NormalScale;
                    overriding = false;
                }
                return;
            }

            float target = DevSession.TimePaused ? 0f : DevSession.TimeScale;
            if (!Mathf.Approximately(Time.timeScale, target)) Time.timeScale = target;
            overriding = true;
        }

        private void OnDestroy()
        {
            if (overriding && !IsGameOverriding) Time.timeScale = NormalScale;
            overriding = false;
        }
    }
}
#endif
