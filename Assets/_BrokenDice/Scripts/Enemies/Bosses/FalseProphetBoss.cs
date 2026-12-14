using System;
using System.Collections;
using BrokenDice.CameraSystem;
using BrokenDice.Cinematics;
using BrokenDice.Combat;
using BrokenDice.Player;
using BrokenDice.UI;
using UnityEngine;
using UnityEngine.AI;
using Random = UnityEngine.Random;

namespace BrokenDice.Enemies
{
    /// <summary>
    /// SAHTE PEYGAMBER — Mahzen'in (1-9) bossu. "Hiç kaybetmeyen." İki fazlı:
    ///   Faz 1: hileli zar saldırıları — altın zar yelpazesi, oyuncunun altına düşen ve hep 6 gelen hileli zar, kısa ışınlanma.
    ///   Faz 1'in canı bitince ölmez: dokunulmaz olur, kısa geçiş oynar ve can barı yeniden dolar.
    ///   Faz 2: saldırılar hızlanır; yeni saldırı: oyuncuya kilitlenen zincir hâlinde zar yağmuru.
    ///   Faz 2'de can retreatAt oranına inince savaş biter: Peygamber ölmeden geri çekilir ("Sen henüz bir kuklasın").
    /// Geri çekilince nesne ölüm yolu tetiklenmeden kaldırılır; oda temizlenmiş sayılır. DungeonRun Retreated olayını
    /// dinler ve arena temizlenince 1-9 kaçış sekansını (EscapeSequence) başlatır; bölüm sekansın sonunda biter.
    /// Boss sendelemez (EnemyDefinition.staggerResistance = 1).
    /// </summary>
    [RequireComponent(typeof(EnemyController))]
    public class FalseProphetBoss : MonoBehaviour
    {
        [Header("Akış")]
        [SerializeField, Tooltip("Giriş kartı sırasında bekleme (sn).")] private float introTime = 2.2f;
        [SerializeField, Tooltip("2. faza geçişin süresi (can barı bu sürede dolar).")] private float phaseTransitionTime = 2.4f;
        [SerializeField, Range(0.05f, 0.95f), Tooltip("2. fazda can bu orana inince geri çekilir.")] private float retreatAt = 0.4f;
        [SerializeField] private string phaseTwoText = "HİLE BİTMEDİ";
        [SerializeField] private string retreatText = "Sen henüz bir kuklasın.";
        [SerializeField, Tooltip("2. fazda bekleme ve uyarı sürelerinin çarpanı (küçük = hızlı).")] private float phaseTwoSpeed = 0.7f;

        [Header("Mesafe ve ışınlanma")]
        [SerializeField] private float preferredDistance = 7.5f;
        [SerializeField, Tooltip("Oyuncu bundan yakına gelince ışınlanabilir.")] private float blinkTrigger = 3.5f;
        [SerializeField] private float blinkWindup = 0.45f;
        [SerializeField] private float blinkCooldown = 3.5f;

        [Header("Altın zar yelpazesi")]
        [SerializeField] private EnemyProjectile projectilePrefab;
        [SerializeField] private float projectileSpeed = 13f;
        [SerializeField] private int fanCount = 5;
        [SerializeField] private float fanSpread = 55f;
        [SerializeField] private float fanWindup = 0.75f;
        [SerializeField, Tooltip("2. fazda yelpaze art arda kaç kez atılır.")] private int phaseTwoFanBursts = 2;

        [Header("Hileli zar (hep 6)")]
        [SerializeField] private float loadedRadius = 2.4f;
        [SerializeField] private float loadedWindup = 1f;
        [SerializeField, Tooltip("Düşen zarın görsel boyu.")] private float loadedDieSize = 1.1f;
        [SerializeField, Tooltip("Düşen zar görseli için malzeme (boşsa varsayılan).")] private Material loadedDieMaterial;

        [Header("Zincir zar yağmuru (2. faz)")]
        [SerializeField] private int chainCount = 7;
        [SerializeField] private float chainInterval = 0.28f;
        [SerializeField] private float chainRadius = 1.6f;
        [SerializeField] private float chainWindup = 0.65f;

