using BrokenDice.Combat;
using BrokenDice.Dice;
using UnityEngine;

namespace BrokenDice.Player
{
    /// <summary>
    /// Oyuncunun bileşenlerini bir araya getiren kök. Diğer sistemler oyuncuya buradan ulaşır.
    /// Oyuncunun canı DiceHand'dir (zar = can).
    /// </summary>
    [RequireComponent(typeof(PlayerMotor), typeof(PlayerAim), typeof(DiceHand))]
    public class PlayerRoot : MonoBehaviour
    {
        [SerializeField, Tooltip("Zarın elden çıktığı nokta (göğüs hizası). Boşsa oyuncunun 1.3 birim üstü kullanılır.")]
        private Transform throwPoint;

        /// <summary>Sahnedeki oyuncu.</summary>
        public static PlayerRoot Instance { get; private set; }

        public PlayerInputReader Input { get; private set; }
        public PlayerMotor Motor { get; private set; }
        public PlayerAim Aim { get; private set; }
        public DiceHand Dice { get; private set; }
        public CombatModifiers Modifiers { get; private set; }
        public PlayerRage Rage { get; private set; }

        /// <summary>Zarın fırlatıldığı ve geri döndüğü nokta.</summary>
        public Vector3 ThrowOrigin => throwPoint != null ? throwPoint.position : transform.position + Vector3.up * 1.3f;

        private void Awake()
        {
            Instance = this;

            Input = GetComponent<PlayerInputReader>();
            Motor = GetComponent<PlayerMotor>();
            Aim = GetComponent<PlayerAim>();
            Dice = GetComponent<DiceHand>();
            Modifiers = GetComponent<CombatModifiers>();

            // Kaçınma hamlesi sırasında hasar alınmaz
            Dice.ExtraInvulnerability = () => Motor.IsDashing;

            // Öfke (ulti) prefaba eklenmemişse çalışma anında eklenir
            Rage = GetComponent<PlayerRage>();
            if (Rage == null) Rage = gameObject.AddComponent<PlayerRage>();
            Dice.Died += HandleDeath;
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
            if (Dice != null) Dice.Died -= HandleDeath;
        }

        private void HandleDeath()
        {
            // Girdi kilitlenir; ölüm ekranı (DeathScreen) yeniden başlatmayı yönetir
            Input.Locked = true;
        }
    }
}
