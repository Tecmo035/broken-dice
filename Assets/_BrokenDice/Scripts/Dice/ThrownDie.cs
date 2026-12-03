using System.Collections.Generic;
using BrokenDice.CameraSystem;
using BrokenDice.Combat;
using BrokenDice.UI;
using UnityEngine;

namespace BrokenDice.Dice
{
    /// <summary>Bir zarın o anki durumu.</summary>
    public enum DieState
    {
        InHand,     // Elde, atılmaya hazır
        Outbound,   // İleri uçuyor
        Spinning,   // Düşmanın (ya da duvarın) üstünde dönüyor, sonuç bekleniyor
        Returning,  // Sahibine geri dönüyor
    }

    /// <summary>Zar kombinasyonu türleri (görsel efekt ve geri bildirim olayları için).</summary>
    public enum DiceComboType
    {
        Pair,       // ÇİFT
        Straight,   // SERİ
        Triple,     // ÜÇLÜ
    }

    /// <summary>
    /// Fırlatılan tek bir zar.
    /// Akış: ileri uçar → düşmana değince tepesinde döner → sonuç gelir, hasar verir → bumerang gibi geri döner → yakalanır.
    /// Duvara çarparsa orada kısa süre dönüp sonucunu atar (hasar yok) ve geri döner.
    /// Iskalayan zar dönüş yolunda ilk değdiği düşmanda bir kez durup normal sonuç atar (ikinci şans).
    /// Kalkana çarpan zar yana seker, sonra sahibine dönmeye devam eder.
    /// </summary>
    public class ThrownDie : MonoBehaviour
    {
        [Header("Uçuş")]
        [SerializeField, Tooltip("İleri uçuş hızı (birim/sn).")] private float throwSpeed = 20f;
        [SerializeField, Tooltip("Hiçbir şeye çarpmazsa gideceği en uzak mesafe.")] private float range = 12f;
        [SerializeField, Tooltip("Çarpışma yarıçapı.")] private float hitRadius = 0.35f;
        [SerializeField, Tooltip("Üst yüzeyi bu yükseklikten alçak engeller (yarım duvar, alçak siper) zarı durdurmaz; zar üstünden geçer.")] private float lowCoverHeight = 1.25f;
        [SerializeField, Tooltip("Dönüşün başladığı hız (kısa bir duraklayıp geri gelme hissi).")] private float returnStartSpeed = 14f;
        [SerializeField, Tooltip("Dönüşün ulaşabileceği en yüksek hız (oyuncunun yürüme hızının ~4 katı).")] private float returnSpeed = 26f;
        [SerializeField, Tooltip("Dönüşte saniyede eklenen hız.")] private float returnAcceleration = 20f;
        [SerializeField, Tooltip("Oyuncuya bu kadar yaklaşınca yakalanır.")] private float catchRadius = 1f;

        [Header("Kol: zar mıknatısı")]
        [SerializeField, Tooltip("Nişan yardımının hedefine doğru dönme hızı (derece/sn). 0 = kapalı.")] private float homingTurnRate = 260f;
        [SerializeField, Tooltip("Hedef bu açıdan fazla saparsa zar kıvrılmayı bırakır.")] private float homingMaxAngle = 50f;

        [Header("Çarpma hasarı (her vuruşta, sonuç beklenmeden)")]
        [SerializeField, Tooltip("Zar düşmana değdiği an verdiği küçük hasar. Asıl hasar sonuç gelince ikinci darbe olarak gelir.")] private float hitImpactDamage = 3f;
        [SerializeField, Tooltip("Güç bonusunun normal çarpma hasarına geçen oranı.")] private float hitImpactStrengthScale = 0.25f;
        [SerializeField] private float hitImpactHitStop = 0.025f;

        [Header("Davranış Lütufları")]
        [SerializeField, Tooltip("Seken Zar: sekebileceği en uzak düşman.")] private float ricochetRange = 4.5f;
        [SerializeField, Tooltip("Seken Zar: her sekmede hasar çarpanı.")] private float ricochetDamage = 0.6f;
        [SerializeField, Tooltip("Zehirli Kemik: zehir süresi.")] private float poisonDuration = 3f;
        [SerializeField, Tooltip("Dönen Bıçak: etki yarıçapı.")] private float spinAuraRadius = 2.2f;
        [SerializeField, Tooltip("Dönen Bıçak: vuruş aralığı.")] private float spinAuraInterval = 0.3f;

        [Header("Zar kombinasyonları")]
        [SerializeField, Tooltip("ÇİFT patlama yarıçapı.")] private float comboPairRadius = 2.5f;
        [SerializeField, Tooltip("ÜÇLÜ patlama yarıçapı.")] private float comboTripleRadius = 3.6f;

        [Header("Ağır saldırı (alev izi)")]
        [SerializeField, Tooltip("3 zarlık ağır atışta zarın arkasındaki alev izinin süresi (sn).")] private float flameTrailTime = 0.28f;
        [SerializeField, Tooltip("Alev izinin başlangıç genişliği.")] private float flameTrailWidth = 0.55f;
        [SerializeField, Tooltip("Alev izinin baş rengi.")] private Color flameHeadColor = new Color(1f, 0.95f, 0.55f, 1f);
        [SerializeField, Tooltip("Alev izinin orta rengi.")] private Color flameMidColor = new Color(1f, 0.45f, 0.1f, 0.85f);
        [SerializeField, Tooltip("Alev izinin kuyruk rengi.")] private Color flameTailColor = new Color(0.6f, 0.08f, 0.02f, 0f);

        [Header("Geri çağırma")]
        [SerializeField, Tooltip("Çağrılan zarın dönüş hızı çarpanı.")] private float recallSpeedMultiplier = 1.5f;

        [Header("Dash-atış: çarpma hasarı")]
        [SerializeField, Tooltip("Dash sırasında atılan zarın değdiği an verdiği kesin hasar (zar sonucundan bağımsız).")] private float impactDamage = 6f;
        [SerializeField, Tooltip("Güç bonusunun çarpma hasarına geçen oranı.")] private float impactStrengthScale = 0.5f;

        [Header("Kalkandan sekme")]
        [SerializeField, Tooltip("Kalkana çarpan zarın yana sekerek gittiği mesafe (birim).")] private float deflectDistance = 1.5f;
        [SerializeField, Tooltip("Yana sekmenin süresi (sn). Bitince zar sahibine dönmeye devam eder.")] private float deflectDuration = 0.15f;
        [SerializeField, Tooltip("Sekme yönüne eklenen en fazla rastgele sapma (derece, ±).")] private float deflectAngleJitter = 15f;
        [SerializeField, Tooltip("İleri giderken kalkana çarpıp seken zar, dönüş yolunda bir düşmanda durup sonuç atma (ikinci şans) hakkı kazanır mı?")] private bool outboundDeflectSecondChance = true;

        [Header("Dönme ve sonuç")]
        [SerializeField, Tooltip("Düşman üstünde dönme süresi (Zekâ ile kısalır).")] private float spinDuration = 0.8f;
        [SerializeField, Tooltip("Duvara çarpınca dönme süresi.")] private float wallSpinDuration = 0.3f;
        [SerializeField, Tooltip("Düşmanın pivotundan ne kadar yukarıda döner.")] private float hoverHeight = 2.4f;
        [SerializeField, Tooltip("Hareket eden düşmanı takip etme sertliği.")] private float followSharpness = 18f;
        [SerializeField, Tooltip("Dönerken görselin dönüş hızı (derece/sn).")] private float spinSpeed = 1080f;

        [Header("Vuruş hissi")]
        [SerializeField] private float normalShake = 0.15f;
        [SerializeField] private float normalShakeTime = 0.1f;
        [SerializeField] private float criticalShake = 0.65f;
        [SerializeField] private float criticalShakeTime = 0.3f;
        [SerializeField] private float normalHitStop = 0.04f;
        [SerializeField] private float criticalHitStop = 0.11f;

        [Header("Görsel")]
        [SerializeField, Tooltip("Dönen görsel (model). Boşsa nesnenin kendisi döner.")] private Transform visual;
        [SerializeField, Tooltip("Kütüphanede model yoksa gösterilecek yedek küp. Boşsa visual üzerindeki MeshRenderer kullanılır.")] private GameObject fallbackVisual;
        [SerializeField, Tooltip("Yüz sayısına göre zar modelleri ve rakam yönleri kütüphanesi.")] private DiceVisualLibrary visualLibrary;
        [SerializeField, Min(0f), Tooltip("Sonuç gelince zarın rakamı kameraya döndürme süresi (sn).")] private float resultTurnDuration = 0.15f;
        [SerializeField, Min(0f), Tooltip("Sonucun kameraya dönük kalma süresi (sn; dönüş süresi dahil).")] private float resultDisplayDuration = 0.35f;
        [SerializeField, Min(0f), Tooltip("Sonuç gösterilirken zarın düşman can barının üstünde bırakacağı boşluk (birim).")] private float resultHealthBarClearance = 0.3f;