        [Header("Toparlanma")]
        [SerializeField] private float recoverTime = 0.9f;

        [Header("Renk")]
        [SerializeField] private Color gold = new Color(1f, 0.78f, 0.25f, 0.95f);

        [Header("Giriş sinematiği (1-9)")]
        [SerializeField, Tooltip("Girişte Peygamber, esir Zar Ustası'nı arena duvarına zincirlesin mi?")] private bool pinCaptiveMaster = true;
        [SerializeField, Tooltip("Esir Zar Ustası'nın (gri kutu) rengi.")] private Color captiveColor = new Color(0.78f, 0.75f, 0.68f);
        [SerializeField] private Color crimson = new Color(0.75f, 0.1f, 0.1f, 0.9f);

        private EnemyController controller;
        private Health health;
        private Collider[] colliders;
        private int phase = 1;
        private bool transitioning;
        private bool retreating;
        private bool clamping;
        private float blinkTimer;

        /// <summary>Şu anki faz (1 ya da 2).</summary>
        public int Phase => phase;

        /// <summary>2. faz başladığında (geçiş sinematiği buradan bağlanacak).</summary>
        public static event Action<FalseProphetBoss> PhaseTwoStarted;

        /// <summary>Peygamber geri çekilmeye başladığında (1-9 kaçış sekansı buradan başlayacak).</summary>
        public static event Action<FalseProphetBoss> Retreated;

        /// <summary>Girişte duvara zincirlenen Zar Ustası (gri kutu). Kaçış sinematiği onu kurtarır.</summary>
        public static Transform CaptiveMaster { get; private set; }

        private float Speed => phase >= 2 ? phaseTwoSpeed : 1f;

        private void Awake()
        {
            controller = GetComponent<EnemyController>();
            health = GetComponent<Health>();
            colliders = GetComponentsInChildren<Collider>();
            controller.ExternalControl = true;
            health.ExtraInvulnerability = () => transitioning || retreating;
            health.Damaged += OnHealthDamaged;
            controller.Killed += OnKilled;
        }

        private void Start()
        {
            // Giriş sinematiği: Zar Ustası duvara zincirlenir, kamera Peygamber'e yaklaşır, sonda giriş kartı
            CinematicCast cast = new CinematicCast(transform);
            if (pinCaptiveMaster)
            {
                Vector3 wall = FindWallBehind();
                Transform captive = CreateCaptiveMaster();
                cast.Actor("Ek1", captive).Anchor("Duvar", wall).Anchor(CinematicPlayer.AnchorTarget, wall)
                    .On("ZINCIR_AT", () =>
                    {
                        RingPulse.Spawn(transform.position, 3f, gold, 0.5f, 0.25f);
                        if (IsometricCameraRig.Main != null) IsometricCameraRig.Main.Shake(0.3f, 0.2f);
                    })
                    .On("ZINCIR", () => ChainCaptive(captive));
            }
            CinematicPlayer.PlayBossIntro(CinematicIds.IntroPeygamber, transform, () => ShowBar(new float[0]), cast);
            StartCoroutine(Brain());
        }

        /// <summary>Peygamber'in arkasındaki (oyuncudan uzak yöndeki) duvarın önünde bir nokta.</summary>
        private Vector3 FindWallBehind()
        {
            Vector3 away = -transform.forward;
            PlayerRoot p = PlayerRoot.Instance;
            if (p != null)
            {
                away = transform.position - p.transform.position;
                away.y = 0f;
            }
            away = away.sqrMagnitude > 0.01f ? away.normalized : Vector3.forward;
            Vector3 origin = transform.position + Vector3.up * 1.5f;
            Vector3 wall = Physics.Raycast(origin, away, out RaycastHit hit, 25f, ~0, QueryTriggerInteraction.Ignore)
                ? hit.point - away * 0.7f
                : origin + away * 8f;
            wall.y = transform.position.y + 1.7f;
            return wall;
        }

