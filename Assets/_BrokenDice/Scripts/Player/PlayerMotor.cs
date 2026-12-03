using System;
using System.Collections.Generic;
using BrokenDice.Enemies;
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

        [SerializeField, Tooltip("Bir kaçınma hakkının yeniden dolma süresi (saniye).")]
        private float dashCooldown = 1f;

        [SerializeField, Tooltip("Arka arkaya atılabilecek kaçınma sayısı (haklar tek tek dolar).")]
        private int dashCharges = 2;

        [SerializeField, Tooltip("İki kaçınma arasındaki en kısa boşluk (dash bittikten sonra).")]
        private float dashChainGap = 0.04f;

        [SerializeField, Tooltip("Bekleme bitmeden basılan kaçınmanın kaç saniye hatırlanacağı (tampon).")]
        private float dashBuffer = 0.15f;

        [SerializeField, Tooltip("Dash bittikten sonra atılan zarın hâlâ çarpma zarı sayıldığı süre.")]
        private float dashThrowWindow = 0.2f;

        [Header("Referanslar")]
        [SerializeField, Tooltip("Harekete yön veren kamera. Boş bırakılırsa ana kamera kullanılır.")]
        private Camera viewCamera;

        /// <summary>Yürüme hızı (oyuncuya göre hızlanan düşmanlar bunu kullanır).</summary>
        public float WalkSpeed => walkSpeed;

        /// <summary>Oyuncu şu an kaçınma hamlesinde mi?</summary>
        public bool IsDashing => dashTimer > 0f;

        /// <summary>Dash sırasında ya da hemen sonrasında mı? (Bu anda atılan zar çarpma hasarı verir.)</summary>
        public bool InDashThrowWindow => dashTimer > -dashThrowWindow && hasDashed;

        /// <summary>Kaçınma beklemesinin kalan oranı (1 = yeni kullanıldı, 0 = hazır). Arayüz için.</summary>
        public float DashCooldown01 => charges > 0 ? 0f : (dashCooldown <= 0f ? 0f : Mathf.Clamp01(cooldownTimer / dashCooldown));

        /// <summary>Dolmakta olan hakkın kalan oranı (1 = yeni boşaldı, 0 = doldu). Hepsi doluysa 0.</summary>
        public float DashRecharge01
        {
            get
            {
                if (charges >= DashChargesMax || charges < 0) return 0f;
                float mult = root != null && root.Modifiers != null ? root.Modifiers.DashCooldownMultiplier : 1f;
                float total = dashCooldown * mult;
                return total <= 0f ? 0f : Mathf.Clamp01(cooldownTimer / total);
            }
        }

        /// <summary>Kalan kaçınma hakkı.</summary>
        public int DashChargesLeft => charges;
        public int DashChargesMax => Mathf.Max(1, dashCharges);

        /// <summary>Oyuncunun şu anki yatay hızı.</summary>
        public Vector3 Velocity { get; private set; }

        /// <summary>Oda geçişi gibi durumlarda true: yürüme, dash ve yerçekimi uygulanmaz.</summary>
        public bool Frozen { get; set; }

        /// <summary>Yürüme hızı çarpanı (ağır saldırı şarjı gibi geçici yavaşlatmalar). Dash'i etkilemez.</summary>
        public float MoveSpeedMultiplier { get; set; } = 1f;

        /// <summary>Kaçınma başladığında çağrılır.</summary>
        public event Action Dashed;

        private CharacterController controller;
        private PlayerInputReader input;
        private PlayerRoot root;
        private PlayerAim aim;

        private float verticalVelocity;
        private float dashTimer;
        private float cooldownTimer;
        private Vector3 dashDirection;
        private float dashBufferTimer;
        private bool hasDashed;
        private int charges = -1;
        private float rootTimer;

        // Dash sırasında çarpışması kapatılan düşman collider'ları (oyuncu içlerinden çıkana kadar kapalı kalır)
        private readonly List<Collider> ghostedEnemyColliders = new List<Collider>();
        private readonly HashSet<Collider> overlappingEnemyColliders = new HashSet<Collider>();
        private readonly Collider[] overlapBuffer = new Collider[32];

        /// <summary>Oyuncu kökle tutuluyor mu? (yürüyemez, dash atabilir)</summary>
        public bool IsRooted => rootTimer > 0f;

        /// <summary>Oyuncuyu verilen süre yerinde tutar (Kök Sarmaşık). Dash kökten kurtarır.</summary>
        public void Root(float seconds)
        {
            if (seconds <= 0f) return;
            rootTimer = Mathf.Max(rootTimer, seconds);
            BrokenDice.UI.DamageNumbers.Show(transform.position + Vector3.up * 2.4f, "KÖK!", BrokenDice.UI.UITextKey.Hint, 1f, 30f);
        }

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

            if (Frozen)
            {
                // Geçiş sırasında süren dash ve yerçekimi durdurulur; hak dolumu geçiş bitince kaldığı yerden devam eder
                if (dashTimer > 0f) dashTimer = 0f;
                dashBufferTimer = 0f;
                verticalVelocity = 0f;
                Velocity = Vector3.zero;
                UpdateEnemyGhosting();
                return;
            }

            float dt = Time.deltaTime;
            Vector3 moveDirection = GetCameraRelativeMove();

            UpdateDash(moveDirection, dt);
            UpdateEnemyGhosting();
            ApplyMovement(moveDirection, dt);
        }

        private void OnDisable()
        {
            RestoreEnemyCollisions(false);
        }

        /// <summary>
        /// Dash süresince düşmanların içinden geçilir: oyuncu ile düşman collider'ları arasındaki çarpışma kapatılır.
        /// Dash bitince oyuncu hâlâ bir düşmanın içindeyse o düşmanla çarpışma, çıkana kadar kapalı kalır.
        /// Duvarlar ve engeller etkilenmez.
        /// </summary>
        private void UpdateEnemyGhosting()
        {
            if (IsDashing)
            {
                // Dash sırasında doğan düşmanlar da yakalansın diye her karede bakılır
                foreach (EnemyController enemy in EnemyController.Active)
                {
                    if (enemy == null) continue;
                    foreach (Collider c in enemy.GetComponentsInChildren<Collider>())
                    {
                        if (c.isTrigger || ghostedEnemyColliders.Contains(c)) continue;
                        Physics.IgnoreCollision(controller, c, true);
                        ghostedEnemyColliders.Add(c);
                    }
                }
                return;
            }

            if (ghostedEnemyColliders.Count > 0) RestoreEnemyCollisions(true);
        }

        /// <summary>Kapatılan çarpışmaları geri açar. keepOverlapping: oyuncunun hâlâ içinde olduğu collider'lar kapalı kalır.</summary>
        private void RestoreEnemyCollisions(bool keepOverlapping)
        {
            overlappingEnemyColliders.Clear();
            if (keepOverlapping && controller != null)
            {
                // Oyuncunun kapsülü (biraz pay ile): IgnoreCollision sorguları etkilemez, içindeki düşmanlar burada bulunur
                Vector3 center = transform.TransformPoint(controller.center);
                float radius = controller.radius + controller.skinWidth;
                float half = Mathf.Max(0f, controller.height * 0.5f - controller.radius);
                int count = Physics.OverlapCapsuleNonAlloc(center + Vector3.up * half, center - Vector3.up * half, radius, overlapBuffer, ~0, QueryTriggerInteraction.Ignore);
                for (int i = 0; i < count; i++) overlappingEnemyColliders.Add(overlapBuffer[i]);
            }

            for (int i = ghostedEnemyColliders.Count - 1; i >= 0; i--)
            {
                Collider c = ghostedEnemyColliders[i];
                if (c != null && overlappingEnemyColliders.Contains(c)) continue;
                if (c != null && controller != null) Physics.IgnoreCollision(controller, c, false);
                ghostedEnemyColliders.RemoveAt(i);
            }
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
            // dashTimer eksiye iner: dash bittikten sonra geçen süre (çarpma zarı penceresi için)
            if (dashTimer > -10f) dashTimer -= dt;
            if (dashBufferTimer > 0f) dashBufferTimer -= dt;

            // Haklar tek tek dolar; Lütuflar dolma süresini kısaltabilir
            if (root == null) root = GetComponent<PlayerRoot>();
            float multiplier = root != null && root.Modifiers != null ? root.Modifiers.DashCooldownMultiplier : 1f;
            if (charges < 0) charges = DashChargesMax;
            if (charges < DashChargesMax)
            {
                cooldownTimer -= dt;
                if (cooldownTimer <= 0f)
                {
                    charges++;
                    cooldownTimer = charges < DashChargesMax ? dashCooldown * multiplier : 0f;
                }
            }

            if (input.Locked) dashBufferTimer = 0f;
            else if (input.DashPressed) dashBufferTimer = dashBuffer;

            if (dashBufferTimer > 0f && dashTimer <= -dashChainGap && charges > 0)
            {
                rootTimer = 0f; // Dash kökten kurtarır
                dashBufferTimer = 0f;
                hasDashed = true;
                // Hareket ediyorsa o yöne, duruyorsa nişan yönüne atıl
                dashDirection = moveDirection.sqrMagnitude > 0.01f ? moveDirection.normalized : aim.AimDirection;
                dashTimer = dashDuration;
                // Haklar doluyken ilk harcanan hak dolmaya başlar
                if (charges == DashChargesMax) cooldownTimer = dashCooldown * multiplier + dashDuration;
                charges--;
                BrokenDice.Core.Haptics.Dash();
                Dashed?.Invoke();
                BrokenDice.Audio.SoundManager.Play(BrokenDice.Audio.SoundId.Dash, transform.position);
            }
        }

        private void ApplyMovement(Vector3 moveDirection, float dt)
        {
            if (rootTimer > 0f) rootTimer -= dt;
            // Kökle tutulan oyuncu yürüyemez ama dash ile kurtulabilir
            Vector3 walk = rootTimer > 0f ? Vector3.zero : moveDirection * walkSpeed * MoveSpeedMultiplier;
            Vector3 horizontal = IsDashing ? dashDirection * dashSpeed : walk;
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
            hasDashed = false;
        }
    }
}