        private const float PendingDamageArrivalDistance = 0.05f;
        private const float PendingDamageMaxExtraDelay = 0.1f;

        private static readonly RaycastHit[] Hits = new RaycastHit[16];
        private static readonly Collider[] ReturnHits = new Collider[16];
        private static readonly RaycastHit[] SightHits = new RaycastHit[16];

        private DiceHand owner;
        private Vector3 direction;
        private float travelled;
        private float timer;
        private float currentSpinDuration;
        private IDamageable target;
        private Transform targetTransform;
        private BrokenDice.Enemies.EnemyController targetEnemy;
        private Vector3 hoverOffset;
        private float currentReturnSpeed;
        private bool spinningOnWall;
        private float holdTimer;
        private float revealTimer;
        private bool pendingBounce;
        private bool pendingReturnStrikes;
        private Transform homingTarget;
        private bool impactThrow;
        private int bouncesLeft;
        private float damageScale = 1f;
        private float auraTimer;
        private bool recalled;
        private bool resolvingGroup;
        private bool returnStrikes;     // Dönüşte ilk değdiği düşmanda durup sonuç atma (ikinci şans) hakkı
        private float heavyRangeMultiplier = 1f;   // Ağır atış: menzil çarpanı
        private float heavySplashRadius;           // Ağır atış: sonuç hasarının etrafa yayıldığı yarıçap (0 = yok)
        private TrailRenderer flameTrail;          // 3 zarlık ağır atışın alev izi (ilk kullanımda oluşturulur)
        private IDamageable returnSkip; // Bu dönüşte zarı sektiren kalkanlı düşman: ona tekrar takılmaz
        private float deflectTimer;     // > 0 iken zar kalkandan yana sekiyor
        private Vector3 deflectDir;
        private float deflectSpeed;

        // Görsel model ve sonuç yönelimi durumu
        private int faces = 6;
        private int appliedVisualFaces = -1;
        private GameObject activeVisualModel;
        private MeshRenderer legacyVisualRenderer;
        private Vector3 legacyVisualScale = Vector3.one;
        private bool visualCached;
        private DiceVisualLibrary subscribedLibrary;
        private float baseModelScale = 1f;
        private float resultModelScale = 1f;
        private float currentResultScaleT;
        private bool showingResult;
        private float resultTurnElapsed;
        private Quaternion resultStartRotation;
        private Quaternion resultTargetRotation;
        private Vector3 currentResultLocalFaceDir;
        private bool hasResultFaceOrientation;
        private Transform cachedCamera;
        private readonly List<Vector3> comboEventPositions = new List<Vector3>(5);

        // Sonuç yüzü kameraya dönüp hedef konuma varınca gösterilecek bekleyen hasar sayısı
        private bool hasPendingDamage;
        private int pendingDamageAmount;
        private bool pendingDamageCritical;
        private Transform pendingDamageTarget;
        private float pendingDamageElapsed;

        /// <summary>Zar fırlatıldığında tetiklenir (dash-atışı mı).</summary>
        public event System.Action<bool> Launched;

        /// <summary>Zar bir düşmana veya duvara çarptığında tetiklenir (çarpma noktası, düşman mı).</summary>
        public event System.Action<Vector3, bool> Impacted;

        /// <summary>Zarın sonucu açıldığında tetiklenir (sonuç, yüz sayısı, kritik mi, nokta).</summary>
        public event System.Action<int, int, bool, Vector3> Resolved;

        /// <summary>Zar sahibine dönmeye başladığında tetiklenir.</summary>
        public event System.Action ReturnStarted;

        /// <summary>Zar oyuncu tarafından yakalandığında tetiklenir.</summary>
        public event System.Action Caught;

        /// <summary>Zar kombinasyonu (ÇİFT, SERİ, ÜÇLÜ) tetiklendiğinde çalışır (tür, merkez, zar konumları).</summary>
        public event System.Action<DiceComboType, Vector3, IReadOnlyList<Vector3>> ComboTriggered;

        /// <summary>Zar kalkandan sektiğinde tetiklenir (sekme noktası, sekme yönü).</summary>
        public event System.Action<Vector3, Vector3> Deflected;

        /// <summary>Seken Zar başka bir düşmana atladığında tetiklenir (başlangıç noktası, hedef noktası).</summary>
        public event System.Action<Vector3, Vector3> Bounced;

        /// <summary>Zarın durumu.</summary>
        public DieState State { get; private set; } = DieState.InHand;

        /// <summary>Dönen görsel kök transformu.</summary>
        public Transform VisualRoot => visual != null ? visual : transform;

        /// <summary>Zarın kullandığı görsel kütüphane.</summary>
        public DiceVisualLibrary VisualLibrary => visualLibrary;

        /// <summary>Mevcut dönme aşamasının toplam süresi (sn).</summary>
        public float CurrentSpinDuration => currentSpinDuration;

        /// <summary>Dönme ilerlemesi (0–1). Her kare olay tetiklemez; dinleyen bileşen gerektiğinde hesaplar/okur.</summary>
        public float SpinProgress => State == DieState.Spinning && currentSpinDuration > 0f
            ? Mathf.Clamp01(1f - timer / currentSpinDuration)
            : 0f;

        /// <summary>Zarın yakalandığı el noktası (sahip varsa ThrowOrigin, yoksa zarın konumu).</summary>
        public Vector3 CatchPoint => owner != null ? owner.ThrowOrigin : transform.position;

        /// <summary>Bu zarın yüz sayısı (d6, d8...). Zar Ustası'ndan kalıcı olarak yükseltilir.</summary>
        public int Faces
        {
            get => faces;
            set
            {
                if (faces == value && appliedVisualFaces == value) return;
                faces = value;
                RefreshVisual();
            }
        }

        /// <summary>Son atılan sonuç.</summary>
        public int LastRoll { get; private set; }

        /// <summary>Bu atış ağır saldırı mı (menzil/alan büyütülmüş)?</summary>
        public bool IsHeavy => heavyRangeMultiplier > 1.001f || heavySplashRadius > 0f;

        private float SpeedMultiplier => owner != null && owner.Modifiers != null ? owner.Modifiers.ThrowSpeedMultiplier : 1f;
        private float SpinMultiplier => owner != null && owner.Modifiers != null ? owner.Modifiers.SpinTimeMultiplier * owner.Modifiers.RageSpinMultiplier : 1f;

        private void Awake()
        {
            RefreshVisual();
        }

        private void OnEnable()
        {
            SubscribeVisualLibrary();
            ApplyVisualScale();
        }

        private void OnDisable()
        {
            FlushPendingDamageNumber();
            UnsubscribeVisualLibrary();
        }

        private void OnDestroy()
        {
            FlushPendingDamageNumber();
        }

        /// <summary>Zarı verilen yönde fırlatır.</summary>
        public void Launch(DiceHand hand, Vector3 origin, Vector3 aimDirection, Transform homing = null, bool impact = false)
        {
            FlushPendingDamageNumber();
            recalled = false;
            homingTarget = homing;
            impactThrow = impact;
            damageScale = 1f;
            heavyRangeMultiplier = 1f;
            heavySplashRadius = 0f;
            SetFlame(false);
            bouncesLeft = hand != null && hand.Modifiers != null ? hand.Modifiers.RicochetCount : 0;
            owner = hand;
            aimDirection.y = 0f;
            direction = aimDirection.sqrMagnitude > 0.0001f ? aimDirection.normalized : hand.transform.forward;

            transform.position = origin;
            travelled = 0f;
            holdTimer = 0f;
            ClearResultDisplay();
            target = null;
            targetTransform = null;
            targetEnemy = null;
            State = DieState.Outbound;
            gameObject.SetActive(true);
            BrokenDice.Core.Haptics.Throw();
            Launched?.Invoke(impact);
            BrokenDice.Audio.SoundManager.Play(BrokenDice.Audio.SoundId.ZarAtma, transform.position);
            BrokenDice.Audio.SoundManager.Play(BrokenDice.Audio.SoundId.ZarUcus, transform.position);
        }

        /// <summary>
        /// Ağır saldırı: Launch'tan hemen sonra çağrılır. Menzili büyütür, sonuç hasarını etrafa yayar,
        /// flame açıksa zarın arkasında alev izi bırakır (3 zarlık atış).
        /// </summary>
        public void SetHeavy(float rangeMultiplier, float splashRadius, bool flame)
        {
            heavyRangeMultiplier = Mathf.Max(1f, rangeMultiplier);
            heavySplashRadius = Mathf.Max(0f, splashRadius);
            SetFlame(flame);
        }

