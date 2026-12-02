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

        /// <summary>Geri çağırma tuşuna bu karede basıldı mı? (sağ tık / Q, kolda LT)</summary>
        public bool RecallPressed { get; private set; }

        /// <summary>Etkileşim tuşuna bu karede basıldı mı? (E)</summary>
        public bool InteractPressed { get; private set; }

        /// <summary>Öfke (ulti) tuşuna bu karede basıldı mı? (F, kolda Y ya da sağ çubuğa basma)</summary>
        public bool UltPressed { get; private set; }

        /// <summary>Sağ çubuk nişanı (kol). Kullanılmıyorsa sıfır.</summary>
        public Vector2 AimStick { get; private set; }

        /// <summary>Oyuncu en son kolu mu kullandı?</summary>
        public bool UsingGamepad => BrokenDice.Core.InputDevice.UsingGamepad;

        /// <summary>Menü açıkken ya da ölünce girdiyi kilitlemek için.</summary>
        public bool Locked { get; set; }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        /// <summary>Geliştirici paneli açıkken: atış, geri çağırma ve nişan girdisi alınmaz (imleç konumu donar).</summary>
        public bool DevBlockCombat { get; set; }

        /// <summary>Geliştirici paneli kolla geziliyorken: hareket, kaçınma ve etkileşim de alınmaz.</summary>
        public bool DevBlockAll { get; set; }
#endif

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

            bool pointerFrozen = false;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            // Panelin üstünde gezinen fare karakteri döndürmesin
            pointerFrozen = DevBlockCombat || DevBlockAll;
#endif
            if (mouse != null && !pointerFrozen)
            {
                PointerPosition = mouse.position.ReadValue();
            }

            if (Locked)
            {
                Move = Vector2.zero;
                AimStick = Vector2.zero;
                AttackPressed = AttackHeld = DashPressed = InteractPressed = RecallPressed = UltPressed = false;
                return;
            }

            Move = moveAction != null ? moveAction.ReadValue<Vector2>() : ReadKeyboardMove(keyboard);
            Move = Vector2.ClampMagnitude(Move, 1f);

            // Şablondaki Attack aksiyonu kolda X'e de bağlı; X etkileşim tuşu olduğu için koldan gelen basış yok sayılır
            // (kolun atış tuşları aşağıda ayrıca okunur)
            bool fromPad = attackAction != null && attackAction.activeControl != null && attackAction.activeControl.device is Gamepad;
            AttackPressed = attackAction != null
                ? attackAction.WasPressedThisFrame() && !fromPad
                : mouse != null && mouse.leftButton.wasPressedThisFrame;

            AttackHeld = attackAction != null
                ? attackAction.IsPressed() && !fromPad
                : mouse != null && mouse.leftButton.isPressed;

            DashPressed = dashAction != null
                ? dashAction.WasPressedThisFrame()
                : keyboard != null && keyboard.spaceKey.wasPressedThisFrame;

            // Geri çağırma: sağ tık ya da Q
            RecallPressed = (mouse != null && mouse.rightButton.wasPressedThisFrame) || (keyboard != null && keyboard.qKey.wasPressedThisFrame);

            // Şablondaki Interact aksiyonu "basılı tut" etkileşimli olabildiği için E tuşu doğrudan okunuyor
            InteractPressed = keyboard != null && keyboard.eKey.wasPressedThisFrame;

            // Öfke (ulti): F
            UltPressed = keyboard != null && keyboard.fKey.wasPressedThisFrame;

            // Oyun kolu: aksiyon dosyasından bağımsız, tam düzen burada garanti edilir
            //   Sol çubuk hareket · Sağ çubuk nişan · RT/RB zar at · LT geri çağır · A/LB kaçınma · X etkileşim · Y/R3 öfke
            Gamepad pad = Gamepad.current;
            if (pad != null)
            {
                Vector2 stick = BrokenDice.Core.InputDevice.ReadStick(pad.leftStick);
                if (stick.sqrMagnitude > Move.sqrMagnitude) Move = stick;
                AimStick = BrokenDice.Core.InputDevice.ReadStick(pad.rightStick);

                AttackPressed |= pad.rightTrigger.wasPressedThisFrame || pad.rightShoulder.wasPressedThisFrame;
                AttackHeld |= pad.rightTrigger.isPressed || pad.rightShoulder.isPressed;
                DashPressed |= pad.buttonSouth.wasPressedThisFrame || pad.leftShoulder.wasPressedThisFrame;
                RecallPressed |= pad.leftTrigger.wasPressedThisFrame;
                InteractPressed |= pad.buttonWest.wasPressedThisFrame;
                UltPressed |= pad.buttonNorth.wasPressedThisFrame || pad.rightStickButton.wasPressedThisFrame;
            }
            else
            {
                AimStick = Vector2.zero;
            }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
            // Geliştirici paneli girdiyi kullanıyor
            if (DevBlockCombat || DevBlockAll)
            {
                AttackPressed = AttackHeld = RecallPressed = UltPressed = false;
                AimStick = Vector2.zero;
            }
            if (DevBlockAll)
            {
                Move = Vector2.zero;
                DashPressed = InteractPressed = false;
            }
            else if (DevBlockCombat)
            {
                // Ok tuşları paneli gezer: hareket sadece W/A/S/D'den okunur (aksiyon dosyası okları da içerebilir)
                Move = ReadWasdMove(keyboard);
            }
#endif
        }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        /// <summary>Sadece W/A/S/D ile hareket (geliştirici paneli açıkken).</summary>
        private static Vector2 ReadWasdMove(Keyboard keyboard)
        {
            if (keyboard == null) return Vector2.zero;
            float x = 0f, y = 0f;
            if (keyboard.aKey.isPressed) x -= 1f;
            if (keyboard.dKey.isPressed) x += 1f;
            if (keyboard.sKey.isPressed) y -= 1f;
            if (keyboard.wKey.isPressed) y += 1f;
            return Vector2.ClampMagnitude(new Vector2(x, y), 1f);
        }
#endif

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
