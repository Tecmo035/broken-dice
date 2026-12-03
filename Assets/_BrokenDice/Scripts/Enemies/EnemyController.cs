using System;
using System.Collections;
using System.Collections.Generic;
using BrokenDice.Combat;
using BrokenDice.Core;
using BrokenDice.Player;
using BrokenDice.UI;
using UnityEngine;
using UnityEngine.AI;

namespace BrokenDice.Enemies
{
    /// <summary>
    /// Tüm düşmanların ortak beyni. Davranışı EnemyDefinition veri dosyası belirler:
    /// hareket tipi (kovala / mesafe koru / sabit) + saldırı listesi + ölüm etkileri.
    /// Akış: Hareket → menzilde ve hazır bir saldırı varsa → Saldırı (uyarı + vuruş) → Bekleme → Hareket
    ///
    /// Grup davranışı:
    /// - Saldırı sırası (EnemyCoordinator): aynı anda en fazla birkaç düşman saldırır, diğerleri çevrede dolaşır.
    /// - Kuşatma: kovalayanlar oyuncunun etrafına dağılır, birbirinin arkasına dizilmez; yandan ve arkadan gelir.
    /// - Atıcılar yana adım atar, oyuncuyu göremiyorsa görüş bulacağı yere geçer.
    /// - İsabet tepkisi: zar vurunca kısa sendeler ve geri itilir; kritik vuruş saldırı hazırlığını böler.
    /// </summary>
    [RequireComponent(typeof(NavMeshAgent), typeof(Health))]
    public class EnemyController : MonoBehaviour
    {
        private enum State { Moving, Attacking, Recovering, Dead }

        [SerializeField] private EnemyDefinition definition;
        [SerializeField, Tooltip("Uyarı ve vuruş renginin uygulanacağı gövde parçaları.")] private Renderer[] bodyRenderers;
        [SerializeField, Tooltip("Şişme efektinin uygulanacağı görsel kök (boşsa ilk gövde parçası).")] private Transform visualRoot;
        [SerializeField] private Color windupColor = new Color(1f, 0.55f, 0.1f);
        [SerializeField] private Color hitFlashColor = Color.white;
        [SerializeField, Tooltip("Hedefi yenileme aralığı (sn).")] private float repathInterval = 0.15f;

        [Header("Kuşatma (kovalayanlar)")]
        [SerializeField, Tooltip("Sırası gelmeyen düşmanın oyuncunun çevresinde beklediği mesafe.")] private float waitRadius = 4.5f;
        [SerializeField, Tooltip("Kovalayanlar arasında bırakılmak istenen açı (derece).")] private float spreadAngle = 55f;
        [SerializeField, Tooltip("Beklerken oyuncunun etrafında dönme hızı (derece/sn).")] private float orbitSpeed = 22f;
        [SerializeField, Tooltip("Oyuncu savunmasızken (elde zar yok, dash yok, kök, son zar) bekleme halkası.")] private float pressuredWaitRadius = 3.2f;
        [SerializeField, Tooltip("Öngörü: oyuncunun en çok kaç saniye sonraki yerine koşulur.")] private float interceptMaxLead = 0.6f;
        [SerializeField, Tooltip("Kesici: oyuncunun hareket yönüne bu açıdan yakın bekleyen düşman önünü keser.")] private float cutterAngle = 70f;
        [SerializeField, Tooltip("Kesici olabilmek için oyuncuya en uzak mesafe.")] private float cutterRange = 9f;
        [SerializeField, Tooltip("Kesicinin oyuncunun ne kadar önüne geçtiği.")] private float cutterDistance = 2.5f;

        [Header("Atıcılar")]
        [SerializeField, Tooltip("Yana adım hız oranı.")] private float strafeSpeedFactor = 0.55f;
        [SerializeField, Tooltip("Yön değiştirme aralığı (en az / en çok sn).")] private Vector2 strafeSwitchTime = new Vector2(1.2f, 2.6f);