        /// <summary>Esir Zar Ustası'nı (gri kapsül) Peygamber ile oyuncu arasında oluşturur.</summary>
        private Transform CreateCaptiveMaster()
        {
            if (CaptiveMaster != null) Destroy(CaptiveMaster.gameObject);
            Vector3 toPlayer = transform.forward;
            PlayerRoot p = PlayerRoot.Instance;
            if (p != null)
            {
                toPlayer = p.transform.position - transform.position;
                toPlayer.y = 0f;
                toPlayer = toPlayer.sqrMagnitude > 0.01f ? toPlayer.normalized : transform.forward;
            }
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            go.name = "ZarUstasi_Esir";
            Destroy(go.GetComponent<Collider>());
            go.transform.position = transform.position + toPlayer * 2.5f + Vector3.up * 1.2f;
            go.transform.localScale = new Vector3(0.9f, 1.2f, 0.9f);
            Renderer r = go.GetComponent<Renderer>();
            r.material.color = captiveColor;
            CaptiveMaster = go.transform;
            return go.transform;
        }

        /// <summary>Altın zincirler (çapraz ince silindirler) Zar Ustası'nı duvara yapıştırır.</summary>
        private void ChainCaptive(Transform captive)
        {
            if (captive == null) return;
            RingPulse.Spawn(captive.position, 2f, gold, 0.5f, 0.2f);
            if (IsometricCameraRig.Main != null) IsometricCameraRig.Main.Shake(0.45f, 0.3f);
            float[] angles = { 40f, -40f, 90f };
            foreach (float a in angles)
            {
                GameObject c = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                c.name = "Zincir";
                Destroy(c.GetComponent<Collider>());
                c.transform.SetParent(captive, false);
                c.transform.localPosition = Vector3.zero;
                c.transform.localRotation = Quaternion.Euler(0f, 0f, a);
                c.transform.localScale = new Vector3(0.12f, 0.75f, 0.12f);
                Renderer r = c.GetComponent<Renderer>();
                if (loadedDieMaterial != null) r.sharedMaterial = loadedDieMaterial;
                else r.material.color = gold;
            }
        }

        private void OnDestroy()
        {
            if (health != null) health.Damaged -= OnHealthDamaged;
            if (controller != null) controller.Killed -= OnKilled;
        }

        private void ShowBar(float[] thresholds)
        {
            EnemyDefinition d = controller.Definition;
            string title = d != null && !string.IsNullOrEmpty(d.displayName) ? d.displayName.ToUpperInvariant() : "SAHTE PEYGAMBER";
            string subtitle = d != null ? d.bossSubtitle : "";
            BossHealthBar.Show(health, title, subtitle, thresholds);
        }

        // ---------------------------------------------------------------- Beyin

        private IEnumerator Brain()
        {
            yield return Wait(introTime);

            while (!controller.IsDead && !retreating)
            {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
                // Geliştirici paneli yapay zekâyı dondurduysa saldırılar arasında bekler
                if (EnemyController.DevAIFrozen)
                {
                    controller.StopMoving();
                    yield return null;
                    continue;
                }
#endif
                if (transitioning) { yield return null; continue; }

                yield return Reposition(Random.Range(0.7f, 1.3f) * Speed);
                if (Stopped) yield break;
                if (transitioning) continue;

                yield return ChooseAttack();
                if (Stopped) yield break;
                controller.SetWindup(0f, 0f);
                yield return Wait(recoverTime * Speed);
            }
        }

        private bool Stopped => controller.IsDead || retreating;

        private IEnumerator ChooseAttack()
        {
            float r = Random.value;
            if (phase >= 2)
            {
                if (r < 0.35f) yield return ChainRain();
                else if (r < 0.65f) yield return GoldFan(phaseTwoFanBursts);
                else yield return LoadedDice(2);
            }
            else
            {
                if (r < 0.55f) yield return GoldFan(1);
                else yield return LoadedDice(1);
            }
        }

        // ---------------------------------------------------------------- Faz geçişi ve geri çekilme

        private void OnHealthDamaged(DamageInfo info)
        {
            if (clamping || retreating || controller.IsDead || controller.DiedSilently || health.Max <= 0) return;

            if (phase == 1)
            {
                // 1. fazda ölmez: can bittiyse (ya da bitmek üzereyse) 1'de tutulur ve 2. faza geçilir
                if (health.Current > 0 && !transitioning) return;
                if (health.Current <= 0) ClampHealthTo(1);
                if (!transitioning) StartCoroutine(PhaseTwoTransition());
                return;
            }

            int threshold = Mathf.Max(1, Mathf.RoundToInt(health.Max * retreatAt));
            if (health.Current > threshold) return;
            if (health.Current <= 0) ClampHealthTo(threshold);
            BeginRetreat();
        }