        /// <summary>Alev izini açar/kapatır. İz ilk ihtiyaçta oluşturulur (gri kutu: sadece TrailRenderer).</summary>
        private void SetFlame(bool on)
        {
            if (!on)
            {
                if (flameTrail != null) flameTrail.emitting = false;
                return;
            }

            if (flameTrail == null)
            {
                GameObject go = new GameObject("AlevIzi");
                go.transform.SetParent(transform, false);
                flameTrail = go.AddComponent<TrailRenderer>();
                Shader shader = Shader.Find("Sprites/Default");
                if (shader != null) flameTrail.sharedMaterial = new Material(shader) { name = "Alev İzi" };
                flameTrail.time = flameTrailTime;
                flameTrail.minVertexDistance = 0.1f;
                flameTrail.widthCurve = new AnimationCurve(new Keyframe(0f, flameTrailWidth), new Keyframe(1f, 0f));
                flameTrail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                flameTrail.receiveShadows = false;
                flameTrail.colorGradient = FlameGradient();
            }
            flameTrail.Clear();
            flameTrail.emitting = true;
        }

        private Gradient FlameGradient()
        {
            Gradient g = new Gradient();
            g.SetKeys(
                new[] { new GradientColorKey(flameHeadColor, 0f), new GradientColorKey(flameMidColor, 0.35f), new GradientColorKey(flameTailColor, 1f) },
                new[] { new GradientAlphaKey(flameHeadColor.a, 0f), new GradientAlphaKey(flameMidColor.a, 0.35f), new GradientAlphaKey(flameTailColor.a, 1f) });
            return g;
        }

        /// <summary>Zarı ele geri koyar (görünmez olur).</summary>
        public void Stow()
        {
            SetFlame(false);
            State = DieState.InHand;
            recalled = false;
            currentSpinDuration = 0f;
            holdTimer = 0f;
            ClearResultDisplay();
            target = null;
            targetTransform = null;
            targetEnemy = null;
            gameObject.SetActive(false);
        }

        /// <summary>Zar oyuncu tarafından yakalandığında DiceHand tarafından çağrılır.</summary>
        internal void NotifyCaught()
        {
            Caught?.Invoke();
        }

        private void Update()
        {
            float dt = Time.deltaTime;

            switch (State)
            {
                case DieState.Outbound: UpdateOutbound(dt); break;
                case DieState.Spinning: UpdateSpin(dt); break;
                case DieState.Returning: UpdateReturn(dt); break;
            }

            // Görsel dönüş: sonuç gösterilirken rakam kameraya döner ve sabit kalır; uçarken/dönerken yuvarlanır
            Transform v = visual != null ? visual : transform;
            if (showingResult)
            {
                UpdateResultRotation(v, dt);
            }
            else
            {
                float speed = State == DieState.Spinning ? spinSpeed : 720f;
                v.Rotate(new Vector3(0.7f, 1f, 0.3f), speed * dt, Space.Self);
            }

            UpdatePendingDamageNumber(dt);
        }

        // ---------------------------------------------------------------- Uçuş

        private void UpdateOutbound(float dt)
        {
            SteerTowardsTarget(dt);
            float step = throwSpeed * SpeedMultiplier * dt;

            if (CastForward(direction, step, false, out RaycastHit hit, out IDamageable damageable))
            {
                transform.position += direction * Mathf.Max(0f, hit.distance);

                if (damageable != null)
                {
                    // Kalkan gibi özel durumlar: zar sonuç atmadan yana seker, sonra döner
                    IDieContactHandler contact = hit.collider.GetComponentInParent<IDieContactHandler>();
                    if (contact != null && contact.OnDieContact(direction) == DieContactResult.Deflect)
                    {
                        Transform enemyTransform = damageable is Component dc ? dc.transform : hit.collider.transform;
                        BeginDeflect(damageable, enemyTransform, direction, hit.normal, outboundDeflectSecondChance);
                        return;
                    }
                    BeginSpin(damageable, hit.collider.transform);
                }
                else BeginWallSpin();
                return;
            }

            transform.position += direction * step;
            travelled += step;

            // Iskalama: menzilin sonuna ulaştı, dönüşte ilk değdiği düşmanda durabilir
            if (travelled >= range * heavyRangeMultiplier) BeginReturn(true);
        }

        /// <summary>Kol nişan yardımı: zar seçilen hedefe doğru hafifçe kıvrılır (Hades'teki mıknatıs hissi).</summary>
        private void SteerTowardsTarget(float dt)
        {
            float turnRate = homingTurnRate * BrokenDice.Core.GameSettings.AimAssistFactor;
            if (homingTarget == null || turnRate <= 0f) return;
            if (!homingTarget.gameObject.activeInHierarchy)
            {
                homingTarget = null;
                return;
            }

            Vector3 to = homingTarget.position - transform.position;
            to.y = 0f;
            if (to.sqrMagnitude < 0.01f) return;

            // Hedef çok yana kaçtıysa (ıskalandıysa) zar düz devam eder
            if (Vector3.Angle(direction, to) > homingMaxAngle)
            {
                homingTarget = null;
                return;
            }

            float maxRadians = turnRate * Mathf.Deg2Rad * dt;
            direction = Vector3.RotateTowards(direction, to.normalized, maxRadians, 0f);
            direction.y = 0f;
            direction.Normalize();
        }

        /// <summary>
        /// Verilen yönde ilk engeli bulur (oyuncunun kendisi ve ölü düşmanlar hariç).
        /// wallsOnly: düşmanları tamamen yok sayar, sadece duvarlara bakar (kalkandan sekme sırasında).
        /// </summary>
        private bool CastForward(Vector3 dir, float distance, bool wallsOnly, out RaycastHit best, out IDamageable bestDamageable)
        {
            best = default;
            bestDamageable = null;
            bool found = false;

            int count = Physics.SphereCastNonAlloc(transform.position, hitRadius, dir, Hits, distance, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                Collider col = Hits[i].collider;
                if (col == null) continue;
                if (owner != null && col.GetComponentInParent<DiceHand>() == owner) continue;

                IDamageable damageable = col.GetComponentInParent<IDamageable>();
                if (damageable != null && (wallsOnly || !damageable.IsAlive)) continue;

                // Alçak siper kuralı: zar yarım duvarların üstünden geçer (oyuncu siper arkasından da atış yapabilir)
                if (damageable == null && col.bounds.max.y <= lowCoverHeight) continue;

                if (!found || Hits[i].distance < best.distance)
                {
                    best = Hits[i];
                    bestDamageable = damageable;
                    found = true;
                }
            }

            return found;
        }

        // ---------------------------------------------------------------- Dönme ve sonuç

        private void BeginSpin(IDamageable damageable, Transform hitTransform)
        {
            ClearResultDisplay();
            target = damageable;
            targetTransform = damageable is Component c ? c.transform : hitTransform;
            targetEnemy = targetTransform != null ? targetTransform.GetComponent<BrokenDice.Enemies.EnemyController>() : null;
            spinningOnWall = false;
            homingTarget = null;

            // Her vuruş anında küçük bir darbe verir (dash-atışta büyük); zehir de bu anda bulaşır
            DealImpact(impactThrow);
            ApplyPoison();

            // Çürüme (Yüz Gücü): değdiği yerde zehir alanı kalır
            float rot = owner != null && owner.Modifiers != null ? owner.Modifiers.RotPoolDamage : 0f;
            if (rot > 0f && targetTransform != null) RotZone.Spawn(targetTransform.position, 2f, 3f, rot);

            // Aynı düşmana birden fazla zar gelirse üst üste binmesinler
            Vector2 r = Random.insideUnitCircle * 0.4f;
            hoverOffset = new Vector3(r.x, Random.Range(0f, 0.3f), r.y);

            timer = spinDuration * SpinMultiplier;
            currentSpinDuration = timer;
            State = DieState.Spinning;
            Impacted?.Invoke(transform.position, true);
            BrokenDice.Audio.SoundManager.Play(BrokenDice.Audio.SoundId.DusmanaCarpma, transform.position);
            BrokenDice.Audio.SoundManager.Play(BrokenDice.Audio.SoundId.ZarDonme, transform.position);
        }

