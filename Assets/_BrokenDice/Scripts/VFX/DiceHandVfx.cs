using BrokenDice.Dice;
using UnityEngine;

namespace BrokenDice.VFX
{
    /// <summary>
    /// Oyuncu üzerindeki DiceHand olaylarını dinleyerek zar çatlaması, çatlak zarın toplanması
    /// ve süresinin dolup kaybolması efektlerini VfxPool üzerinden oynatır.
    /// Tamamen olay tabanlıdır; Update kullanmaz ve çalışma zamanında ayırma yapmaz.
    /// </summary>
    public class DiceHandVfx : MonoBehaviour
    {
        [Header("Referanslar")]
        [SerializeField, Tooltip("Olayları dinlenecek DiceHand bileşeni. Boşsa aynı nesneden alınır.")]
        private DiceHand diceHand;

        [SerializeField, Tooltip("Zar efektlerinin prefab ve yoğunluk ayarlarını tutan kütüphane.")]
        private VfxLibrary vfxLibrary;

        private bool subscribed;

        private void Awake()
        {
            if (diceHand == null) diceHand = GetComponent<DiceHand>();
            SubscribeEvents();

            if (Application.isPlaying && vfxLibrary != null)
            {
                VfxPool.Instance.PrewarmLibrary(vfxLibrary);
            }
        }

        private void OnDestroy()
        {
            UnsubscribeEvents();
        }

        private void SubscribeEvents()
        {
            if (subscribed || diceHand == null) return;
            subscribed = true;

            diceHand.DieCracked += OnDieCracked;
            diceHand.PickupRestored += OnPickupRestored;
            diceHand.CrackedPickupExpired += OnPickupExpired;
        }

        private void UnsubscribeEvents()
        {
            if (!subscribed || diceHand == null) return;
            subscribed = false;

            diceHand.DieCracked -= OnDieCracked;
            diceHand.PickupRestored -= OnPickupRestored;
            diceHand.CrackedPickupExpired -= OnPickupExpired;
        }

        private void OnDieCracked(Vector3 position)
        {
            SpawnEffect(VfxType.DieCracked, position);
        }

        private void OnPickupRestored(Vector3 position)
        {
            SpawnEffect(VfxType.CrackedPickupRestored, position);
        }

        private void OnPickupExpired(Vector3 position)
        {
            SpawnEffect(VfxType.CrackedPickupExpired, position);
        }

        private void SpawnEffect(VfxType type, Vector3 position)
        {
            if (vfxLibrary == null || !Application.isPlaying) return;
            VfxPool.Instance.Spawn(vfxLibrary, type, position, Quaternion.identity);
        }
    }
}
