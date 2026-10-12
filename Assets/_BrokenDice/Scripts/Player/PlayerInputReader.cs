using UnityEngine;
using UnityEngine.InputSystem;

namespace BrokenDice.Player
{
    /// <summary>
    /// Oyuncu girdilerini tek yerden okur. Diğer oyuncu bileşenleri girdiyi doğrudan değil, buradan alır.
    /// Projenin genel Input Actions dosyasını (InputSystem_Actions) kullanır; bulunamazsa klavye ve fareye düşer.
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public class PlayerInputReader : MonoBehaviour
    {
        /// <summary>Hareket girdisi (WASD / ok tuşları / sol analog).</summary>
        public Vector2 Move { get; private set; }

        /// <summary>Fare imlecinin ekran konumu.</summary>
        public Vector2 PointerPosition { get; private set; }

        /// <summary>Saldırı tuşuna bu karede basıldı mı? (sol tık)</summary>
        public bool AttackPressed { get; private set; }

        /// <summary>Saldırı tuşu basılı tutuluyor mu?</summary>
        public bool AttackHeld { get; private set; }

        /// <summary>Kaçınma tuşuna bu karede basıldı mı? (Space)</summary>
        public bool DashPressed { get; private set; }

        /// <summary>Etkileşim tuşuna bu karede basıldı mı? (E)</summary>
        public bool InteractPressed { get; private set; }

        /// <summary>Menü açıkken ya da ölünce girdiyi kilitlemek için.</summary>
        public bool Locked { get; set; }

        private InputAction moveAction;
        private InputAction attackAction;
        private InputAction dashAction;

        private void OnEnable()
        {
            // Unity 6 projelerinde Project Settings > Input System Package altındaki genel aksiyon dosyası
            InputActionAsset actions = InputSystem.actions;
            if (actions == null) return;

            moveAction = actions.FindAction("Player/Move");
            attackAction = actions.FindAction("Player/Attack");
            dashAction = actions.FindAction("Player/Jump"); // Space tuşu kaçınma hamlesi olarak kullanılıyor
            actions.FindActionMap("Player")?.Enable();
        }

        private void Update()
        {
            Mouse mouse = Mouse.current;
            Keyboard keyboard = Keyboard.current;

            if (mouse != null)
            {
                PointerPosition = mouse.position.ReadValue();
            }

            if (Locked)
            {
                Move = Vector2.zero;
                AttackPressed = AttackHeld = DashPressed = InteractPressed = false;
                return;
            }

            Move = moveAction != null ? moveAction.ReadValue<Vector2>() : ReadKeyboardMove(keyboard);
            Move = Vector2.ClampMagnitude(Move, 1f);

            AttackPressed = attackAction != null
                ? attackAction.WasPressedThisFrame()
                : mouse != null && mouse.leftButton.wasPressedThisFrame;

            AttackHeld = attackAction != null
                ? attackAction.IsPressed()
                : mouse != null && mouse.leftButton.isPressed;

            DashPressed = dashAction != null
                ? dashAction.WasPressedThisFrame()
                : keyboard != null && keyboard.spaceKey.wasPressedThisFrame;

            // Şablondaki Interact aksiyonu "basılı tut" etkileşimli olabildiği için E tuşu doğrudan okunuyor
            InteractPressed = keyboard != null && keyboard.eKey.wasPressedThisFrame;
        }

        /// <summary>Aksiyon dosyası yoksa klavyeden hareket okur.</summary>
        private static Vector2 ReadKeyboardMove(Keyboard keyboard)
        {
            if (keyboard == null) return Vector2.zero;

            float x = 0f, y = 0f;
            if (keyboard.aKey.isPressed || keyboard.leftArrowKey.isPressed) x -= 1f;
            if (keyboard.dKey.isPressed || keyboard.rightArrowKey.isPressed) x += 1f;
            if (keyboard.sKey.isPressed || keyboard.downArrowKey.isPressed) y -= 1f;
            if (keyboard.wKey.isPressed || keyboard.upArrowKey.isPressed) y += 1f;
            return new Vector2(x, y);
        }
    }
}