        /// <summary>
        /// Çarpma: zar düşmana değdiği an, sonucu beklemeden kesin hasar verir.
        /// Normal atışta küçük (vuruş anı boş geçmesin), dash-atışta büyük ve "ÇARPMA" yazısıyla.
        /// </summary>
        private void DealImpact(bool dash)
        {
            impactThrow = false;
            if (target == null || !target.IsAlive || targetTransform == null) return;

            CombatModifiers m = owner != null ? owner.Modifiers : null;
            float baseDamage = dash ? impactDamage : hitImpactDamage;
            float strengthScale = dash ? impactStrengthScale : hitImpactStrengthScale;
            float amount = baseDamage + (m != null ? m.StrengthBonus * strengthScale : 0f);
            if (m != null) amount *= m.ItemMultiplier * m.BuffMultiplier * m.RageDamageMultiplier;
            int damage = Mathf.Max(1, Mathf.RoundToInt(amount));

            Vector3 point = targetTransform.position + Vector3.up * 1.6f;
            GameObject source = owner != null ? owner.gameObject : gameObject;
            if (target.TakeDamage(new DamageInfo(damage, point, source, false)))
            {
                DamageNumbers.ShowDamage(point, damage, false, targetTransform);
                if (dash)
                {
                    DamageNumbers.Show(point + Vector3.up * 0.5f, "ÇARPMA", UITextKey.Hint, 0.9f, 45f);
                    if (IsometricCameraRig.Main != null) IsometricCameraRig.Main.Shake(normalShake, normalShakeTime);
                    HitStop.Play(normalHitStop);
                }
                else
                {
                    if (IsometricCameraRig.Main != null) IsometricCameraRig.Main.Shake(normalShake * 0.6f, normalShakeTime * 0.7f);
                    HitStop.Play(hitImpactHitStop);
                }
                BrokenDice.Core.Haptics.Hit(false);
            }
        }

        /// <summary>Zehirli Kemik Lütufu: vurulan düşmana zehir bulaştırır.</summary>
        private void ApplyPoison()
        {
            float dps = owner != null && owner.Modifiers != null ? owner.Modifiers.PoisonDamagePerSecond : 0f;
            if (dps <= 0f || targetTransform == null) return;
            BrokenDice.Enemies.EnemyController enemy = targetTransform.GetComponent<BrokenDice.Enemies.EnemyController>();
            if (enemy != null) BrokenDice.Enemies.EnemyStatusEffects.Poison(enemy, dps, poisonDuration);
        }

        /// <summary>Dönen Bıçak Lütufu: düşmanın üstünde dönen zar çevresindekilere aralıklı hasar verir.</summary>
        private void UpdateSpinAura(float dt)
        {
            float damage = owner != null && owner.Modifiers != null ? owner.Modifiers.SpinAuraDamage : 0f;
            if (damage <= 0f || spinningOnWall || targetTransform == null) return;

            auraTimer -= dt;
            if (auraTimer > 0f) return;
            auraTimer = spinAuraInterval;

            Vector3 center = targetTransform.position;
            int amount = Mathf.Max(1, Mathf.RoundToInt(damage));
            bool any = false;
            foreach (BrokenDice.Enemies.EnemyController e in BrokenDice.Enemies.EnemyController.Active.ToArray())
            {
                if (e == null || e.IsDead || e.transform == targetTransform) continue;
                Vector3 d = e.transform.position - center;
                d.y = 0f;
                if (d.magnitude > spinAuraRadius) continue;
                Vector3 point = e.transform.position + Vector3.up * 1.2f;
                if (e.Health.TakeDamage(new DamageInfo(amount, point, gameObject, false)))
                {
                    DamageNumbers.ShowDamage(point, amount, false, e.transform);
                    any = true;
                }
            }
            if (any) RingPulse.Spawn(center, spinAuraRadius, new Color(1f, 0.85f, 0.4f, 0.5f), 0.25f, 0.1f);
        }

        private void BeginWallSpin()
        {
            ClearResultDisplay();
            homingTarget = null;
            impactThrow = false;
            target = null;
            targetTransform = null;
            targetEnemy = null;
            spinningOnWall = true;
            timer = wallSpinDuration * SpinMultiplier;
            currentSpinDuration = timer;
            State = DieState.Spinning;
            Impacted?.Invoke(transform.position, false);
            BrokenDice.Audio.SoundManager.Play(BrokenDice.Audio.SoundId.ZarDonme, transform.position);
        }

        private void UpdateSpin(float dt)
        {
            if (targetTransform != null)
            {
                Vector3 goal = GetSpinGoalPosition();
                transform.position = Vector3.Lerp(transform.position, goal, 1f - Mathf.Exp(-followSharpness * dt));
            }

            if (holdTimer <= 0f && revealTimer <= 0f) UpdateSpinAura(dt);

            // Zar Yutan gibi düşmanlar zarı sonuçtan sonra bir süre tutar
            if (holdTimer > 0f)
            {
                holdTimer -= dt;
                if (holdTimer <= 0f || targetTransform == null || target == null || !target.IsAlive) BeginReturn();
                return;
            }

            // Sonuç gösterimi: rakam kameraya dönük kısa süre bekler, ardından dönüş veya sekme başlar
            if (revealTimer > 0f)
            {
                revealTimer -= dt;
                if (revealTimer <= 0f)
                {
                    if (pendingBounce)
                    {
                        pendingBounce = false;
                        if (TryBounce()) return;
                    }
                    BeginReturn(pendingReturnStrikes);
                }
                return;
            }

            timer -= dt;
            if (timer <= 0f) Resolve();
        }

        /// <summary>
        /// Sonuç anı. Aynı düşmanın üstünde aynı anda dönen başka zarlar varsa hepsi birlikte açılır
        /// ve sonuçlara göre zar kombinasyonu oluşur (ÇİFT / SERİ / ÜÇLÜ).
        /// </summary>
        private void Resolve()
        {
            if (resolvingGroup || spinningOnWall || targetTransform == null || owner == null)
            {
                ResolveSingle();
                return;
            }

            // Aynı hedefte dönen ortaklar (duvarda dönenler, tutulanlar ve sonucu zaten açılanlar hariç)
            List<ThrownDie> group = new List<ThrownDie> { this };
            foreach (ThrownDie d in owner.Dice)
            {
                if (d == null || d == this || d.State != DieState.Spinning || d.spinningOnWall || d.holdTimer > 0f || d.revealTimer > 0f) continue;
                if (d.targetTransform != targetTransform) continue;
                group.Add(d);
            }

            if (group.Count == 1)
            {
                ResolveSingle();
                return;
            }

            Vector3 center = targetTransform.position;
            List<int> rolls = new List<int>();
            int total = 0;
            foreach (ThrownDie d in group) d.resolvingGroup = true;
            foreach (ThrownDie d in group)
            {
                total += d.ResolveSingle();
                rolls.Add(d.LastRoll);
            }
            foreach (ThrownDie d in group) d.resolvingGroup = false;

            EvaluateCombo(group, rolls, total, center);
        }

        /// <summary>
        /// Zar kombinasyonu: aynı anda açılan zarların sonuçları karşılaştırılır.
        ///   ÜÇLÜ (3+ aynı sayı): büyük patlama, toplam hasar kadar alan hasarı, kısa ağır çekim.
        ///   SERİ (3 ardışık sayı, ör. 2-3-4): orta patlama (%60) ve zarlar hızla geri döner.
        ///   ÇİFT (2 aynı sayı): küçük patlama, toplam hasarın yarısı kadar alan hasarı.
        /// </summary>
        private void EvaluateCombo(List<ThrownDie> group, List<int> rolls, int totalDamage, Vector3 center)
        {
            int bestSame = 0;
            foreach (int r in rolls)
            {
                int same = 0;
                foreach (int o in rolls) if (o == r) same++;
                bestSame = Mathf.Max(bestSame, same);
            }

            bool straight = false;
            if (rolls.Count >= 3)
            {
                foreach (int r in rolls)
                {
                    if (rolls.Contains(r + 1) && rolls.Contains(r + 2)) { straight = true; break; }
                }
            }

            int baseDamage = Mathf.Max(totalDamage, 10);
            GameObject source = gameObject;
            Vector3 textPos = center + Vector3.up * 3.2f;

            if (bestSame >= 3)
            {
                DamageNumbers.Show(textPos, "ÜÇLÜ!", UITextKey.DamageCritical, 1.8f, 70f);
                CombatUtility.Explode(center, comboTripleRadius, baseDamage, source, false, null, 0.7f);
                SlowMotion.Play(0.3f, 0.35f);
                BrokenDice.Core.Haptics.Play(0.8f, 1f, 0.3f);
                NotifyComboTriggered(DiceComboType.Triple, center, group, rolls);
            }
            else if (straight)
            {
                DamageNumbers.Show(textPos, "SERİ!", UITextKey.DamageCritical, 1.5f, 65f);
                CombatUtility.Explode(center, comboPairRadius + 0.5f, Mathf.Max(5, Mathf.RoundToInt(baseDamage * 0.6f)), source, false, null, 0.45f);
                foreach (ThrownDie d in group) if (d != null) d.Recall();
                BrokenDice.Core.Haptics.Play(0.5f, 0.8f, 0.2f);
                NotifyComboTriggered(DiceComboType.Straight, center, group, rolls);
            }
            else if (bestSame == 2)
            {
                DamageNumbers.Show(textPos, "ÇİFT!", UITextKey.DamageCritical, 1.3f, 60f);
                CombatUtility.Explode(center, comboPairRadius, Mathf.Max(5, baseDamage / 2), source, false, null, 0.35f);
                BrokenDice.Core.Haptics.Play(0.4f, 0.6f, 0.15f);
                NotifyComboTriggered(DiceComboType.Pair, center, group, rolls);
            }
        }