        [Header("İsabet tepkisi")]
        [SerializeField, Tooltip("Normal vuruşta geri itilme mesafesi.")] private float knockback = 0.3f;
        [SerializeField, Tooltip("Kritik vuruşta geri itilme mesafesi.")] private float criticalKnockback = 0.7f;
        [SerializeField, Tooltip("Normal vuruşta sendeleme süresi.")] private float staggerTime = 0.2f;
        [SerializeField, Tooltip("Kritik vuruşta sendeleme süresi.")] private float criticalStaggerTime = 0.4f;
        [SerializeField, Tooltip("Kritik vuruş saldırı hazırlığını bölsün mü?")] private bool criticalInterrupts = true;

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        private NavMeshAgent agent;
        private Health health;
        private State state = State.Moving;
        private float[] cooldowns;
        private float recoverTimer;
        private float repathTimer;
        private float flashTimer;
        private float windupAmount;
        private MaterialPropertyBlock block;
        private Color[] originalColors;
        private Vector3 visualBaseScale = Vector3.one;
        private bool rewardOnDeath = true;
        private float rootTimer;
        private float staggerTimer;
        private Vector3 knockVelocity;
        private Coroutine attackRoutine;
        private int attackIndex = -1;
        private float orbitOffset;
        private float orbitSign;
        private float strafeSign = 1f;
        private float strafeTimer;
        private float losTimer;
        private bool hasLineOfSight = true;
        private Vector3 repositionGoal;
        private bool repositioning;
        private float healthBarWorldHeight;
        private bool healthBarHeightInitialized;
        private readonly List<Telegraph> activeTelegraphs = new List<Telegraph>();