        /// <summary>Canı verilen değere sabitler (Health.Died tetiklenmeden; DiceMasterBoss ile aynı yöntem).</summary>
        private void ClampHealthTo(int value)
        {
            clamping = true;
            health.ResetHealth();
            int damage = Mathf.Max(0, health.Max - Mathf.Max(1, value));
            if (damage > 0) health.TakeDamage(new DamageInfo(damage, transform.position, gameObject));
            clamping = false;
        }

        private IEnumerator PhaseTwoTransition()
        {
            transitioning = true;
            phase = 2;
            controller.StopMoving();
            controller.CancelTelegraphs();
            controller.SetWindup(0f, 0f);

            // Faz geçişi sinematiği: oyun durur, can barı sinematik boyunca gerçek zamanla dolar
            CinematicPlayer.Play(CinematicIds.FazPeygamber, new CinematicCast(transform).Actor("Boss", transform), null);
            if (IsometricCameraRig.Main != null) IsometricCameraRig.Main.Shake(0.6f, 0.5f);
            BrokenDice.Audio.SoundManager.Play(BrokenDice.Audio.SoundId.BossFazGecis, transform.position);
            if (!CinematicPlayer.IsPlaying) SlowMotion.Play(0.3f, 0.4f);
            RingPulse.Spawn(transform.position, 6f, gold, 0.8f, 0.35f);
            DamageNumbers.Show(transform.position + Vector3.up * 4.2f, phaseTwoText, UITextKey.EliteLabel, 2.2f, 40f);
            PhaseTwoStarted?.Invoke(this);

            // Can barı yeniden dolar (geçiş boyunca dokunulmaz); 2. fazın geri çekilme çizgisi işaretlenir
            ShowBarPhaseTwo();
            int start = health.Current;
            float t = 0f;
            float pulse = 0f;
            while (t < phaseTransitionTime && !controller.IsDead)
            {
                float p = t / phaseTransitionTime;
                int target = Mathf.RoundToInt(Mathf.Lerp(start, health.Max, p * p * (3f - 2f * p)));
                if (target > health.Current) health.Heal(target - health.Current);
                controller.SetWindup(Mathf.Sin(p * Mathf.PI) * 0.9f, 0.25f);
                FacePlayer();
                pulse -= CinematicPlayer.DeltaTime;
                if (pulse <= 0f)
                {
                    pulse = 0.35f;
                    RingPulse.Spawn(transform.position, 2.5f, gold, 0.4f, 0.12f);
                }
                t += CinematicPlayer.DeltaTime;
                yield return null;
            }
            if (health.Current < health.Max) health.Heal(health.Max - health.Current);
            controller.SetBaseTint(new Color(1f, 0.75f, 0.2f), 0.35f);
            controller.SetWindup(0f, 0f);
            transitioning = false;
        }

        private void ShowBarPhaseTwo()
        {
            // Giriş kartı tekrar oynamasın diye sadece faz çizgisi değişir (geri çekilme çizgisi)
            BossHealthBar.SetPhaseThresholds(new[] { retreatAt });
        }

        private void BeginRetreat()
        {
            if (retreating) return;
            retreating = true;
            StopAllCoroutines();
            controller.StopMoving();
            controller.CancelTelegraphs();
            controller.SetWindup(0f, 0f);
            if (controller.Agent != null && controller.Agent.enabled) controller.Agent.enabled = false;
            if (colliders != null) foreach (Collider c in colliders) if (c != null) c.enabled = false;
            Retreated?.Invoke(this);
            StartCoroutine(RetreatRoutine());
        }

