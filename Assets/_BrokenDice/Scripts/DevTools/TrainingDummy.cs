#if UNITY_EDITOR || DEVELOPMENT_BUILD
using BrokenDice.Combat;
using BrokenDice.Enemies;
using UnityEngine;
using UnityEngine.AI;

namespace BrokenDice.DevTools
{
    /// <summary>Oyun Alanı hedef mankeni türü.</summary>
    public enum TrainingDummyType
    {
        /// <summary>Yerinde duran standart hedef mankeni.</summary>
        Static,

        /// <summary>Önden gelen zarları mevcut kalkan bileşeniyle (ShieldBearer) sektiren manken.</summary>
        Shielded,

        /// <summary>Başlangıç noktasından sağa sola gidip gelen hareketli manken.</summary>
        Moving,

        /// <summary>Kombo ve Seken Zar testi için birbirine yakın yerleştirilen grup mankeni.</summary>
        Group,
    }

    /// <summary>
    /// Oyun Alanı test sahnesindeki ölmeyen hedef mankeni.
    /// IDamageable uygular; canı sıfıra inince anında dolar, ölüm olayı ya da yok olma tetiklenmez.
    /// Saldırmaz; hasar aldığında DpsMeter'e bildirir. Hasar sayıları mevcut dövüş akışından (DamageNumbers) normal çıkar.
    ///
    /// Düşman hedefleme (kol nişan yardımı), Seken Zar, Dönen Bıçak, Çürüme, dash geçişi ve Kalkan (ShieldBearer)
    /// sistemlerinin hedef bulabilmesi için sahnede Health ve EnemyController (ExternalControl = true) ile kurulur.
    /// </summary>
    public class TrainingDummy : MonoBehaviour, IDamageable
    {
        [Header("Manken")]
        [SerializeField, Tooltip("Mankenin türü (sabit, kalkanlı, hareketli, grup).")]
        private TrainingDummyType dummyType = TrainingDummyType.Static;

        [SerializeField, Tooltip("Health bileşeni yoksa kullanılacak yedek azami can.")]
        private int fallbackMaxHealth = 1000;

        [Header("Hareketli manken")]
        [SerializeField, Tooltip("Sağa sola gidip gelme mesafesi (toplam genişlik, kare/birim).")]
        private float patrolDistance = 6f;

        [SerializeField, Tooltip("Hareketli mankenin yürüme hızı (birim/sn).")]
        private float patrolSpeed = 3f;

        private Health health;
        private EnemyController controller;
        private NavMeshAgent agent;
        private Vector3 startPosition;
        private Vector3 moveAxis;
        private float patrolTimer;
        private int fallbackCurrentHealth;

        /// <summary>Mankenin türü.</summary>
        public TrainingDummyType DummyType => dummyType;

        /// <summary>Manken hiçbir zaman ölmez.</summary>
        public bool IsAlive => true;

        private void Awake()
        {
            health = GetComponent<Health>();
            controller = GetComponent<EnemyController>();
            agent = GetComponent<NavMeshAgent>();

            fallbackCurrentHealth = Mathf.Max(1, fallbackMaxHealth);

            // Yapay zekâ ve saldırı kapalı; NavMeshAgent devre dışı (hareketli manken kendi konumunu yönetir)
            if (controller != null) controller.ExternalControl = true;
            if (agent != null) agent.enabled = false;

            startPosition = transform.position;
            moveAxis = transform.right;
            moveAxis.y = 0f;
            if (moveAxis.sqrMagnitude < 0.0001f) moveAxis = Vector3.right;
            moveAxis.Normalize();

            if (health != null) health.Damaged += OnHealthDamaged;
        }

        private void OnDestroy()
        {
            if (health != null) health.Damaged -= OnHealthDamaged;
        }

        private void Update()
        {
            if (dummyType != TrainingDummyType.Moving || patrolDistance <= 0f || patrolSpeed <= 0f) return;

            // Zincir gibi kökleme etkileri hareketli mankende de test edilebilsin
            if (controller != null && controller.IsRooted) return;

            patrolTimer += Time.deltaTime;
            float half = patrolDistance * 0.5f;
            float offset = Mathf.PingPong(patrolTimer * patrolSpeed + half, patrolDistance) - half;
            transform.position = startPosition + moveAxis * offset;
        }

        /// <inheritdoc/>
        public bool TakeDamage(DamageInfo info)
        {
            if (info.Amount <= 0) return false;

            // Health varsa onun üzerinden gider; OnHealthDamaged hem DPS sayacına bildirir hem canı doldurur
            if (health != null) return health.TakeDamage(info);

            fallbackCurrentHealth = Mathf.Max(0, fallbackCurrentHealth - info.Amount);
            DpsMeter.RecordDamage(info.Amount, info.IsCritical);
            if (fallbackCurrentHealth <= 0) fallbackCurrentHealth = Mathf.Max(1, fallbackMaxHealth);
            return true;
        }

        private void OnHealthDamaged(DamageInfo info)
        {
            if (info.Amount > 0) DpsMeter.RecordDamage(info.Amount, info.IsCritical);

            // Can sıfıra indiyse anında doldur: Health.TakeDamage içindeki Died olayı hiç tetiklenmez
            if (health != null && health.Current <= 0) health.ResetHealth();
        }
    }
}
#endif