        /// <summary>Sahnedeki canlı düşmanlar (dalga sistemi oda temizliğini buradan sayar).</summary>
        public static readonly List<EnemyController> Active = new List<EnemyController>();

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        /// <summary>Geliştirici paneli: bütün düşmanların yapay zekâsı donar (bosslar saldırılar arasında bekler).</summary>
        public static bool DevAIFrozen { get; set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void DevResetStatics() => DevAIFrozen = false;
#endif

        /// <summary>Düşman ölünce (yok edilmeden önce) çağrılır. Elit özellikleri buna bağlanır.</summary>
        public event Action<EnemyController> Killed;

        /// <summary>Hareket hızı çarpanı (Hızlı elit özelliği vb.).</summary>
        public float SpeedMultiplier { get; set; } = 1f;

        /// <summary>Düşen Kırıntı çarpanı (elitler daha çok verir, çağrılan yaratıklar hiç vermez).</summary>
        public float CurrencyMultiplier { get; set; } = 1f;

        public bool IsElite { get; private set; }

        /// <summary>Ödülsüz öldürüldü mü? (Kendini patlatma, boss ölünce çağrılanların silinmesi.) Bölünme gibi etkiler çalışmaz.</summary>
        public bool DiedSilently => !rewardOnDeath;
        public bool IsMinion { get; private set; }

        /// <summary>Elitin üstünde yazan özellik listesi (örn. "ELİT · Hızlı · Zırhlı").</summary>
        public string EliteLabel { get; private set; }

        public EnemyDefinition Definition => definition;
        public Health Health => health;
        public NavMeshAgent Agent => agent;
        public bool IsDead => state == State.Dead;

        /// <summary>Açıkken hareket ve saldırıyı bu bileşen değil, başka bir beyin (boss) yönetir.</summary>
        public bool ExternalControl { get; set; }

        /// <summary>Saldırıdan sonraki toparlanmada mı? (Kalkanlı düşman bu an kalkanını indirir.)</summary>
        public bool IsRecovering => state == State.Recovering;

        /// <summary>Zincir gücüyle yerinde tutuluyor mu?</summary>
        public bool IsRooted => rootTimer > 0f;

        /// <summary>Merminin çıktığı yükseklik.</summary>
        public Vector3 ChestPosition => transform.position + Vector3.up * 1.2f;

        /// <summary>Düşmanın dünya uzayındaki can barı yüksekliği (ölçek dahil; ölüm küçülmesinden etkilenmez).</summary>
        public float HealthBarWorldHeight => healthBarHeightInitialized
            ? healthBarWorldHeight
            : (definition != null ? definition.healthBarHeight : 2.4f) * transform.localScale.y;

        // ---------------------------------------------------------------- Yaşam döngüsü

        private void Awake()
        {
            agent = GetComponent<NavMeshAgent>();
            health = GetComponent<Health>();
            block = new MaterialPropertyBlock();

            if (bodyRenderers == null || bodyRenderers.Length == 0) bodyRenderers = GetComponentsInChildren<Renderer>();
            originalColors = new Color[bodyRenderers.Length];
            for (int i = 0; i < bodyRenderers.Length; i++)
            {
                Material m = bodyRenderers[i] != null ? bodyRenderers[i].sharedMaterial : null;
                originalColors[i] = m != null && m.HasProperty(BaseColorId) ? m.GetColor(BaseColorId) : Color.white;
            }

            if (visualRoot == null && bodyRenderers.Length > 0 && bodyRenderers[0] != null) visualRoot = bodyRenderers[0].transform;
            if (visualRoot != null) visualBaseScale = visualRoot.localScale;

            agent.baseOffset = 0f;

            if (definition != null)
            {
                health.SetMax(definition.maxHealth, true);
                agent.speed = definition.moveSpeed;
                // Hızlı düşman en yüksek hıza hemen çıksın (yavaş ivmelenirse oyuncuya yetişemez)
                if (definition.speedRelativeToPlayer > 0f) agent.acceleration = Mathf.Max(agent.acceleration, 40f);
                cooldowns = new float[definition.attacks != null ? definition.attacks.Length : 0];
            }
            else
            {
                Debug.LogError("[Broken Dice] EnemyController: Düşman tanımı (EnemyDefinition) atanmamış.", this);
                cooldowns = new float[0];
            }

            health.Damaged += OnDamaged;
            health.Died += OnDied;
            Active.Add(this);

            // Her düşman çevrede farklı yöne döner, yan adım yönü rastgele başlar
            orbitSign = UnityEngine.Random.value < 0.5f ? -1f : 1f;
            strafeSign = UnityEngine.Random.value < 0.5f ? -1f : 1f;
            strafeTimer = UnityEngine.Random.Range(strafeSwitchTime.x, strafeSwitchTime.y);
        }

        private void Start()
        {
            healthBarWorldHeight = (definition != null ? definition.healthBarHeight : 2.4f) * transform.localScale.y;
            healthBarHeightInitialized = true;

            // Bossun can barı ekranın üstündedir (BossHealthBar)
            if (definition != null && definition.isBoss) return;
            EnemyHealthBars.Register(health, transform, healthBarWorldHeight);
            if (IsElite) EnemyHealthBars.RegisterLabel(health, transform, healthBarWorldHeight + 0.45f, EliteLabel);
        }

        // ---------------------------------------------------------------- Elit ve çağrılan

        /// <summary>Düşmanı elit yapar: büyür, canı artar, rengi değişir, özellikleri uygulanır. Doğduğu karede çağrılmalı.</summary>
        public void MakeElite(IList<EliteAffix> affixes, Color tint)
        {
            if (IsElite || state == State.Dead || (definition != null && definition.isBoss)) return;
            IsElite = true;

            transform.localScale *= 1.25f;
            health.SetMax(Mathf.RoundToInt(health.Max * 1.5f), true);
            CurrencyMultiplier *= 3f;
            SetBaseTint(tint, 0.45f);

            System.Text.StringBuilder label = new System.Text.StringBuilder("ELİT");
            foreach (EliteAffix affix in affixes)
            {
                if (affix == null) continue;
                string name = affix.Apply(this);
                if (!string.IsNullOrEmpty(name)) label.Append(" · ").Append(name);
            }
            EliteLabel = label.ToString();
        }

        /// <summary>Düşmanı verilen süre yerinde tutar (Zincir gücü). Bossları da etkiler.</summary>
        public void Root(float seconds)
        {
            if (state == State.Dead) return;
            rootTimer = Mathf.Max(rootTimer, seconds);
            StopMoving();
        }

        /// <summary>Zindan zorluğunu uygular (dalga sistemi doğduğu karede çağırır).</summary>
        public void ApplyDifficulty(float healthMultiplier, float speedMultiplier)
        {
            if (healthMultiplier > 0f && !Mathf.Approximately(healthMultiplier, 1f))
            {
                health.SetMax(Mathf.Max(1, Mathf.RoundToInt(health.Max * healthMultiplier)), true);
            }
            if (speedMultiplier > 0f) SpeedMultiplier *= speedMultiplier;
        }

        /// <summary>Çağırıcı elitin ürettiği küçük yaratık: küçük, zayıf, ödülsüz.</summary>
        public void MakeMinion()
        {
            IsMinion = true;
            transform.localScale *= 0.65f;
            health.SetMax(Mathf.Max(1, Mathf.RoundToInt(health.Max * 0.35f)), true);
            CurrencyMultiplier = 0f;
        }

        /// <summary>Gövde rengini kalıcı olarak verilen renge doğru kaydırır.</summary>
        public void SetBaseTint(Color tint, float amount)
        {
            for (int i = 0; i < originalColors.Length; i++) originalColors[i] = Color.Lerp(originalColors[i], tint, amount);
        }

        private void OnDestroy()
        {
            Active.Remove(this);
            EnemyCoordinator.End(this);
            if (health != null)
            {
                health.Damaged -= OnDamaged;
                health.Died -= OnDied;
            }
            CancelTelegraphs();
        }

        private void Update()
        {
            if (state == State.Dead || definition == null) return;

            for (int i = 0; i < cooldowns.Length; i++) if (cooldowns[i] > 0f) cooldowns[i] -= Time.deltaTime;
            UpdateColors();

            PlayerRoot player = PlayerRoot.Instance;
            if (player == null || !player.Dice.IsAlive)
            {
                StopMoving();
                return;
            }

            // Sendeleme: geri itilir, yürümez, yeni saldırı başlatmaz
            if (staggerTimer > 0f)
            {
                staggerTimer -= Time.deltaTime;
                StopMoving();
                if (agent.isOnNavMesh && knockVelocity.sqrMagnitude > 0.0001f) agent.Move(knockVelocity * Time.deltaTime);
                knockVelocity = Vector3.Lerp(knockVelocity, Vector3.zero, 1f - Mathf.Exp(-12f * Time.deltaTime));
                if (state == State.Moving) return;
            }

            // Zincirlenmişken hareket etmez ve yeni saldırı başlatmaz
            if (rootTimer > 0f)
            {
                rootTimer -= Time.deltaTime;
                StopMoving();
                if (state == State.Moving) return;
            }

            // Boss gibi kendi beyni olan düşmanlar: hareket ve saldırı onda
            if (ExternalControl) return;

#if UNITY_EDITOR || DEVELOPMENT_BUILD
            // Geliştirici paneli: yapay zekâ donduruldu (yürümez, yeni saldırı başlatmaz; başlamış saldırı biter)
            if (DevAIFrozen)
            {
                StopMoving();
                if (state == State.Recovering) state = State.Moving;
                return;
            }
#endif

            switch (state)
            {
                case State.Moving:
                    UpdateMovement(player);
                    TryStartAttack(player);
                    break;

                case State.Recovering:
                    FaceTowards(player.transform.position);
                    recoverTimer -= Time.deltaTime;
                    if (recoverTimer <= 0f) state = State.Moving;
                    break;
            }
        }

        // ---------------------------------------------------------------- Hareket

        private void UpdateMovement(PlayerRoot player)
        {
            Vector3 target = player.transform.position;
            float distance = FlatDistanceTo(target);

            switch (definition.movement)
            {
                case EnemyMovementType.Chase:
                    UpdateChase(target);
                    break;

                case EnemyMovementType.KeepDistance:
                    UpdateKeepDistance(player, target, distance);
                    break;

                case EnemyMovementType.Stationary:
                    StopMoving();
                    FaceTowards(target);
                    break;
            }
        }

        /// <summary>
        /// Kuşatma: düşman oyuncuya kendi geldiği yönden ama diğer kovalayanlarla arasında açı bırakarak yaklaşır.
        /// Sırası yoksa oyuncunun çevresinde bekleme mesafesinde yavaşça döner.
        /// </summary>
        private void UpdateChase(Vector3 player)
        {
            bool mayEngage = EnemyCoordinator.HasFreeSlot(this) || IgnoresAttackQueue();
            bool pressured = EnemyCoordinator.PlayerVulnerable;

            // Öngörü: oyuncunun gideceği yere koşar (kaçan oyuncunun önünü keser)
            Vector3 velocity = PlayerVelocity();
            float distance = FlatDistanceTo(player);
            float speed = Mathf.Max(1f, BaseSpeed() * SpeedMultiplier);
            float lead = Mathf.Clamp(distance / speed, 0f, interceptMaxLead);
            Vector3 predicted = player + velocity * lead;

            Vector3 goal;
            if (mayEngage)
            {
                orbitOffset = Mathf.MoveTowards(orbitOffset, 0f, 90f * Time.deltaTime);
                goal = SurroundPoint(predicted, Mathf.Max(0.8f, MeleeRange() * 0.6f), orbitOffset);
            }
            else if (IsCutter(player, velocity))
            {
                // Kesici: oyuncunun kaçtığı yönün önüne geçer, kaçış yolunu kapatır
                Vector3 dir = velocity.normalized;
                goal = predicted + dir * cutterDistance;
                if (NavMesh.SamplePosition(goal, out NavMeshHit hit, 2f, NavMesh.AllAreas)) goal = hit.position;
            }
            else
            {
                // Bekleyenler halkada döner; oyuncu savunmasızken halka daralır
                orbitOffset += orbitSign * orbitSpeed * Time.deltaTime;
                goal = SurroundPoint(player, pressured ? pressuredWaitRadius : waitRadius, orbitOffset);
            }

            MoveTowards(goal, mayEngage ? 1f : pressured ? 0.95f : 0.75f);
            if (!mayEngage && distance < waitRadius + 1f) FaceTowards(player);
        }

        /// <summary>Oyuncunun hareket yönünün önünde kalan bekleyen düşman kesici olur.</summary>
        private bool IsCutter(Vector3 player, Vector3 velocity)
        {
            if (velocity.sqrMagnitude < 4f) return false; // oyuncu yavaş/duruyor
            Vector3 toMe = transform.position - player;
            toMe.y = 0f;
            if (toMe.magnitude > cutterRange) return false;
            return Vector3.Angle(velocity, toMe) < cutterAngle;
        }

        private static Vector3 PlayerVelocity()
        {
            PlayerRoot p = PlayerRoot.Instance;
            if (p == null || p.Motor == null || p.Motor.IsDashing) return Vector3.zero; // dash'i takip etmez (kaçış ödüllensin)
            Vector3 v = p.Motor.Velocity;
            v.y = 0f;
            return v;
        }

        /// <summary>Oyuncunun etrafında, diğer kovalayanlardan açıyla ayrılmış hedef nokta.</summary>
        private Vector3 SurroundPoint(Vector3 player, float radius, float extraAngle)
        {
            Vector3 bearing = transform.position - player;
            bearing.y = 0f;
            if (bearing.sqrMagnitude < 0.01f) bearing = -transform.forward;
            float angle = Mathf.Atan2(bearing.x, bearing.z) * Mathf.Rad2Deg;

            // Yakındaki diğer kovalayanlardan açısal olarak uzaklaş
            float push = 0f;
            foreach (EnemyController other in Active)
            {
                if (other == this || other == null || other.IsDead || other.definition == null) continue;
                if (other.definition.movement != EnemyMovementType.Chase) continue;
                Vector3 ob = other.transform.position - player;
                ob.y = 0f;
                if (ob.magnitude > radius + 5f) continue;

                float otherAngle = Mathf.Atan2(ob.x, ob.z) * Mathf.Rad2Deg;
                float diff = Mathf.DeltaAngle(angle, otherAngle);
                if (Mathf.Abs(diff) >= spreadAngle) continue;
                float sign = Mathf.Abs(diff) < 0.5f ? (GetInstanceID() > other.GetInstanceID() ? 1f : -1f) : Mathf.Sign(diff);
                push -= sign * (spreadAngle - Mathf.Abs(diff)) * 0.5f;
            }
            angle += Mathf.Clamp(push, -90f, 90f) + extraAngle;

            float rad = angle * Mathf.Deg2Rad;
            Vector3 goal = player + new Vector3(Mathf.Sin(rad), 0f, Mathf.Cos(rad)) * radius;
            return NavMesh.SamplePosition(goal, out NavMeshHit hit, 2f, NavMesh.AllAreas) ? hit.position : player;
        }

        /// <summary>
        /// Atıcı: tercih ettiği mesafeyi korur, o mesafedeyken yana adım atar.
        /// Oyuncuyu göremiyorsa (siper) görüş bulacağı bir noktaya geçer.
        /// </summary>
        private void UpdateKeepDistance(PlayerRoot player, Vector3 target, float distance)
        {
            // Görüş kontrolü pahalı olduğu için aralıklı yapılır
            losTimer -= Time.deltaTime;
            if (losTimer <= 0f)
            {
                losTimer = 0.5f;
                hasLineOfSight = HasLineOfSight(player);
                if (hasLineOfSight) repositioning = false;
                else if (!repositioning) repositioning = FindLineOfSightPoint(player, out repositionGoal);
            }

            if (repositioning)
            {
                MoveTowards(repositionGoal, 1f);
                if (FlatDistanceTo(repositionGoal) < 0.8f) repositioning = false;
                return;
            }

            if (distance < definition.retreatDistance)
            {
                // Oyuncudan uzaklaş (biraz da yana: köşeye sıkışmasın)
                Vector3 away = -FlatDirectionTo(target);
                Vector3 side = Vector3.Cross(Vector3.up, away) * strafeSign;
                Vector3 goal = transform.position + (away + side * 0.4f).normalized * 4f;
                if (NavMesh.SamplePosition(goal, out NavMeshHit hit, 2f, NavMesh.AllAreas)) MoveTowards(hit.position, 1f);
                else { strafeSign = -strafeSign; MoveTowards(target, 0f); }
            }
            // Oyuncu savunmasızken atıcılar mesafeyi kapatır (daha isabetli, daha baskılı)
            else if (distance > definition.preferredDistance * (EnemyCoordinator.PlayerVulnerable ? 0.7f : 1f)) MoveTowards(target, 1f);
            else if (definition.strafes)
            {
                // Yana adım: belli aralıklarla yön değiştirir, önü kapalıysa hemen döner
                strafeTimer -= Time.deltaTime;
                if (strafeTimer <= 0f)
                {
                    strafeSign = -strafeSign;
                    strafeTimer = UnityEngine.Random.Range(strafeSwitchTime.x, strafeSwitchTime.y);
                }
                Vector3 side = Vector3.Cross(Vector3.up, FlatDirectionTo(target)) * strafeSign;
                Vector3 goal = transform.position + side * 2f;
                if (NavMesh.SamplePosition(goal, out NavMeshHit hit, 1f, NavMesh.AllAreas) && FlatDistance(hit.position, transform.position) > 0.5f)
                {
                    MoveTowards(hit.position, strafeSpeedFactor);
                }
                else
                {
                    strafeSign = -strafeSign;
                    StopMoving();
                }
                FaceTowards(target);
            }
            else
            {
                StopMoving();
                FaceTowards(target);
            }
        }

        /// <summary>Oyuncunun çevresinde, tercih edilen mesafede, oyuncuyu gören en yakın noktayı arar.</summary>
        private bool FindLineOfSightPoint(PlayerRoot player, out Vector3 point)
        {
            point = transform.position;
            Vector3 p = player.transform.position;
            Vector3 chest = p + Vector3.up * 1.2f;
            float best = float.MaxValue;
            bool found = false;

            for (int i = 0; i < 12; i++)
            {
                float rad = i * Mathf.PI * 2f / 12f;
                Vector3 candidate = p + new Vector3(Mathf.Sin(rad), 0f, Mathf.Cos(rad)) * definition.preferredDistance;
                if (!NavMesh.SamplePosition(candidate, out NavMeshHit hit, 1.5f, NavMesh.AllAreas)) continue;
                if (!LineClear(hit.position + Vector3.up * 1.2f, chest)) continue;

                float d = FlatDistance(hit.position, transform.position);
                if (d < best) { best = d; point = hit.position; found = true; }
            }
            return found;
        }

        /// <summary>İki nokta arasında duvar var mı? (Düşmanlar ve oyuncu görüşü kapatmaz.)</summary>
        private static bool LineClear(Vector3 from, Vector3 to)
        {
            Vector3 dir = to - from;
            RaycastHit[] hits = Physics.RaycastAll(from, dir.normalized, dir.magnitude, ~0, QueryTriggerInteraction.Ignore);
            foreach (RaycastHit hit in hits)
            {
                if (hit.collider.GetComponentInParent<EnemyController>() != null) continue;
                if (hit.collider.GetComponentInParent<PlayerRoot>() != null) continue;
                return false;
            }
            return true;
        }

        private static float FlatDistance(Vector3 a, Vector3 b)
        {
            a.y = 0f; b.y = 0f;
            return Vector3.Distance(a, b);
        }

        /// <summary>Yakın saldırının menzili (kuşatmada ne kadar yaklaşacağı).</summary>
        private float MeleeRange()
        {
            float range = 1.6f;
            if (definition.attacks != null)
            {
                foreach (EnemyAttack a in definition.attacks) if (a != null) { range = a.maxRange; break; }
            }
            return range;
        }

        /// <summary>Kendini patlatan düşmanlar saldırı sırasına girmez.</summary>
        private bool IgnoresAttackQueue()
        {
            if (definition.attacks == null) return false;
            foreach (EnemyAttack a in definition.attacks) if (a is GroundAreaAttack area && area.killSelf) return true;
            return false;
        }

        /// <summary>Hedefe doğru verilen hız oranıyla yürür (0 = durur).</summary>
        public void MoveTowards(Vector3 position, float speedFactor)
        {
            if (state == State.Dead) return;
            if (rootTimer > 0f) { StopMoving(); return; }

            float speed = definition != null ? BaseSpeed() * speedFactor * SpeedMultiplier : 0f;
            // Oyuncuya göre hızlı düşman zorlukla bile dash'i yakalayamasın
            if (definition != null && definition.speedRelativeToPlayer > 0f && PlayerRoot.Instance != null)
            {
                speed = Mathf.Min(speed, PlayerRoot.Instance.Motor.WalkSpeed * definition.maxSpeedRelativeToPlayer);
            }
            if (speed <= 0f)
            {
                StopMoving();
                return;
            }

            if (agent.isOnNavMesh)
            {
                agent.speed = speed;
                agent.isStopped = false;
                repathTimer -= Time.deltaTime;
                if (repathTimer <= 0f || speedFactor < 1f)
                {
                    repathTimer = repathInterval;
                    agent.SetDestination(position);
                }
            }
            else
            {
                // NavMesh yoksa doğrudan yürür (yedek)
                Vector3 dir = FlatDirectionTo(position);
                transform.position += dir * speed * Time.deltaTime;
                FaceTowards(position);
            }
        }

        /// <summary>Tanımdaki hız; oyuncuya göre ayarlıysa oyuncunun yürüme hızı × oran.</summary>
        private float BaseSpeed()
        {
            if (definition.speedRelativeToPlayer > 0f && PlayerRoot.Instance != null && PlayerRoot.Instance.Motor != null)
            {
                return PlayerRoot.Instance.Motor.WalkSpeed * definition.speedRelativeToPlayer;
            }
            return definition.moveSpeed;
        }

        public void StopMoving()
        {
            if (agent != null && agent.enabled && agent.isOnNavMesh) agent.isStopped = true;
        }

        public void FaceTowards(Vector3 position)
        {
            Vector3 dir = FlatDirectionTo(position);
            if (dir.sqrMagnitude < 0.001f) return;
            float turn = definition != null ? definition.turnSpeed : 720f;
            transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(dir, Vector3.up), turn * Time.deltaTime);
        }

