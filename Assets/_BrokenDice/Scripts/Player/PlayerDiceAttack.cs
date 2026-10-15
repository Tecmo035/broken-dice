using BrokenDice.Combat;
using UnityEngine;

namespace BrokenDice.Player
{
    /// <summary>
    /// Zar fırlatma.
    /// - Her basış bir zar atar (basılı tutmak seri atış yapmaz: bas-çek).
    /// - Geri çağırma (sağ tık / Q, kolda LT): havadaki zarlar hızla geri döner (hasar vermez; dönen zar sonuç atmaz).
    /// - Tampon: elde zar yokken basılan atış kaybolmaz, kısa süre içinde zar geri gelirse hemen atılır.
    /// - Kolda nişan yardımının seçtiği hedef zara verilir (zar hafifçe ona kıvrılır).
    /// - Dash sırasında ya da hemen ardından atılan zar "çarpma zarı" olur: değdiği an kesin hasar verir.
    /// </summary>
    [RequireComponent(typeof(PlayerRoot))]
    public class PlayerDiceAttack : MonoBehaviour
    {
        [SerializeField, Tooltip("İki atış arasındaki en kısa süre (çift tıklama koruması).")]
        private float minThrowInterval = 0.1f;

        [Header("Tampon")]
        [SerializeField, Tooltip("Atılamayan basışın kaç saniye hatırlanacağı.")]
        private float inputBuffer = 0.2f;

        private PlayerRoot root;
        private float cooldown;
        private float bufferTimer;

        private void Awake()
        {
            root = GetComponent<PlayerRoot>();
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (cooldown > 0f) cooldown -= dt;
            if (bufferTimer > 0f) bufferTimer -= dt;

            PlayerInputReader input = root.Input;
            if (input.Locked)
            {
                bufferTimer = 0f;
                return;
            }

            Transform homing = input.UsingGamepad ? root.Aim.TargetTransform : null;
            bool dashThrow = root.Motor.InDashThrowWindow;

            // Geri çağırma: havadaki zarlar hızla geri döner
            if (input.RecallPressed && root.Dice.RecallFlying())
            {
                BrokenDice.Core.Haptics.Play(0.2f, 0.35f, 0.08f);
                RingPulse.Spawn(transform.position, 1.6f, new Color(1f, 0.9f, 0.6f, 0.6f), 0.25f, 0.1f);
            }

            if (input.AttackPressed) bufferTimer = inputBuffer;

            if (bufferTimer <= 0f || cooldown > 0f) return;

            if (root.Dice.TryThrow(root.Aim.AimDirection, homing, dashThrow))
            {
                bufferTimer = 0f;
                cooldown = minThrowInterval;
            }
        }
    }
}