        /// <summary>Komboya katılan zarların konumlarını sıraya koyup ComboTriggered olayını tetikler.</summary>
        /// <summary>Herhangi bir zar kombinasyonu tetiklendiğinde (öfke barı gibi genel dinleyiciler için).</summary>
        public static event System.Action<DiceComboType> AnyComboTriggered;

        private void NotifyComboTriggered(DiceComboType comboType, Vector3 center, List<ThrownDie> group, List<int> rolls)
        {
            AnyComboTriggered?.Invoke(comboType);
            BrokenDice.Audio.SoundManager.Play(comboType == DiceComboType.Triple ? BrokenDice.Audio.SoundId.KomboUclu
                : comboType == DiceComboType.Straight ? BrokenDice.Audio.SoundId.KomboSeri : BrokenDice.Audio.SoundId.KomboCift, center);
            if (ComboTriggered == null) return;

            comboEventPositions.Clear();
            int count = Mathf.Min(group.Count, rolls.Count);

            if (comboType == DiceComboType.Pair)
            {
                int matchedRoll = -1;
                for (int i = 0; i < count && matchedRoll < 0; i++)
                {
                    int same = 0;
                    for (int j = 0; j < count; j++) if (rolls[j] == rolls[i]) same++;
                    if (same == 2) matchedRoll = rolls[i];
                }

                for (int i = 0; i < count; i++)
                {
                    if (group[i] != null && (matchedRoll < 0 || rolls[i] == matchedRoll))
                    {
                        comboEventPositions.Add(group[i].transform.position);
                    }
                }
            }
            else if (comboType == DiceComboType.Straight)
            {
                int startRoll = -1;
                for (int i = 0; i < count; i++)
                {
                    int r = rolls[i];
                    if (rolls.Contains(r + 1) && rolls.Contains(r + 2))
                    {
                        if (startRoll < 0 || r < startRoll) startRoll = r;
                    }
                }

                if (startRoll >= 0)
                {
                    int stepRoll = startRoll;
                    for (int step = 0; step < count; step++)
                    {
                        bool found = false;
                        for (int i = 0; i < count; i++)
                        {
                            if (group[i] != null && rolls[i] == stepRoll)
                            {
                                comboEventPositions.Add(group[i].transform.position);
                                found = true;
                                break;
                            }
                        }
                        if (!found) break;
                        stepRoll++;
                    }
                }
            }

            if (comboEventPositions.Count == 0)
            {
                for (int i = 0; i < group.Count; i++)
                {
                    if (group[i] != null) comboEventPositions.Add(group[i].transform.position);
                }
            }

            ComboTriggered.Invoke(comboType, center, comboEventPositions);
        }

        /// <summary>Tek zarın sonucunu atar, hasarı uygular ve dönüşü başlatır. Verdiği hasarı döndürür.</summary>
        private int ResolveSingle()
        {
            // Aynı zarda yeni bir çözümleme gelirse önceki bekleyen hasar sayısı kaybolmasın
            FlushPendingDamageNumber();

            int dealt = 0;
            int faces = Mathf.Max(2, Faces);
            LastRoll = Random.Range(1, faces + 1);
            // Kör Talih gibi Lütuflar en düşük atışı yükseltir
            int minRoll = owner != null && owner.Modifiers != null ? owner.Modifiers.MinRoll : 1;
            // Öfke: sonuç en az zarın ortası olur
            if (owner != null && owner.Modifiers != null && owner.Modifiers.RageMinRollFraction > 0f)
                minRoll = Mathf.Max(minRoll, Mathf.CeilToInt(faces * owner.Modifiers.RageMinRollFraction));
            LastRoll = Mathf.Clamp(LastRoll, Mathf.Min(minRoll, faces), faces);
            bool isMax = DamageCalculator.IsCritical(LastRoll, faces, owner != null && owner.Modifiers != null ? owner.Modifiers.CritFaceBonus : 0);

            // Zar modeli varken sonuç yüzünde zaten görünüyor; sadece yedek küpte ek sonuç yazısı gösterilir
            BeginResultDisplay();
            // Sonuç rakamı, zar yüzü kameraya döndüğünde o yüzdeki rakamdan doğar; model yoksa eskisi gibi hemen gösterilir
            if (visualLibrary == null || activeVisualModel == null || !showingResult)
            {
                DamageNumbers.ShowRoll(transform.position + Vector3.up * 0.5f, LastRoll, isMax);
            }
            else
            {
                QueuePendingDamageNumber(LastRoll, isMax, null);
            }

            bool hitAliveTarget = !spinningOnWall && target != null && target.IsAlive && targetTransform != null;
            if (hitAliveTarget)
            {
                int damage = DamageCalculator.Calculate(LastRoll, faces, owner != null ? owner.Modifiers : null, out bool critical);
                // Seken zarın her sekmesi daha az vurur
                if (damageScale < 0.999f) damage = Mathf.Max(1, Mathf.RoundToInt(damage * damageScale));
                Vector3 point = targetTransform.position + Vector3.up * 1.2f;
                GameObject source = owner != null ? owner.gameObject : gameObject;

                // Zırhlı, Sayı Laneti gibi kurallar hasarı değiştirebilir
                string label = null;
                foreach (IDieDamageModifier modifier in targetTransform.GetComponents<IDieDamageModifier>())
                {
                    modifier.ModifyDieDamage(LastRoll, faces, ref damage, ref label);
                }

                if (damage <= 0)
                {
                    DamageNumbers.Show(point, string.IsNullOrEmpty(label) ? "ETKİSİZ" : label, UITextKey.Hint, 1f, 50f);
                }
                else if (target.TakeDamage(new DamageInfo(damage, point, source, critical)))
                {
                    dealt = damage;
                    // Hasar sayısı zarın rakamını kapatmasın diye yana kayarak çıkar
                    DamageNumbers.ShowDamage(point, damage, critical, targetTransform);
                    PlayFeedback(critical);

                    // Ağır atış: sonuç hasarının yarısı çevredeki düşmanlara yayılır
                    if (heavySplashRadius > 0f)
                    {
                        CombatUtility.Explode(targetTransform.position, heavySplashRadius, Mathf.Max(1, damage / 2), source, false, target, 0.2f);
                    }

                    // Patlayan Talih: kritik vuruş etrafa yayılır
                    float blast = owner != null && owner.Modifiers != null ? owner.Modifiers.CritExplosionRadius : 0f;
                    if (critical && blast > 0f)
                    {
                        CombatUtility.Explode(targetTransform.position, blast, Mathf.Max(1, damage / 2), gameObject, false, target, 0f);
                    }

                    // Zincir gücü: vurulan düşman kısa süre yerinde kalır
                    float root = owner != null && owner.Modifiers != null ? owner.Modifiers.RootOnHitSeconds : 0f;
                    if (root > 0f)
                    {
                        BrokenDice.Enemies.EnemyController enemy = targetTransform.GetComponent<BrokenDice.Enemies.EnemyController>();
                        if (enemy != null) enemy.Root(root);
                    }
                }

                Resolved?.Invoke(LastRoll, faces, critical, transform.position);
                BrokenDice.Audio.SoundManager.Play(critical ? BrokenDice.Audio.SoundId.Kritik : BrokenDice.Audio.SoundId.Sonuc, transform.position);

                // Zarı tutan düşman: zar tutulurken gelen rakam kameraya dönük kalır
                IDieHoldHandler holder = targetTransform.GetComponent<IDieHoldHandler>();
                float hold = holder != null && target.IsAlive ? holder.GetHoldTime() : 0f;
                if (hold > 0f)
                {
                    holdTimer = hold;
                    FlushPendingDamageNumber();
                    DamageNumbers.Show(transform.position + Vector3.up * 0.4f, "TUTULDU", UITextKey.Hint, 1f, 40f);
                    return dealt;
                }
            }
            else
            {
                Resolved?.Invoke(LastRoll, faces, false, transform.position);
                BrokenDice.Audio.SoundManager.Play(BrokenDice.Audio.SoundId.Sonuc, transform.position);
            }

            // Sonuç kameraya dönüp kısa süre gösterildikten sonra sekme ya da dönüş başlar
            float displayTime = Mathf.Max(resultDisplayDuration, resultTurnDuration);
            if (showingResult && displayTime > 0f)
            {
                pendingBounce = hitAliveTarget && bouncesLeft > 0;
                pendingReturnStrikes = spinningOnWall;
                revealTimer = displayTime;
                return dealt;
            }

            // Seken Zar: yakındaki başka bir düşmana atlar ve orada yeniden atılır
            if (hitAliveTarget && TryBounce()) return dealt;

            // Duvara çarpıp dönen zar ıskalamış sayılır, dönüşte ilk değdiği düşmanda durabilir.
            // Düşmana isabet eden zarın (ikinci şans isabeti dahil) dönüşü normaldir.
            BeginReturn(spinningOnWall);
            return dealt;
        }