        public float FlatDistanceTo(Vector3 position)
        {
            Vector3 d = position - transform.position;
            d.y = 0f;
            return d.magnitude;
        }

        public Vector3 FlatDirectionTo(Vector3 position)
        {
            Vector3 d = position - transform.position;
            d.y = 0f;
            return d.sqrMagnitude > 0.0001f ? d.normalized : transform.forward;
        }

        // ---------------------------------------------------------------- Saldırı

        private void TryStartAttack(PlayerRoot player)
        {
            if (definition.attacks == null) return;

            float distance = FlatDistanceTo(player.transform.position);
            for (int i = 0; i < definition.attacks.Length; i++)
            {
                EnemyAttack attack = definition.attacks[i];
                if (attack == null || cooldowns[i] > 0f || !attack.InRange(distance)) continue;
                if (attack.requiresLineOfSight && !HasLineOfSight(player)) continue;

                // Saldırı sırası: yer yoksa bekler (kendini patlatanlar hariç)
                bool queued = !(attack is GroundAreaAttack area && area.killSelf);
                bool isRanged = !(attack is MeleeAttack);
                if (queued && !EnemyCoordinator.CanAttack(this, isRanged)) return;
                if (queued) EnemyCoordinator.Begin(this, isRanged);

                attackRoutine = StartCoroutine(RunAttack(i, attack, player));
                return;
            }
        }

