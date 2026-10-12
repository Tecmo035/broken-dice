using UnityEngine;

namespace BrokenDice.Player
{
    /// <summary>
    /// Sol tık = bir zar fırlat. Elde zar olduğu sürece her tıklama yeni bir zar gönderir.
    /// </summary>
    [RequireComponent(typeof(PlayerRoot))]
    public class PlayerDiceAttack : MonoBehaviour
    {
        [SerializeField, Tooltip("İki atış arasındaki en kısa süre (çift tıklama koruması).")]
        private float minThrowInterval = 0.1f;

        private PlayerRoot root;
        private float cooldown;

        private void Awake()
        {
            root = GetComponent<PlayerRoot>();
        }

        private void Update()
        {
            if (cooldown > 0f) cooldown -= Time.deltaTime;
            if (root.Input.Locked || cooldown > 0f || !root.Input.AttackPressed) return;

            if (root.Dice.TryThrow(root.Aim.AimDirection))
            {
                cooldown = minThrowInterval;
            }
        }
    }
}