        private IEnumerator RetreatRoutine()
        {
            DamageNumbers.Show(transform.position + Vector3.up * 4f, retreatText, UITextKey.EliteLabel, 1.6f, 30f);
            RingPulse.Spawn(transform.position, 4f, gold, 0.7f, 0.25f);
            if (IsometricCameraRig.Main != null) IsometricCameraRig.Main.Shake(0.4f, 0.4f);
            BossHealthBar.HideSoon(1.2f);

            yield return new WaitForSeconds(1.4f);

            Vector3 startPos = transform.position;
            Vector3 startScale = transform.localScale;
            float t = 0f;
            const float vanish = 0.9f;
            while (t < vanish)
            {
                float p = t / vanish;
                transform.localScale = Vector3.Lerp(startScale, new Vector3(0f, startScale.y * 1.6f, 0f), p * p);
                transform.position = startPos + Vector3.up * (2.5f * p);
                t += Time.deltaTime;
                yield return null;
            }
            RingPulse.Spawn(startPos, 2f, crimson, 0.5f, 0.2f);

            // Ölüm yolu (ödül, ölüm efekti) tetiklenmeden kaldırılır; oda temizlenmiş sayılır ve bölüm biter
            Destroy(gameObject);
        }

        private void OnKilled(EnemyController self)
        {
            // Sadece geliştirici panelinin zorla öldürmesi gibi dış ölümlerde
            StopAllCoroutines();
            transitioning = false;
            BossHealthBar.HideSoon(1f);
        }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        /// <summary>Geliştirici: 1. fazdaysa hemen 2. faza geçer.</summary>
        public void DevSkipToPhaseTwo()
        {
            if (phase >= 2 || transitioning || retreating) return;
            ClampHealthTo(1);
            StartCoroutine(PhaseTwoTransition());
        }

        /// <summary>Geliştirici: hemen geri çekilir (bölüm biter).</summary>
        public void DevRetreat()
        {
            if (!retreating) BeginRetreat();
        }
#endif

        // ---------------------------------------------------------------- Hareket

        private IEnumerator Reposition(float duration)
        {
            float t = 0f;
            while (t < duration && !Stopped && !transitioning)
            {
                if (blinkTimer > 0f) blinkTimer -= Time.deltaTime;
                PlayerRoot player = PlayerRoot.Instance;
                if (player != null && player.Dice.IsAlive)
                {
                    float d = controller.FlatDistanceTo(player.transform.position);
                    if (d < blinkTrigger && blinkTimer <= 0f)
                    {
                        yield return Blink(player);
                        yield break;
                    }

                    if (controller.IsRooted) controller.StopMoving();
                    else if (d < preferredDistance - 1.5f)
                    {
                        Vector3 goal = transform.position - controller.FlatDirectionTo(player.transform.position) * 3f;
                        if (NavMesh.SamplePosition(goal, out NavMeshHit hit, 2f, NavMesh.AllAreas)) controller.MoveTowards(hit.position, 1f);
                    }
                    else if (d > preferredDistance + 2f) controller.MoveTowards(player.transform.position, 1f);
                    else controller.StopMoving();
                    FacePlayer();
                }
                t += Time.deltaTime;
                yield return null;
            }
            controller.StopMoving();
        }

        /// <summary>Kısa ışınlanma: altın halka gideceği yeri gösterir, sonra Peygamber oraya geçer.</summary>
        private IEnumerator Blink(PlayerRoot player)
        {
            blinkTimer = blinkCooldown * Speed;
            controller.StopMoving();

            Vector3 target = transform.position;
            for (int i = 0; i < 12; i++)
            {
                Vector2 r = Random.insideUnitCircle.normalized * Random.Range(preferredDistance - 1f, preferredDistance + 2f);
                Vector3 candidate = player.transform.position + new Vector3(r.x, 0f, r.y);
                if (NavMesh.SamplePosition(candidate, out NavMeshHit hit, 2f, NavMesh.AllAreas) && Mathf.Abs(hit.position.y - transform.position.y) < 0.5f)
                {
                    target = hit.position;
                    break;
                }
            }

            float windup = blinkWindup * Speed;
            RingPulse.Spawn(transform.position, 1.5f, gold, windup, 0.15f);
            RingPulse.Spawn(target, 1.5f, gold, windup + 0.2f, 0.15f);
            float t = 0f;
            while (t < windup && !Stopped)
            {
                controller.SetWindup(t / windup, -0.3f);
                t += Time.deltaTime;
                yield return null;
            }
            controller.SetWindup(0f, 0f);
            if (Stopped) yield break;

            if (controller.Agent != null && controller.Agent.enabled) controller.Agent.Warp(target);
            else transform.position = target;
            FacePlayer();
        }