        private IEnumerator RunAttack(int index, EnemyAttack attack, PlayerRoot player)
        {
            state = State.Attacking;
            attackIndex = index;
            yield return attack.Perform(this, player);
            EnemyCoordinator.End(this);
            attackRoutine = null;
            attackIndex = -1;
            if (state == State.Dead) yield break;

            SetWindup(0f, 0f);
            cooldowns[index] = attack.cooldown;
            recoverTimer = attack.recoverTime;
            state = State.Recovering;
        }

        /// <summary>Arada duvar var mı? (Diğer düşmanlar görüşü kapatmaz.)</summary>
        public bool HasLineOfSight(PlayerRoot player)
        {
            Vector3 from = ChestPosition;
            Vector3 to = player.transform.position + Vector3.up * 1.2f;
            Vector3 dir = to - from;

            RaycastHit[] hits = Physics.RaycastAll(from, dir.normalized, dir.magnitude, ~0, QueryTriggerInteraction.Ignore);
            System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
            foreach (RaycastHit hit in hits)
            {
                if (hit.collider.GetComponentInParent<EnemyController>() != null) continue;
                return hit.collider.GetComponentInParent<PlayerRoot>() != null;
            }
            return true;
        }

        /// <summary>Saldırıların oluşturduğu uyarılar; düşman ölürse otomatik silinir.</summary>
        public void RegisterTelegraph(Telegraph telegraph)
        {
            if (telegraph != null) activeTelegraphs.Add(telegraph);
        }