        private bool TryBounce()
        {
            if (bouncesLeft <= 0) return false;
            BrokenDice.Enemies.EnemyController next = CombatUtility.NearestEnemy(transform.position, ricochetRange, targetTransform);
            if (next == null) return false;

            Vector3 fromPos = transform.position;
            bouncesLeft--;
            damageScale *= ricochetDamage;
            // Zar yeni hedefin üstüne süzülerek atlar (dönme konumuna doğru takip eder)
            BeginSpin(next.Health, next.transform);
            Vector3 toPos = next.transform.position + Vector3.up * hoverHeight + hoverOffset;
            Bounced?.Invoke(fromPos, toPos);
            return true;
        }

        private void PlayFeedback(bool critical)
        {
            if (IsometricCameraRig.Main != null)
            {
                IsometricCameraRig.Main.Shake(critical ? criticalShake : normalShake, critical ? criticalShakeTime : normalShakeTime);
            }
            HitStop.Play(critical ? criticalHitStop : normalHitStop);
            BrokenDice.Core.Haptics.Hit(critical);
        }

        // ---------------------------------------------------------------- Görsel ve sonuç yönelimi

        /// <summary>Yüz sayısına göre visual altındaki zar modelini kütüphaneden yükler; yoksa gri küp kalır.</summary>
        private void RefreshVisual()
        {
            appliedVisualFaces = faces;
            if (isActiveAndEnabled) SubscribeVisualLibrary();
            if (visual == null) return;

            if (!visualCached)
            {
                visualCached = true;
                legacyVisualRenderer = visual.GetComponent<MeshRenderer>();
                legacyVisualScale = visual.localScale;
            }

            if (activeVisualModel != null)
            {
                if (Application.isPlaying) Destroy(activeVisualModel);
                else DestroyImmediate(activeVisualModel);
                activeVisualModel = null;
            }

            if (visualLibrary != null && visualLibrary.TryGetEntry(faces, out DiceVisualEntry entry) && entry.ModelPrefab != null)
            {
                if (fallbackVisual != null) fallbackVisual.SetActive(false);
                if (legacyVisualRenderer != null)
                {
                    legacyVisualRenderer.enabled = false;
                    visual.localScale = Vector3.one;
                }

                activeVisualModel = Instantiate(entry.ModelPrefab, visual, false);
                activeVisualModel.transform.localPosition = Vector3.zero;
                activeVisualModel.transform.localRotation = Quaternion.identity;
                ApplyVisualScale();

                if (entry.Material != null)
                {
                    MeshRenderer[] renderers = activeVisualModel.GetComponentsInChildren<MeshRenderer>(true);
                    for (int i = 0; i < renderers.Length; i++) renderers[i].sharedMaterial = entry.Material;
                }
            }
            else
            {
                if (fallbackVisual != null) fallbackVisual.SetActive(true);
                if (legacyVisualRenderer != null)
                {
                    legacyVisualRenderer.enabled = true;
                    visual.localScale = legacyVisualScale;
                }
            }
        }

        /// <summary>Kütüphanedeki boyut çarpanlarını önbelleğe alır ve aktif zar modelinin yerel ölçeğine uygular.</summary>
        private void ApplyVisualScale()
        {
            baseModelScale = visualLibrary != null ? visualLibrary.GetVisualScale(faces) : 1f;
            resultModelScale = visualLibrary != null ? visualLibrary.GetResultVisualScale(faces) : 1f;

            if (activeVisualModel == null) return;

            float scale = showingResult ? Mathf.Lerp(baseModelScale, resultModelScale, currentResultScaleT) : baseModelScale;
            activeVisualModel.transform.localScale = Vector3.one * scale;
        }

        /// <summary>Sonuç gösterimi sırasındaki önbellekli ölçek geçişini uygular (Update içinde kütüphane okumaz).</summary>
        private void ApplyResultModelScale(float t)
        {
            currentResultScaleT = t;
            if (activeVisualModel == null) return;

            float scale = Mathf.Lerp(baseModelScale, resultModelScale, t);
            activeVisualModel.transform.localScale = Vector3.one * scale;
        }

        private void SubscribeVisualLibrary()
        {
            if (subscribedLibrary == visualLibrary) return;
            UnsubscribeVisualLibrary();
            if (visualLibrary != null)
            {
                visualLibrary.VisualSettingsChanged += OnVisualSettingsChanged;
                subscribedLibrary = visualLibrary;
            }
        }

        private void UnsubscribeVisualLibrary()
        {
            if (subscribedLibrary != null)
            {
                subscribedLibrary.VisualSettingsChanged -= OnVisualSettingsChanged;
                subscribedLibrary = null;
            }
        }

        private void OnVisualSettingsChanged()
        {
            ApplyVisualScale();
        }

        /// <summary>Serbest dönmeyi durdurur ve LastRoll değerinin yönünü kameraya (-kamera ileri yönü) çevirir.</summary>
        private void BeginResultDisplay()
        {
            Transform v = visual != null ? visual : transform;
            if (visualLibrary == null || !visualLibrary.TryGetFaceOrientation(faces, LastRoll, out Vector3 localDir, out Vector3 localUp))
            {
                showingResult = false;
                ApplyResultModelScale(0f);
                return;
            }

            Transform cam = GetCameraTransform();
            if (cam == null)
            {
                showingResult = false;
                ApplyResultModelScale(0f);
                return;
            }

            Vector3 toCamera = -cam.forward;
            Quaternion targetWorldRotation;

            if (localUp.sqrMagnitude > 0.0001f)
            {
                Quaternion localBasis = Quaternion.LookRotation(localDir, localUp);
                Quaternion targetBasis = Quaternion.LookRotation(toCamera, cam.up);
                targetWorldRotation = targetBasis * Quaternion.Inverse(localBasis);
            }
            else
            {
                // D4 gibi köşe tabanlı zarlarda en kısa yay ile ilgili köşeyi kameraya çevir
                Vector3 currentWorldDir = v.rotation * localDir;
                targetWorldRotation = Quaternion.FromToRotation(currentWorldDir, toCamera) * v.rotation;
            }

            Quaternion parentRot = v.parent != null ? v.parent.rotation : Quaternion.identity;
            resultStartRotation = v.localRotation;
            resultTargetRotation = Quaternion.Inverse(parentRot) * targetWorldRotation;
            currentResultLocalFaceDir = localDir;
            hasResultFaceOrientation = true;
            resultTurnElapsed = 0f;
            showingResult = true;

            if (resultTurnDuration <= 0.0001f)
            {
                v.localRotation = resultTargetRotation;
                ApplyResultModelScale(1f);
            }
            else
            {
                ApplyResultModelScale(0f);
            }
        }

        private void UpdateResultRotation(Transform v, float dt)
        {
            if (resultTurnDuration <= 0.0001f)
            {
                v.localRotation = resultTargetRotation;
                ApplyResultModelScale(1f);
                return;
            }

            if (resultTurnElapsed >= resultTurnDuration) return;

            resultTurnElapsed += dt;
            float t = Mathf.Clamp01(resultTurnElapsed / resultTurnDuration);
            float eased = Mathf.SmoothStep(0f, 1f, t);
            v.localRotation = Quaternion.Slerp(resultStartRotation, resultTargetRotation, eased);
            ApplyResultModelScale(eased);
        }

        private void ClearResultDisplay()
        {
            // Sonuç gösteriminden erken çıkılırsa (sekme, dönüş, geri çağırma vb.) bekleyen hasar sayısı kaybolmasın
            FlushPendingDamageNumber();
            showingResult = false;
            hasResultFaceOrientation = false;
            revealTimer = 0f;
            pendingBounce = false;
            pendingReturnStrikes = false;
            resultTurnElapsed = 0f;
            ApplyResultModelScale(0f);
        }

        /// <summary>Zar sonuç konumuna gelince gösterilmek üzere hasar sayısı kaydını beklemeye alır.</summary>
        private void QueuePendingDamageNumber(int amount, bool critical, Transform damageTarget)
        {
            if (hasPendingDamage) FlushPendingDamageNumber();

            hasPendingDamage = true;
            pendingDamageAmount = amount;
            pendingDamageCritical = critical;
            pendingDamageTarget = damageTarget;
            pendingDamageElapsed = 0f;
        }