        // ---------------------------------------------------------------- Saldırılar

        /// <summary>Altın zar yelpazesi: çizgi uyarısından sonra oyuncuya doğru yelpaze zar mermisi.</summary>
        private IEnumerator GoldFan(int bursts)
        {
            PlayerRoot player = PlayerRoot.Instance;
            if (player == null || projectilePrefab == null) yield break;

            for (int b = 0; b < Mathf.Max(1, bursts) && !Stopped; b++)
            {
                float windup = fanWindup * Speed * (b > 0 ? 0.6f : 1f);
                Vector3 dir = controller.FlatDirectionTo(player.transform.position);
                Telegraph line = Telegraph.Line(transform.position, dir, 12f, 1.1f, windup);
                controller.RegisterTelegraph(line);
                float t = 0f;
                while (t < windup && !Stopped && !transitioning)
                {
                    if (t / windup < 0.7f) dir = controller.FlatDirectionTo(player.transform.position);
                    controller.FaceTowards(transform.position + dir);
                    controller.SetWindup(t / windup, 0.05f);
                    if (line != null) line.SetLine(transform.position, dir);
                    t += Time.deltaTime;
                    yield return null;
                }
                controller.SetWindup(0f, 0f);
                if (line != null) line.Finish();
                if (Stopped || transitioning) yield break;

                // 2. yelpaze yarım aralık kaydırılır (boşluklar kapanır)
                float offset = b % 2 == 1 ? fanSpread / Mathf.Max(1, fanCount - 1) * 0.5f : 0f;
                for (int i = 0; i < fanCount; i++)
                {
                    float angle = fanCount > 1 ? Mathf.Lerp(-fanSpread * 0.5f, fanSpread * 0.5f, i / (float)(fanCount - 1)) : 0f;
                    Fire(Quaternion.Euler(0f, angle + offset, 0f) * dir);
                }
                if (b < bursts - 1) yield return Wait(0.15f);
            }
        }

        /// <summary>Hileli zar: oyuncunun altına çember; gökten bir zar düşer ve hep 6 gelir.</summary>
        private IEnumerator LoadedDice(int count)
        {
            PlayerRoot player = PlayerRoot.Instance;
            if (player == null) yield break;
            controller.StopMoving();
            controller.SetWindup(0.6f, 0.15f);
            for (int i = 0; i < count && !Stopped && !transitioning; i++)
            {
                Vector3 center = player.transform.position;
                if (i > 0)
                {
                    Vector2 r = Random.insideUnitCircle * 3f;
                    center += new Vector3(r.x, 0f, r.y);
                }
                StartCoroutine(DieDrop(center, loadedRadius, loadedWindup * Speed, true, i == 0));
                yield return Wait(0.3f);
            }
            controller.SetWindup(0f, 0f);
            yield return Wait(loadedWindup * Speed * 0.7f);
        }

        /// <summary>Zincir zar yağmuru (2. faz): oyuncunun o anki yerine art arda küçük zarlar düşer.</summary>
        private IEnumerator ChainRain()
        {
            PlayerRoot player = PlayerRoot.Instance;
            if (player == null) yield break;
            controller.StopMoving();
            DamageNumbers.Show(transform.position + Vector3.up * 3.6f, "ZAR YAĞMURU", UITextKey.EliteLabel, 1.3f, 35f);
            controller.SetWindup(0.8f, 0.2f);
            for (int i = 0; i < chainCount && !Stopped && !transitioning; i++)
            {
                if (player == null || !player.Dice.IsAlive) break;
                // Oyuncunun hareket yönüne biraz önden kilitlenir
                Vector3 lead = player.Motor != null ? player.Motor.Velocity * 0.25f : Vector3.zero;
                lead.y = 0f;
                StartCoroutine(DieDrop(player.transform.position + lead, chainRadius, chainWindup * Speed, false, false));
                yield return Wait(chainInterval * Speed);
            }
            controller.SetWindup(0f, 0f);
            yield return Wait(chainWindup * Speed);
        }