        /// <summary>Bu düşmanın yerdeki bütün uyarılarını siler (boss aşama geçişi, ölüm).</summary>
        public void CancelTelegraphs()
        {
            foreach (Telegraph t in activeTelegraphs) if (t != null) Destroy(t.gameObject);
            activeTelegraphs.Clear();
        }

        // ---------------------------------------------------------------- Görsel geri bildirim

        /// <summary>Uyarı rengi (0-1) ve şişme miktarı. Saldırılar uyarı sırasında çağırır.</summary>
        public void SetWindup(float amount, float swell)
        {
            windupAmount = amount;
            if (visualRoot != null) visualRoot.localScale = visualBaseScale * (1f + swell * amount);
        }

        private void UpdateColors()
        {
            if (flashTimer > 0f)
            {
                flashTimer -= Time.deltaTime;
                SetColor(hitFlashColor, 1f);
            }
            else
            {
                SetColor(windupColor, windupAmount);
            }
        }

        private void SetColor(Color color, float amount)
        {
            for (int i = 0; i < bodyRenderers.Length; i++)
            {
                if (bodyRenderers[i] == null) continue;
                bodyRenderers[i].GetPropertyBlock(block);
                block.SetColor(BaseColorId, Color.Lerp(originalColors[i], color, amount));
                bodyRenderers[i].SetPropertyBlock(block);
            }
        }