        /// <summary>
        /// Zar sonuç yüzünü kameraya döndürmeyi bitirip hedef konuma vardığında
        /// (veya en geç resultTurnDuration + 0.1 sn sonra) bekleyen hasar sayısını gösterir.
        /// </summary>
        private void UpdatePendingDamageNumber(float dt)
        {
            if (!hasPendingDamage) return;

            if (!showingResult)
            {
                FlushPendingDamageNumber();
                return;
            }

            pendingDamageElapsed += dt;

            float turnDuration = Mathf.Max(0f, resultTurnDuration);
            bool turnCompleted = turnDuration <= 0.0001f
                || (resultTurnElapsed >= turnDuration && pendingDamageElapsed >= turnDuration);
            if (!turnCompleted) return;

            bool timedOut = pendingDamageElapsed >= turnDuration + PendingDamageMaxExtraDelay;
            bool arrived = targetTransform == null
                || (transform.position - GetSpinGoalPosition()).sqrMagnitude < PendingDamageArrivalDistance * PendingDamageArrivalDistance;

            if (arrived || timedOut)
            {
                FlushPendingDamageNumber();
            }
        }

        /// <summary>Bekleyen hasar sayısı varsa zarın o anki gerçek yüz konumundan ve dönüşünden hemen gösterir.</summary>
        private void FlushPendingDamageNumber()
        {
            if (!hasPendingDamage) return;

            int amount = pendingDamageAmount;
            bool critical = pendingDamageCritical;
            Transform damageTarget = pendingDamageTarget;

            hasPendingDamage = false;
            pendingDamageAmount = 0;
            pendingDamageCritical = false;
            pendingDamageTarget = null;
            pendingDamageElapsed = 0f;

            GetResultFaceDamageSpawn(out Vector3 facePos, out Vector3 faceOffset, out float dieRadius);
            DamageNumbers.ShowRollFromDieFace(facePos, dieRadius, amount, critical);
        }

        /// <summary>
        /// Dönerken mevcut hoverHeight konumunu, sonuç gösterilirken (görünür can barı varsa)
        /// düşmanın can barının üstündeki dünya konumunu döndürür.
        /// </summary>
        private Vector3 GetSpinGoalPosition()
        {
            Vector3 basePos = targetTransform.position + Vector3.up * hoverHeight + hoverOffset;
            if (spinningOnWall) return basePos;

            // Can barı görünür olmasa da düşmanın can barı yüksekliği kullanılır; zar barı hiç kapatmaz
            float barY;
            if (TryGetVisibleTargetHealthBarWorldPosition(out Vector3 barWorldPos)) barY = barWorldPos.y;
            else if (targetEnemy != null) barY = targetTransform.position.y + targetEnemy.HealthBarWorldHeight;
            else return basePos;

            float dieRadius = GetCurrentVisualRadius(showingResult);
            float targetY = DieFacePositionUtility.ComputeAboveHealthBarY(barY, dieRadius, resultHealthBarClearance);
            basePos.y = Mathf.Max(basePos.y, targetY);
            return basePos;
        }

        /// <summary>
        /// Hedef düşmanın görünür bir can barı varsa dünya uzayındaki referans konumunu döndürür.
        /// Can barı yoksa veya gizliyse false döner ve mevcut davranış korunur.
        /// </summary>
        private bool TryGetVisibleTargetHealthBarWorldPosition(out Vector3 barWorldPosition)
        {
            barWorldPosition = Vector3.zero;
            if (targetTransform == null) return false;

            // Normal, elit ve çağrılan düşmanlar: dünya üstündeki görünür EnemyHealthBar
            if (EnemyHealthBars.TryGetVisibleHealthBarWorldPosition(targetTransform, out barWorldPosition))
            {
                return true;
            }

            // Boss ve mini boss: ekran üstü BossHealthBar aktifken düşmanın ölçekli can barı yüksekliği kullanılır
            if (targetEnemy != null && targetEnemy.Definition != null && targetEnemy.Definition.isBoss
                && BossHealthBar.IsShowingFor(targetEnemy.Health))
            {
                barWorldPosition = targetTransform.position + Vector3.up * targetEnemy.HealthBarWorldHeight;
                return true;
            }

            return false;
        }

        /// <summary>Zarın o anki görsel yarıçapı için temel yarıçap ve tüm boyut çarpanlarını toplar.</summary>
        private void GetVisualScaleComponents(
            bool useResultScale,
            out float baseRadius,
            out float visualScale,
            out float sizeMultiplier,
            out float resultScale)
        {
            Transform scaleRef = visual != null ? visual : transform;
            Vector3 lossy = scaleRef.lossyScale;
            float rootScale = Mathf.Max(Mathf.Abs(lossy.x), Mathf.Max(Mathf.Abs(lossy.y), Mathf.Abs(lossy.z)));
            if (rootScale <= 0.0001f) rootScale = 1f;

            baseRadius = DieFacePositionUtility.BaseModelRadius * rootScale;

            if (visualLibrary != null && activeVisualModel != null)
            {
                visualScale = visualLibrary.VisualScale;
                sizeMultiplier = visualLibrary.TryGetEntry(faces, out DiceVisualEntry entry) ? entry.SizeMultiplier : 1f;
                resultScale = useResultScale ? visualLibrary.ResultScale : 1f;
            }
            else
            {
                visualScale = 1f;
                sizeMultiplier = 1f;
                resultScale = 1f;
            }
        }

        private float GetCurrentVisualRadius(bool useResultScale)
        {
            GetVisualScaleComponents(useResultScale, out float baseRadius, out float visualScale, out float sizeMultiplier, out float resultScale);
            return DieFacePositionUtility.ComputeDieRadius(baseRadius, visualScale, sizeMultiplier, resultScale);
        }

        /// <summary>
        /// Hasar sayısının zarın o anki gerçek konumu, dönüşü ve ölçeğinden sonuç yüzündeki
        /// dünya doğuş konumunu ve yarıçapını hesaplar.
        /// </summary>
        private void GetResultFaceDamageSpawn(out Vector3 faceWorldPosition, out Vector3 faceWorldOffset, out float dieRadius)
        {
            Transform v = visual != null ? visual : transform;
            GetVisualScaleComponents(showingResult, out float baseRadius, out float visualScale, out float sizeMultiplier, out float targetResultScale);
            float activeResultScale = showingResult ? Mathf.Lerp(1f, targetResultScale, currentResultScaleT) : 1f;
            dieRadius = DieFacePositionUtility.ComputeDieRadius(baseRadius, visualScale, sizeMultiplier, activeResultScale);

            Vector3 localDir;
            Quaternion worldRot;
            if (hasResultFaceOrientation)
            {
                localDir = currentResultLocalFaceDir;
                worldRot = v.rotation;
            }
            else if (visualLibrary != null && visualLibrary.TryGetFaceDirection(faces, LastRoll, out Vector3 libDir))
            {
                localDir = libDir;
                worldRot = v.rotation;
            }
            else
            {
                // Yedek küp veya kütüphanesiz durum: kameraya bakan ön yüzey
                Transform cam = GetCameraTransform();
                localDir = cam != null ? -cam.forward : Vector3.up;
                worldRot = Quaternion.identity;
            }

            Vector3 dieCenter = v.position;
            faceWorldPosition = DieFacePositionUtility.ComputeFaceWorldPosition(
                dieCenter,
                worldRot,
                localDir,
                baseRadius,
                visualScale,
                sizeMultiplier,
                activeResultScale);
            faceWorldOffset = faceWorldPosition - transform.position;
        }

        private Transform GetCameraTransform()
        {
            if (IsometricCameraRig.Main != null) return IsometricCameraRig.Main.transform;
            if (cachedCamera == null)
            {
                Camera mainCam = Camera.main;
                if (mainCam != null) cachedCamera = mainCam.transform;
            }
            return cachedCamera;
        }

        // ---------------------------------------------------------------- Dönüş

        /// <summary>Dönüşü başlatır. strikes: ıskalayan zar dönüş yolunda ilk değdiği düşmanda bir kez durup sonuç atabilir.</summary>
        private void BeginReturn(bool strikes = false)
        {
            ClearResultDisplay();
            returnStrikes = strikes;
            returnSkip = null;
            deflectTimer = 0f;
            holdTimer = 0f;
            homingTarget = null;
            impactThrow = false;
            target = null;
            targetTransform = null;
            targetEnemy = null;
            currentSpinDuration = 0f;
            currentReturnSpeed = returnStartSpeed * SpeedMultiplier;
            heavyRangeMultiplier = 1f;
            heavySplashRadius = 0f;
            SetFlame(false);
            State = DieState.Returning;
            ReturnStarted?.Invoke();
            BrokenDice.Audio.SoundManager.Play(BrokenDice.Audio.SoundId.GeriCagirma, transform.position);
        }

