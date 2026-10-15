using BrokenDice.Enemies;
using UnityEngine;

namespace BrokenDice.Player
{
    /// <summary>
    /// Nişan: farede imlecin zemindeki karşılığı, kolda sağ çubuğun yönü.
    /// Kolda nişanı sadece sağ çubuk belirler (yürümek nişanı değiştirmez); nişan yardımı yapışkan bir hedef seçer.
    /// Fizik raycast yerine matematiksel bir düzlem kullanılır; böylece duvarlar ve düşmanlar nişanı bozmaz.
    /// </summary>
    [DefaultExecutionOrder(-50)]
    [RequireComponent(typeof(PlayerInputReader))]
    public class PlayerAim : MonoBehaviour
    {
        [SerializeField, Tooltip("Nişan ışını için kamera. Boş bırakılırsa ana kamera kullanılır.")]
        private Camera aimCamera;

        [SerializeField, Tooltip("Nişan yönüne dönme hızı (derece/saniye).")]
        private float turnSpeed = 900f;

        [Header("Oyun kolu")]
        [SerializeField, Tooltip("Kolla nişan alırken düşmana hafif kilitlenme açısı (derece). 0 = kapalı.")]
        private float aimAssistAngle = 20f;
        [SerializeField, Tooltip("Nişan yardımının çalıştığı en uzak mesafe.")]
        private float aimAssistRange = 14f;
        [SerializeField, Tooltip("Kilitli hedef bu mesafeyi aşınca bırakılır (seçme mesafesinden biraz uzun: kilit kolay kopmasın).")]
        private float lockKeepRange = 18f;
        [SerializeField, Tooltip("Seçili hedef bu açıyı aşmadıkça başka düşmana geçilmez (yapışkan hedef).")]
        private float stickyAngle = 35f;
        [SerializeField, Tooltip("Hedef seçerken mesafenin ağırlığı (metre başına derece).")]
        private float distanceWeight = 0.8f;

        /// <summary>Farenin zemin üzerinde gösterdiği nokta.</summary>
        public Vector3 AimPoint { get; private set; }

        /// <summary>Oyuncudan nişan noktasına giden yatay, normalize yön.</summary>
        public Vector3 AimDirection { get; private set; } = Vector3.forward;

        /// <summary>Kol nişan yardımının seçtiği düşman (farede her zaman boş).</summary>
        public EnemyController Target { get; private set; }

        /// <summary>Hedefin Transform'u (zar mıknatısı için).</summary>
        public Transform TargetTransform => Target != null ? Target.transform : null;

        private PlayerInputReader input;

        private void Awake()
        {
            input = GetComponent<PlayerInputReader>();
            if (aimCamera == null) aimCamera = Camera.main;

            // Kol göstergeleri (yerde nişan oku + hedef halkası) prefaba elle eklenmeden de gelsin
            if (GetComponent<GamepadAimIndicator>() == null) gameObject.AddComponent<GamepadAimIndicator>();
        }

        private void Update()
        {
            if (aimCamera == null)
            {
                aimCamera = Camera.main;
                if (aimCamera == null) return;
            }

            UpdateAim();
            RotateTowardsAim();
        }

        private void UpdateAim()
        {
            if (input.UsingGamepad)
            {
                UpdateGamepadAim();
                return;
            }
            Target = null;

            Ray ray = aimCamera.ScreenPointToRay(input.PointerPosition);

            // Oyuncunun ayak hizasından geçen yatay düzlem
            Plane ground = new Plane(Vector3.up, new Vector3(0f, transform.position.y, 0f));
            if (!ground.Raycast(ray, out float distance)) return;

            AimPoint = ray.GetPoint(distance);

            Vector3 toAim = AimPoint - transform.position;
            toAim.y = 0f;

            // İmleç tam oyuncunun üstündeyse önceki yönü koru
            if (toAim.sqrMagnitude > 0.0001f)
            {
                AimDirection = toAim.normalized;
            }
        }

        /// <summary>
        /// Kol: nişanı SADECE sağ çubuk belirler; yürümek nişanı değiştirmez.
        /// Sağ çubuk itilince nişan yardımı yönün yakınındaki düşmanı seçer (yapışkan hedef).
        /// Çubuk bırakılınca kilitli hedef bakışla takip edilir; hedef yoksa son yön korunur.
        /// </summary>
        private void UpdateGamepadAim()
        {
            Vector2 stick = input.AimStick;
            if (stick == Vector2.zero)
            {
                // Kilitli hedef varsa karakter onu bakışıyla takip eder (düşman nereye giderse gitsin);
                // hedef ölünce ya da menzilden çıkınca kilit bırakılır ve son yön korunur
                if (IsValidTarget(Target, out Vector3 toTarget, lockKeepRange)) AimDirection = toTarget.normalized;
                else Target = null;
                AimPoint = transform.position + AimDirection * 8f;
                return;
            }

            // Çubuk yönü kameraya göre dünyaya çevrilir
            Vector3 forward = aimCamera.transform.forward;
            forward.y = 0f;
            Vector3 right = aimCamera.transform.right;
            right.y = 0f;
            Vector3 dir = (forward.normalized * stick.y + right.normalized * stick.x);
            if (dir.sqrMagnitude < 0.0001f) return;
            dir.Normalize();

            Target = PickTarget(dir);
            AimDirection = Target != null && IsValidTarget(Target, out Vector3 to, lockKeepRange) ? to.normalized : dir;
            AimPoint = transform.position + AimDirection * 8f;
        }

        /// <summary>Verilen yön için hedef seçer: mevcut hedef geniş açıda kalıyorsa korunur, yoksa dar açıdaki en iyisi.</summary>
        private EnemyController PickTarget(Vector3 dir)
        {
            // Ayarlar: nişan yardımı kapalı / düşük / normal
            float assistAngle = aimAssistAngle * BrokenDice.Core.GameSettings.AimAssistFactor;
            if (assistAngle <= 0f) return null;

            // Yapışkanlık: mevcut hedef hâlâ makul açıdaysa değiştirme
            if (IsValidTarget(Target, out Vector3 current, lockKeepRange) && Vector3.Angle(dir, current) <= stickyAngle) return Target;

            EnemyController best = null;
            float bestScore = float.MaxValue;
            foreach (EnemyController enemy in EnemyController.Active)
            {
                if (!IsValidTarget(enemy, out Vector3 to)) continue;
                float angle = Vector3.Angle(dir, to);
                if (angle > assistAngle) continue;

                // Açı önemli, mesafe ikincil: yakındaki ve tam önündeki düşman öne çıkar
                float score = angle + to.magnitude * distanceWeight;
                if (score < bestScore)
                {
                    bestScore = score;
                    best = enemy;
                }
            }
            return best;
        }

        private bool IsValidTarget(EnemyController enemy, out Vector3 toEnemy, float range = -1f)
        {
            if (range < 0f) range = aimAssistRange;
            toEnemy = Vector3.zero;
            if (enemy == null || enemy.IsDead || !enemy.isActiveAndEnabled) return false;
            toEnemy = enemy.transform.position - transform.position;
            toEnemy.y = 0f;
            float distance = toEnemy.magnitude;
            return distance >= 0.5f && distance <= range;
        }

        private void RotateTowardsAim()
        {
            if (input.Locked) return;

            Quaternion target = Quaternion.LookRotation(AimDirection, Vector3.up);
            transform.rotation = Quaternion.RotateTowards(transform.rotation, target, turnSpeed * Time.deltaTime);
        }
    }
}
