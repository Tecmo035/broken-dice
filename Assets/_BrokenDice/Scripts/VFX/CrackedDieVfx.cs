using BrokenDice.Dice;
using UnityEngine;

namespace BrokenDice.VFX
{
    /// <summary>
    /// Yerdeki çatlak zar (CrackedDiePickup) beklerken çevresinde sönük kızıl nabız oynatır;
    /// son saniyede nabız aralığı hızlanır. Tüm efektler VfxPool'dan gelir ve Update içinde ayırma yapılmaz.
    /// </summary>
    public class CrackedDieVfx : MonoBehaviour
    {
        [Header("Referanslar")]
        [SerializeField, Tooltip("Bekleme süresi okunacak çatlak zar bileşeni. Boşsa aynı nesneden alınır.")]
        private CrackedDiePickup pickup;

        [SerializeField, Tooltip("Zar efektlerinin prefab ve yoğunluk ayarlarını tutan kütüphane.")]
        private VfxLibrary vfxLibrary;

        [Header("Kızıl Nabız Ayarları")]
        [SerializeField, Min(0.05f), Tooltip("Normal bekleme süresindeki kızıl nabız aralığı (sn).")]
        private float normalPulseInterval = 0.72f;

        [SerializeField, Min(0.05f), Tooltip("Son saniyede hızlanan kızıl nabız aralığı (sn).")]
        private float urgentPulseInterval = 0.24f;

        [SerializeField, Min(0.1f), Tooltip("Son saniyede nabız efektinin süre çarpanı (daha keskin ve hızlı sönüm).")]
        private float urgentDurationMultiplier = 0.65f;

        [SerializeField, Tooltip("Nabız efektinin zarın konumuna göre dikey kaydırması (zemine yakın yerleşim).")]
        private float pulseVerticalOffset = -0.14f;

        private float pulseTimer;

        private void Awake()
        {
            if (pickup == null) pickup = GetComponent<CrackedDiePickup>();

            if (Application.isPlaying && vfxLibrary != null)
            {
                VfxPool.Instance.PrewarmLibrary(vfxLibrary);
            }
        }

        private void OnEnable()
        {
            pulseTimer = 0f;
        }

        private void Update()
        {
            if (pickup == null || vfxLibrary == null || !Application.isPlaying) return;
            if (!pickup.IsWaitingOnGround) return;

            pulseTimer -= Time.deltaTime;
            if (pulseTimer > 0f) return;

            bool isUrgent = pickup.RemainingTime <= pickup.BlinkTime;
            pulseTimer = isUrgent ? urgentPulseInterval : normalPulseInterval;

            Vector3 pos = transform.position;
            Vector3 pulsePos = new Vector3(pos.x, pos.y + pulseVerticalOffset, pos.z);
            float durationMultiplier = isUrgent ? urgentDurationMultiplier : 1f;
            VfxPool.Instance.Spawn(vfxLibrary, VfxType.CrackedDiePulse, pulsePos, Quaternion.identity, durationMultiplier);
        }
    }
}