        /// <summary>
        /// Geri çağırma: zar hızla sahibine döner (hasar vermez).
        /// Dönmekte olan zar sonuç atamadan döner (çağırmanın bedeli). Zar Yutan'ın tuttuğu zar da kurtulur.
        /// </summary>
        public bool Recall()
        {
            if (State == DieState.InHand) return false;
            if (State != DieState.Returning) BeginReturn();
            // Geri çağrılan zar hiçbir düşmanda durmaz, kalkandan sekmez (sekiyorsa sekme kesilir)
            returnStrikes = false;
            deflectTimer = 0f;
            recalled = true;
            currentReturnSpeed = returnSpeed * SpeedMultiplier * recallSpeedMultiplier;
            return true;
        }

        private void UpdateReturn(float dt)
        {
            if (owner == null || !owner.IsAlive)
            {
                Stow();
                return;
            }

            // Kalkandan sekerken düşman kontrolü yok, sadece duvara bakılır
            if (deflectTimer > 0f)
            {
                UpdateDeflect(dt);
                return;
            }

            Vector3 goal = owner.ThrowOrigin;
            float maxSpeed = returnSpeed * SpeedMultiplier * (recalled ? recallSpeedMultiplier : 1f);
            currentReturnSpeed = Mathf.Min(currentReturnSpeed + returnAcceleration * dt, maxSpeed);

            // Geri dönerken engellerden geçer (oyuncu zarını hiç kaybetmesin)
            Vector3 from = transform.position;
            transform.position = Vector3.MoveTowards(transform.position, goal, currentReturnSpeed * dt);

            // Geri çağrılan zar hiçbir şeye takılmaz.
            // Dönüşte kalkan teması SADECE TryStopAlongReturn'de ve sadece returnStrikes true iken (ıskalayan zar) olur;
            // isabet sonrası dönen zar (returnStrikes false) kalkanın içinden geçer. Başka bir temas yolu yoktur.
            if (!recalled && TryStopAlongReturn(from, transform.position)) return;

            if (Vector3.Distance(transform.position, goal) <= catchRadius)
            {
                owner.Catch(this);
            }
        }

        /// <summary>
        /// Sadece ikinci şans hakkı olan (ıskalamış) zar için: bu karede geçtiği yol üzerindeki düşmanları tarar
        /// ve zarın geldiği noktaya en yakın olanı seçer.
        ///   Kalkan karşılarsa: zar yana seker (ikinci şans hakkı korunur).
        ///   Karşılamazsa: zar orada durur, normal isabet akışına girer.
        /// Duvar arkasındaki (alçak siper hariç) düşmanlar yok sayılır. Zar durduysa ya da sektiyse true döner.
        /// </summary>
        private bool TryStopAlongReturn(Vector3 from, Vector3 to)
        {
            // İkinci şans hakkı olmayan zar (normal dönüş) kimseye takılmaz, kalkanın içinden de geçer
            if (!returnStrikes) return false;

            int count = Physics.OverlapCapsuleNonAlloc(from, to, hitRadius, ReturnHits, ~0, QueryTriggerInteraction.Ignore);
            IDamageable best = null;
            Collider bestCol = null;
            float bestSq = float.MaxValue;

            for (int i = 0; i < count; i++)
            {
                Collider col = ReturnHits[i];
                if (col == null) continue;
                if (owner != null && col.GetComponentInParent<DiceHand>() == owner) continue;

                IDamageable damageable = col.GetComponentInParent<IDamageable>();
                if (damageable == null || !damageable.IsAlive || damageable == returnSkip) continue;

                // Zarın geldiği noktaya en yakın düşman seçilir
                Bounds b = col.bounds;
                float sq = (b.ClosestPoint(from) - from).sqrMagnitude;
                if (sq >= bestSq) continue;

                // Duvar arkasındaki düşmana arkadan vurmasın
                if (HasWallBetween(from, b.center)) continue;

                best = damageable;
                bestCol = col;
                bestSq = sq;
            }

            if (best == null) return false;

            Vector3 travel = to - from;
            travel.y = 0f;
            Vector3 travelDir = travel.sqrMagnitude > 0.0001f ? travel.normalized : direction;
            Transform enemyTransform = best is Component c ? c.transform : bestCol.transform;

            // Kalkan: zar yana seker (ikinci şans hakkı olduğu gibi kalır)
            IDieContactHandler contact = bestCol.GetComponentInParent<IDieContactHandler>();
            if (contact != null && contact.OnDieContact(travelDir) == DieContactResult.Deflect)
            {
                Vector3 normal = transform.position - bestCol.bounds.ClosestPoint(transform.position);
                BeginDeflect(best, enemyTransform, travelDir, normal, true);
                return true;
            }

            // İkinci şans: normal isabetle aynı akış. Sonraki dönüş normal olur (ResolveSingle → BeginReturn(false)).
            returnStrikes = false;
            BeginSpin(best, bestCol.transform);
            return true;
        }

        /// <summary>
        /// Kalkandan sekme: "ENGELLENDİ" yazısı, hafif sarsıntı ve kısa hitstop; zar geliş yönünün kalkana göre
        /// yansımasıyla (± rastgele sapma) kısa bir mesafe yana gider, sonra sahibine döner.
        /// O düşmana bu dönüşte tekrar takılmaz. Hem ileri uçuşta hem dönüşte kullanılır.
        /// </summary>
        private void BeginDeflect(IDamageable shieldOwner, Transform shieldTransform, Vector3 travelDir, Vector3 normal, bool secondChance)
        {
            DamageNumbers.Show(transform.position + Vector3.up * 0.4f, "ENGELLENDİ", UITextKey.Hint, 1f, 40f);
            if (IsometricCameraRig.Main != null) IsometricCameraRig.Main.Shake(normalShake * 0.6f, normalShakeTime * 0.7f);
            HitStop.Play(hitImpactHitStop);

            if (State != DieState.Returning) BeginReturn(secondChance);
            else returnStrikes = secondChance;
            returnSkip = shieldOwner;

            travelDir.y = 0f;
            if (travelDir.sqrMagnitude < 0.0001f) travelDir = direction;
            travelDir.Normalize();

            // Normal yoksa düşmandan zara doğru yön kullanılır
            normal.y = 0f;
            if (normal.sqrMagnitude < 0.0001f && shieldTransform != null)
            {
                normal = transform.position - shieldTransform.position;
                normal.y = 0f;
            }
            if (normal.sqrMagnitude < 0.0001f) normal = -travelDir;
            normal.Normalize();

            // Zar zaten kalkandan uzaklaşıyorsa yansıtma, yoluna devam etsin
            Vector3 bounce = Vector3.Dot(travelDir, normal) < 0f ? Vector3.Reflect(travelDir, normal) : travelDir;
            bounce = Quaternion.AngleAxis(Random.Range(-deflectAngleJitter, deflectAngleJitter), Vector3.up) * bounce;
            bounce.y = 0f;
            deflectDir = bounce.sqrMagnitude > 0.0001f ? bounce.normalized : normal;

            deflectTimer = deflectDuration;
            deflectSpeed = deflectDistance / Mathf.Max(0.01f, deflectDuration);
            Deflected?.Invoke(transform.position, deflectDir);
        }

        /// <summary>Yana sekme hareketi. Duvara çarparsa ya da süre biterse sekme biter, normal dönüş devam eder.</summary>
        private void UpdateDeflect(float dt)
        {
            float step = deflectSpeed * dt;
            deflectTimer -= dt;

            if (CastForward(deflectDir, step, true, out RaycastHit hit, out _))
            {
                transform.position += deflectDir * Mathf.Max(0f, hit.distance);
                deflectTimer = 0f;
                return;
            }

            transform.position += deflectDir * step;
        }

        /// <summary>
        /// İki nokta arasında zarı durduracak bir duvar var mı (düşmanlar, oyuncu ve alçak siperler sayılmaz)?
        /// İki yönlü bakılır: dönen zar duvarın içinden geçerken tek yönlü ışın o duvarı görmez.
        /// </summary>
        private bool HasWallBetween(Vector3 a, Vector3 b)
        {
            Vector3 d = b - a;
            float length = d.magnitude;
            if (length < 0.01f) return false;
            d /= length;
            return RayHitsWall(a, d, length) || RayHitsWall(b, -d, length);
        }

        private bool RayHitsWall(Vector3 origin, Vector3 dir, float length)
        {
            int count = Physics.RaycastNonAlloc(origin, dir, SightHits, length, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                Collider col = SightHits[i].collider;
                if (col == null) continue;
                if (owner != null && col.GetComponentInParent<DiceHand>() == owner) continue;
                if (col.GetComponentInParent<IDamageable>() != null) continue;
                if (col.bounds.max.y <= lowCoverHeight) continue;
                return true;
            }
            return false;
        }
    }
}