        private void OnDamaged(DamageInfo info)
        {
            flashTimer = 0.08f;
            if (state == State.Dead || definition == null) return;

            // Sadece oyuncunun vuruşları sendeletir (patlamalar vb. değil)
            PlayerRoot player = info.Source != null ? info.Source.GetComponentInParent<PlayerRoot>() : null;
            if (player == null) return;

            float resist = Mathf.Clamp01(definition.staggerResistance + (IsElite ? 0.5f : 0f));
            if (resist >= 1f) return;
            float strength = 1f - resist;

            // Kritik vuruş saldırı hazırlığını böler: oyuncunun becerisi ödüllendirilir
            if (info.IsCritical && criticalInterrupts && state == State.Attacking)
            {
                InterruptAttack();
                DamageNumbers.Show(transform.position + Vector3.up * 2.6f, "BÖLÜNDÜ", UITextKey.Hint, 1.1f, 45f);
            }

            // Saldırı hazırlığındaki düşman (bölünmediyse) itilmez; uyarıyı okuyan oyuncu adil davranış görür
            if (state == State.Attacking) return;

            Vector3 away = transform.position - player.transform.position;
            away.y = 0f;
            away = away.sqrMagnitude > 0.001f ? away.normalized : -transform.forward;

            float distance = (info.IsCritical ? criticalKnockback : knockback) * strength;
            float duration = (info.IsCritical ? criticalStaggerTime : staggerTime) * strength;
            staggerTimer = Mathf.Max(staggerTimer, duration);
            // Mesafenin büyük kısmı ilk anlarda alınır (üstel yavaşlama ile toplam ≈ distance)
            knockVelocity = away * distance * 12f;
        }