        /// <summary>Çember uyarısı + düşen zar görseli. loaded: hep 6 yazısı ve büyük darbe.</summary>
        private IEnumerator DieDrop(Vector3 center, float radius, float windup, bool loaded, bool followFirst)
        {
            PlayerRoot player = PlayerRoot.Instance;
            Telegraph circle = Telegraph.Circle(center, radius, windup);
            controller.RegisterTelegraph(circle);

            // Gri kutu zar: çemberin üstünden düşer
            GameObject die = GameObject.CreatePrimitive(PrimitiveType.Cube);
            die.name = loaded ? "HileliZar" : "YagmurZari";
            Destroy(die.GetComponent<Collider>());
            float size = loaded ? loadedDieSize : loadedDieSize * 0.6f;
            die.transform.localScale = Vector3.one * size;
            Renderer rend = die.GetComponent<Renderer>();
            if (loadedDieMaterial != null) rend.sharedMaterial = loadedDieMaterial;
            float height = 9f;

            float t = 0f;
            while (t < windup)
            {
                if (Stopped) { Cleanup(); yield break; }
                float p = t / windup;
                // Hileli zar ilk üçte birde oyuncuyu takip eder
                if (followFirst && p < 0.35f && player != null) center = player.transform.position;
                if (circle != null) circle.SetCircle(center, radius);
                die.transform.position = center + Vector3.up * (size * 0.5f + height * (1f - p * p));
                die.transform.Rotate(new Vector3(1f, 0.7f, 0.3f), 540f * Time.deltaTime, Space.Self);
                t += Time.deltaTime;
                yield return null;
            }
            if (circle != null) circle.Finish();
            die.transform.position = center + Vector3.up * size * 0.5f;
            die.transform.rotation = Quaternion.identity;

            RingPulse.Spawn(center, radius, loaded ? gold : crimson, 0.35f, loaded ? 0.25f : 0.15f);
            if (IsometricCameraRig.Main != null) IsometricCameraRig.Main.Shake(loaded ? 0.3f : 0.15f, 0.15f);
            if (loaded) DamageNumbers.Show(center + Vector3.up * (size + 0.6f), "6", UITextKey.DamageCritical, 2f, 50f);
            if (PlayerInCircle(center, radius)) HitPlayer();

            Destroy(die, loaded ? 0.8f : 0.3f);
            yield break;

            void Cleanup()
            {
                if (circle != null) circle.Finish();
                if (die != null) Destroy(die);
            }
        }

        // ---------------------------------------------------------------- Yardımcılar

        private void Fire(Vector3 dir)
        {
            Vector3 spawn = controller.ChestPosition + dir * 0.8f;
            EnemyProjectile p = Instantiate(projectilePrefab, spawn, Quaternion.LookRotation(dir));
            p.Launch(dir, projectileSpeed * (phase >= 2 ? 1.15f : 1f), 1, gameObject);
        }

        private IEnumerator Wait(float seconds)
        {
            float t = 0f;
            while (t < seconds && !Stopped)
            {
                if (blinkTimer > 0f) blinkTimer -= Time.deltaTime;
                FacePlayer();
                t += Time.deltaTime;
                yield return null;
            }
        }

        private void FacePlayer()
        {
            PlayerRoot player = PlayerRoot.Instance;
            if (player != null) controller.FaceTowards(player.transform.position);
        }

        private static bool PlayerInCircle(Vector3 center, float radius)
        {
            PlayerRoot player = PlayerRoot.Instance;
            if (player == null) return false;
            Vector3 a = player.transform.position; a.y = 0f;
            Vector3 b = center; b.y = 0f;
            return Vector3.Distance(a, b) <= radius + 0.3f;
        }

        private void HitPlayer()
        {
            PlayerRoot player = PlayerRoot.Instance;
            if (player != null) player.Dice.TakeDamage(new DamageInfo(1, player.transform.position + Vector3.up, gameObject));
        }
    }
}
