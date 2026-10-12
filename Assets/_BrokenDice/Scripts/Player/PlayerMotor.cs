using System;
using UnityEngine;

namespace BrokenDice.Player
{
    /// <summary>
    /// Oyuncunun hareketi ve kaçınma hamlesi (dash).
    /// Hareket kameraya göredir: W tuşu her zaman ekranda "yukarı" götürür.
    /// Pivot ayak hizasında olmalıdır (CharacterController merkezi 0, 1, 0).
    /// </summary>
    [RequireComponent(typeof(CharacterController), typeof(PlayerInputReader), typeof(PlayerAim))]
    public class PlayerMotor : MonoBehaviour
    {
        [Header("Hareket")]
        [SerializeField, Tooltip("Yürüme hızı (birim/saniye).")]
        private float walkSpeed = 6f;

        [SerializeField, Tooltip("Yerçekimi ivmesi (negatif olmalı).")]
        private float gravity = -25f;

        [Header("Kaçınma Hamlesi")]
        [SerializeField, Tooltip("Kaçınma sırasındaki hız (birim/saniye).")]
        private float dashSpeed = 18f;

        [SerializeField, Tooltip("Kaçınmanın süresi (saniye). Bu sürede oyuncu hasar almaz.")]
        private float dashDuration = 0.18f;

        [SerializeField, Tooltip("İki kaçınma arasındaki bekleme (saniye).")]
        private float dashCooldown = 0.8f;

        [Header("Referanslar")]
        [SerializeField, Tooltip("Harekete yön veren kamera. Boş bırakılırsa ana kamera kullanılır.")]
        private Camera viewCamera;

        /// <summary>Oyuncu şu an kaçınma hamlesinde mi?</summary>
        public bool IsDashing => dashTimer > 0f;

        /// <summary>Kaçınma beklemesinin kalan oranı (1 = yeni kullanıldı, 0 = hazır). Arayüz için.</summary>
        public float DashCooldown01 => dashCooldown <= 0f ? 0f : Mathf.Clamp01(cooldownTimer / dashCooldown);

        /// <summary>Oyuncunun şu anki yatay hızı.</summary>
        public Vector3 Velocity { get; private set; }

        /// <summary>Kaçınma başladığında çağrılır.</summary>
        public event Action Dashed;

        private CharacterController controller;
        private PlayerInputReader input;
        private PlayerAim aim;

        private float verticalVelocity;
        private float dashTimer;
        private float cooldownTimer;
        private Vector3 dashDirection;

        private void Awake()
        {
            controller = GetComponent<CharacterController>();
            input = GetComponent<PlayerInputReader>();
            aim = GetComponent<PlayerAim>();
            if (viewCamera == null) viewCamera = Camera.main;
        }

        private void Update()
        {
            if (viewCamera == null) viewCamera = Camera.main;

            float dt = Time.deltaTime;
            Vector3 moveDirection = GetCameraRelativeMove();

            UpdateDash(moveDirection, dt);
            ApplyMovement(moveDirection, dt);
        }

        /// <summary>Girdiyi kameranın baktığı yöne göre dünya yönüne çevirir.</summary>
        private Vector3 GetCameraRelativeMove()
        {
            Vector2 move = input.Move;
            if (move.sqrMagnitude < 0.0001f || viewCamera == null) return Vector3.zero;

            Vector3 forward = viewCamera.transform.forward;
            forward.y = 0f;
            forward.Normalize();

            Vector3 right = viewCamera.transform.right;
            right.y = 0f;
            right.Normalize();

            Vector3 direction = forward * move.y + right * move.x;
            return direction.sqrMagnitude > 1f ? direction.normalized : direction;
        }

        private void UpdateDash(Vector3 moveDirection, float dt)
        {
            if (dashTimer > 0f) dashTimer -= dt;
            if (cooldownTimer > 0f) cooldownTimer -= dt;

            if (input.DashPressed && dashTimer <= 0f && cooldownTimer <= 0f)
            {
                // Hareket ediyorsa o yöne, duruyorsa nişan yönüne atıl
                dashDirection = moveDirection.sqrMagnitude > 0.01f ? moveDirection.normalized : aim.AimDirection;
                dashTimer = dashDuration;
                cooldownTimer = dashCooldown + dashDuration;
                Dashed?.Invoke();
            }
        }

        private void ApplyMovement(Vector3 moveDirection, float dt)
        {
            Vector3 horizontal = IsDashing ? dashDirection * dashSpeed : moveDirection * walkSpeed;
            Velocity = horizontal;

            // Yerdeyken küçük bir aşağı hız tut ki rampalarda zemine yapışık kalsın
            if (controller.isGrounded && verticalVelocity < 0f)
            {
                verticalVelocity = -2f;
            }
            verticalVelocity += gravity * dt;

            controller.Move((horizontal + Vector3.up * verticalVelocity) * dt);
        }

        /// <summary>Oyuncuyu verilen noktaya ışınlar (oda geçişleri, yeniden doğma).</summary>
        public void Teleport(Vector3 position)
        {
            // CharacterController açıkken konum değişikliğini geri alır; önce kapatılmalı
            controller.enabled = false;
            transform.position = position;
            controller.enabled = true;

            verticalVelocity = 0f;
            dashTimer = 0f;
        }
    }
}