        /// <summary>Devam eden saldırıyı keser: uyarı silinir, düşman kısa süre toparlanır.</summary>
        private void InterruptAttack()
        {
            if (attackRoutine != null) StopCoroutine(attackRoutine);
            attackRoutine = null;
            EnemyCoordinator.End(this);
            CancelTelegraphs();
            SetWindup(0f, 0f);
            windupAmount = 0f;
            if (attackIndex >= 0 && attackIndex < cooldowns.Length && definition.attacks[attackIndex] != null)
            {
                cooldowns[attackIndex] = definition.attacks[attackIndex].cooldown;
            }
            attackIndex = -1;
            recoverTimer = 0.6f;
            state = State.Recovering;
        }

        // ---------------------------------------------------------------- Ölüm

        /// <summary>Düşmanı öldürür. reward = false ise Kırıntı düşmez (örn. kendini patlatan düşman).</summary>
        public void Kill(bool reward)
        {
            if (state == State.Dead) return;
            rewardOnDeath = reward;
            health.TakeDamage(new DamageInfo(Mathf.Max(1, health.Current), transform.position, gameObject));
        }

        private void OnDied()
        {
            state = State.Dead;
            Active.Remove(this);
            EnemyCoordinator.End(this);
            StopAllCoroutines();
            CancelTelegraphs();
            SetWindup(0f, 0f);
            windupAmount = 0f;
            SetColor(Color.clear, 0f);

            StopMoving();
            agent.enabled = false;
            foreach (Collider c in GetComponentsInChildren<Collider>()) c.enabled = false;

            if (definition != null && definition.deathEffects != null)
            {
                foreach (EnemyDeathEffect effect in definition.deathEffects) if (effect != null) effect.Trigger(this);
            }

            Killed?.Invoke(this);
            BrokenDice.Audio.SoundManager.Play(BrokenDice.Audio.SoundId.DusmanOlum, transform.position);
            if (!IsMinion) RunStats.EnemyKilled();

            if (rewardOnDeath) DropCurrency();
            StartCoroutine(ShrinkAndDestroy());
        }

        private void DropCurrency()
        {
            CombatAssets assets = CombatAssets.Instance;
            if (definition == null || assets == null || assets.currencyPrefab == null) return;

            int count = Mathf.RoundToInt(UnityEngine.Random.Range(definition.minCurrency, definition.maxCurrency + 1) * CurrencyMultiplier);
            for (int i = 0; i < count; i++)
            {
                CurrencyPickup pickup = Instantiate(assets.currencyPrefab);
                pickup.Scatter(transform.position, 1.2f);
            }
        }

        private IEnumerator ShrinkAndDestroy()
        {
            Vector3 start = transform.localScale;
            float t = 0f;
            while (t < 1f)
            {
                t += Time.deltaTime / 0.35f;
                transform.localScale = Vector3.Lerp(start, Vector3.zero, t);
                yield return null;
            }
            Destroy(gameObject);
        }
    }
}
