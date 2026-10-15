using System.Collections;
using System.Collections.Generic;
using BrokenDice.CameraSystem;
using BrokenDice.Combat;
using BrokenDice.Player;
using BrokenDice.UI;
using UnityEngine;
using UnityEngine.AI;

namespace BrokenDice.Enemies
{
    /// <summary>
    /// ZİNDAN BEKÇİSİ — Mahzen'in bossu. Üç aşamalı:
    ///   1. Aşama (%100–60): Kalkanı önden gelen zarları sektirir; arkasına ya da yanına geçmek gerekir.
    ///      Zincir Savurma (etrafına çember) ve Zincir Fırlatma (uzun çizgi).
    ///   2. Aşama (%60–30): "Zincirler çözüldü": yardıma İskelet Gardiyan çağırır, Zincir Yağmuru ekler
    ///      (oyuncunun çevresine düşen çemberler).
    ///   3. Aşama (%30–0): "Öfke": kalkan kırılır (her yönden vurulur), hızlanır, uyarılar kısalır,
    ///      zıplayıp oyuncunun üstüne çakılır (Yere Vuruş), zinciri iki kez arka arkaya fırlatır.
    /// Aşama geçişlerinde kısa süre hasar almaz ve yerdeki uyarılar silinir. Ölünce çağırdıkları da ölür.
    /// Hareketi ve saldırıları bu beyin yönetir; EnemyController sadece yürütür (ExternalControl).
    /// </summary>
    [RequireComponent(typeof(EnemyController))]
    public class WardenBoss : MonoBehaviour, IDieContactHandler
    {
        [Header("Aşamalar (can oranı)")]
        [SerializeField, Range(0f, 1f)] private float phase2At = 0.6f;
        [SerializeField, Range(0f, 1f)] private float phase3At = 0.3f;
        [SerializeField, Tooltip("Aşama geçişinde dokunulmazlık ve bekleme süresi.")] private float transitionTime = 1.4f;
        [SerializeField, Tooltip("Dövüş başında giriş kartı boyunca bekleme.")] private float introTime = 2.2f;

        [Header("Kalkan")]
        [SerializeField, Tooltip("Önden gelen zarı sektiren kalkan görseli (3. aşamada kırılır).")] private Transform shield;
        [SerializeField, Tooltip("Kalkanın koruduğu açı (önden, derece).")] private float shieldAngle = 120f;

        [Header("Hareket")]
        [SerializeField, Tooltip("Saldırılar arasında oyuncuya yürüme süresi (en az / en çok).")] private Vector2 chaseTime = new Vector2(0.8f, 1.6f);
        [SerializeField, Tooltip("3. aşamada hız çarpanı.")] private float enragedSpeed = 1.35f;
        [SerializeField, Tooltip("3. aşamada uyarı süresi çarpanı (küçük = daha hızlı saldırı).")] private float enragedWindup = 0.75f;

        [Header("Zincir Savurma (çember)")]
        [SerializeField] private float sweepRadius = 4.6f;
        [SerializeField] private float sweepWindup = 0.9f;
        [SerializeField, Tooltip("Oyuncu bu mesafedeyse savurma seçilir.")] private float sweepRange = 4.5f;

        [Header("Zincir Fırlatma (çizgi)")]
        [SerializeField] private float lineLength = 14f;
        [SerializeField] private float lineWidth = 1.7f;
        [SerializeField] private float lineWindup = 0.85f;
        [SerializeField, Range(0f, 1f), Tooltip("Uyarının bu oranından sonra nişan kilitlenir.")] private float lineLockAt = 0.7f;

        [Header("Zincir Yağmuru (2. aşamadan itibaren)")]
        [SerializeField] private int rainCount = 5;
        [SerializeField] private float rainRadius = 2.2f;
        [SerializeField] private float rainSpread = 4.5f;
        [SerializeField] private float rainWindup = 1.1f;

        [Header("Yere Vuruş (3. aşama)")]
        [SerializeField] private float slamRadius = 4f;
        [SerializeField] private float slamWindup = 1f;
        [SerializeField] private float slamAirTime = 0.55f;
        [SerializeField] private float slamHeight = 4f;

        [Header("Çağırma (2. aşamadan itibaren)")]
        [SerializeField] private GameObject minionPrefab;
        [SerializeField] private int summonCount = 2;
        [SerializeField] private int maxMinions = 3;
        [SerializeField] private float summonInterval = 14f;

        [Header("Toparlanma")]
        [SerializeField, Tooltip("Saldırıdan sonra bekleme (oyuncunun vurma penceresi).")] private float recoverTime = 0.8f;

        private EnemyController controller;
        private Health health;
        private int phase = 1;
        private bool transitioning;
        private bool shieldActive = true;
        private float summonTimer;
        private readonly List<EnemyController> minions = new List<EnemyController>();
        private int pendingMinions;

        private float WindupScale => phase >= 3 ? enragedWindup : 1f;

        private void Awake()
        {
            controller = GetComponent<EnemyController>();
            health = GetComponent<Health>();
            controller.ExternalControl = true;
            health.ExtraInvulnerability = () => transitioning;
            controller.Killed += OnKilled;
        }

        private void Start()
        {
            EnemyDefinition d = controller.Definition;
            string title = d != null ? d.displayName.ToUpperInvariant() : "BOSS";
            string subtitle = d != null ? d.bossSubtitle : "";
            BossHealthBar.Show(health, title, subtitle, new[] { phase2At, phase3At });
            if (shield != null) shield.gameObject.SetActive(true);
            StartCoroutine(Brain());
        }

        private void OnDestroy()
        {
            if (controller != null) controller.Killed -= OnKilled;
        }

        // ---------------------------------------------------------------- Kalkan

        /// <summary>Önden gelen zar sektirilir (1. ve 2. aşama).</summary>
        public DieContactResult OnDieContact(Vector3 dieDirection)
        {
            if (!shieldActive) return DieContactResult.Accept;
            Vector3 fromDie = -dieDirection;
            fromDie.y = 0f;
            float angle = Vector3.Angle(transform.forward, fromDie);
            return angle <= shieldAngle * 0.5f ? DieContactResult.Deflect : DieContactResult.Accept;
        }

        // ---------------------------------------------------------------- Beyin

        private IEnumerator Brain()
        {
            // Giriş kartı boyunca oyuncuya bakar
            float t = 0f;
            while (t < introTime)
            {
                FacePlayer();
                t += Time.deltaTime;
                yield return null;
            }

            summonTimer = 4f;
            while (!controller.IsDead)
            {
                // Aşama geçişi
                int wanted = CurrentPhase();
                if (wanted > phase)
                {
                    yield return PhaseTransition(wanted);
                    continue;
                }

                // Oyuncuya yürü, sonra bir saldırı seç
                yield return Chase(Random.Range(chaseTime.x, chaseTime.y));
                if (controller.IsDead) yield break;
                if (CurrentPhase() > phase) continue;

                yield return ChooseAttack();
                if (controller.IsDead) yield break;

                // Toparlanma: oyuncunun rahat vurabildiği an
                controller.SetWindup(0f, 0f);
                yield return Wait(recoverTime * (phase >= 3 ? 0.7f : 1f), true);
            }
        }

        private int CurrentPhase()
        {
            float ratio = health.Max > 0 ? (float)health.Current / health.Max : 0f;
            return ratio <= phase3At ? 3 : ratio <= phase2At ? 2 : 1;
        }

        private IEnumerator ChooseAttack()
        {
            PlayerRoot player = PlayerRoot.Instance;
            if (player == null) yield break;
            float distance = controller.FlatDistanceTo(player.transform.position);

            // Çağırma (2. aşamadan itibaren, süresi dolunca)
            if (phase >= 2 && summonTimer <= 0f && AliveMinions() < maxMinions)
            {
                yield return Summon();
                summonTimer = summonInterval;
                yield break;
            }

            if (phase >= 3)
            {
                float r = Random.value;
                if (distance <= sweepRange && r < 0.35f) yield return Sweep();
                else if (r < 0.65f) yield return Slam();
                else { yield return ChainLine(); yield return ChainLine(); }
                yield break;
            }

            if (phase == 2 && Random.value < 0.4f)
            {
                yield return ChainRain();
                yield break;
            }

            if (distance <= sweepRange) yield return Sweep();
            else yield return ChainLine();
        }

        private IEnumerator PhaseTransition(int newPhase)
        {
            transitioning = true;
            controller.StopMoving();
            controller.CancelTelegraphs();
            controller.SetWindup(0f, 0f);
            phase = newPhase;

            Vector3 textPos = transform.position + Vector3.up * 4.5f;
            if (IsometricCameraRig.Main != null) IsometricCameraRig.Main.Shake(0.6f, 0.5f);
            BrokenDice.Core.Haptics.Play(0.6f, 0.4f, 0.4f);
            RingPulse.Spawn(transform.position, 5f, new Color(1f, 0.3f, 0.2f, 0.9f), 0.6f, 0.3f);

            if (phase == 2)
            {
                DamageNumbers.Show(textPos, "ZİNCİRLER ÇÖZÜLDÜ", UITextKey.EliteLabel, 2f, 40f);
                summonTimer = 0f;
            }
            else if (phase == 3)
            {
                DamageNumbers.Show(textPos, "ÖFKE", UITextKey.EliteLabel, 2.4f, 40f);
                shieldActive = false;
                if (shield != null) shield.gameObject.SetActive(false);
                controller.SpeedMultiplier *= enragedSpeed;
                controller.SetBaseTint(new Color(1f, 0.15f, 0.1f), 0.35f);
            }

            // Kükreme: şişip söner
            float t = 0f;
            while (t < transitionTime)
            {
                float p = t / transitionTime;
                controller.SetWindup(Mathf.Sin(p * Mathf.PI) * 0.8f, 0.25f);
                FacePlayer();
                t += Time.deltaTime;
                yield return null;
            }
            controller.SetWindup(0f, 0f);
            transitioning = false;
        }

        // ---------------------------------------------------------------- Yardımcı akışlar

        private IEnumerator Chase(float duration)
        {
            float t = 0f;
            while (t < duration && !controller.IsDead)
            {
                PlayerRoot player = PlayerRoot.Instance;
                if (player == null || !player.Dice.IsAlive) { controller.StopMoving(); yield return null; t += Time.deltaTime; continue; }

                if (summonTimer > 0f) summonTimer -= Time.deltaTime;

                float distance = controller.FlatDistanceTo(player.transform.position);
                // Yakınsa yürümeyi bırakıp saldırıya geçer
                if (distance <= sweepRange * 0.8f && t > 0.3f) break;
                if (controller.IsRooted) controller.StopMoving();
                else controller.MoveTowards(player.transform.position, 1f);
                FacePlayer();

                t += Time.deltaTime;
                if (CurrentPhase() > phase) yield break;
                yield return null;
            }
            controller.StopMoving();
        }

        private IEnumerator Wait(float seconds, bool facePlayer)
        {
            float t = 0f;
            while (t < seconds && !controller.IsDead)
            {
                if (summonTimer > 0f) summonTimer -= Time.deltaTime;
                if (facePlayer) FacePlayer();
                t += Time.deltaTime;
                yield return null;
            }
        }

        private void FacePlayer()
        {
            PlayerRoot player = PlayerRoot.Instance;
            if (player != null) controller.FaceTowards(player.transform.position);
        }

        private int AliveMinions()
        {
            minions.RemoveAll(m => m == null || m.IsDead);
            return minions.Count + pendingMinions;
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

        // ---------------------------------------------------------------- Saldırılar

        /// <summary>Zincir Savurma: etrafında dolan çember, dolunca içindekiler vurulur.</summary>
        private IEnumerator Sweep()
        {
            float windup = sweepWindup * WindupScale;
            Telegraph circle = Telegraph.Circle(transform.position, sweepRadius, windup);
            controller.RegisterTelegraph(circle);

            float t = 0f;
            while (t < windup && !controller.IsDead)
            {
                controller.SetWindup(t / windup, 0.1f);
                if (circle != null) circle.SetCircle(transform.position, sweepRadius);
                t += Time.deltaTime;
                yield return null;
            }
            controller.SetWindup(0f, 0f);
            if (circle != null) circle.Finish();
            if (controller.IsDead) yield break;

            RingPulse.Spawn(transform.position, sweepRadius, new Color(0.9f, 0.85f, 0.75f, 0.9f), 0.3f, 0.25f);
            if (IsometricCameraRig.Main != null) IsometricCameraRig.Main.Shake(0.3f, 0.15f);
            if (PlayerInCircle(transform.position, sweepRadius)) HitPlayer();
        }

        /// <summary>Zincir Fırlatma: oyuncuya doğru uzun çizgi; nişan sona doğru kilitlenir, yana kaçan kurtulur.</summary>
        private IEnumerator ChainLine()
        {
            PlayerRoot player = PlayerRoot.Instance;
            if (player == null) yield break;

            float windup = lineWindup * WindupScale;
            Vector3 dir = controller.FlatDirectionTo(player.transform.position);
            Telegraph line = Telegraph.Line(transform.position, dir, lineLength, lineWidth, windup);
            controller.RegisterTelegraph(line);

            float t = 0f;
            while (t < windup && !controller.IsDead)
            {
                float p = t / windup;
                if (p < lineLockAt && player != null) dir = controller.FlatDirectionTo(player.transform.position);
                controller.FaceTowards(transform.position + dir);
                controller.SetWindup(p, 0.05f);
                if (line != null) line.SetLine(transform.position, dir);
                t += Time.deltaTime;
                yield return null;
            }
            controller.SetWindup(0f, 0f);
            if (line != null) line.Finish();
            if (controller.IsDead || player == null) yield break;

            // Vuruş: oyuncu çizginin üstünde mi?
            Vector3 start = transform.position; start.y = 0f;
            Vector3 p0 = player.transform.position; p0.y = 0f;
            float along = Vector3.Dot(p0 - start, dir);
            float side = Vector3.Cross(dir, p0 - start).magnitude;
            RingPulse.Spawn(start + dir * Mathf.Clamp(along, 0f, lineLength), 1.2f, new Color(0.9f, 0.85f, 0.75f, 0.9f), 0.25f, 0.15f);
            if (along >= 0f && along <= lineLength && side <= lineWidth * 0.5f + 0.35f) HitPlayer();
        }

        /// <summary>Zincir Yağmuru: oyuncunun çevresine sırayla çemberler düşer (biri tam üstüne).</summary>
        private IEnumerator ChainRain()
        {
            PlayerRoot player = PlayerRoot.Instance;
            if (player == null) yield break;

            controller.SetWindup(0.6f, 0.15f);
            List<Vector3> points = new List<Vector3>();
            for (int i = 0; i < rainCount; i++)
            {
                Vector3 center = player.transform.position;
                if (i > 0)
                {
                    Vector2 r = Random.insideUnitCircle * rainSpread;
                    center += new Vector3(r.x, 0f, r.y);
                }
                points.Add(center);
                StartCoroutine(RainDrop(center, rainWindup * WindupScale));
                yield return Wait(0.18f, true);
            }
            controller.SetWindup(0f, 0f);
            // Son çember düşene kadar bekle
            yield return Wait(rainWindup * WindupScale, true);
        }

        private IEnumerator RainDrop(Vector3 center, float windup)
        {
            Telegraph circle = Telegraph.Circle(center, rainRadius, windup);
            controller.RegisterTelegraph(circle);
            yield return new WaitForSeconds(windup);
            if (circle != null) circle.Finish();
            if (controller.IsDead) yield break;

            RingPulse.Spawn(center, rainRadius, new Color(0.9f, 0.85f, 0.75f, 0.9f), 0.25f, 0.2f);
            if (IsometricCameraRig.Main != null) IsometricCameraRig.Main.Shake(0.15f, 0.1f);
            if (PlayerInCircle(center, rainRadius)) HitPlayer();
        }

        /// <summary>Yere Vuruş: oyuncunun durduğu yere çember çıkar, boss zıplayıp oraya çakılır.</summary>
        private IEnumerator Slam()
        {
            PlayerRoot player = PlayerRoot.Instance;
            if (player == null) yield break;

            float windup = slamWindup * WindupScale;
            Vector3 target = player.transform.position;
            if (NavMesh.SamplePosition(target, out NavMeshHit hit, 2f, NavMesh.AllAreas)) target = hit.position;
            Telegraph circle = Telegraph.Circle(target, slamRadius, windup + slamAirTime);
            controller.RegisterTelegraph(circle);

            // Çömelme
            float t = 0f;
            while (t < windup && !controller.IsDead)
            {
                controller.SetWindup(t / windup, -0.15f);
                controller.FaceTowards(target);
                t += Time.deltaTime;
                yield return null;
            }
            controller.SetWindup(0f, 0f);
            if (controller.IsDead) yield break;

            // Havada: NavMesh ajanı kapatılır, kavisle hedefe uçar
            NavMeshAgent agent = controller.Agent;
            Vector3 start = transform.position;
            if (agent != null) agent.enabled = false;
            t = 0f;
            while (t < slamAirTime && !controller.IsDead)
            {
                float p = t / slamAirTime;
                Vector3 pos = Vector3.Lerp(start, target, p);
                pos.y += Mathf.Sin(p * Mathf.PI) * slamHeight;
                transform.position = pos;
                t += Time.deltaTime;
                yield return null;
            }
            if (controller.IsDead) yield break;

            transform.position = target;
            if (agent != null)
            {
                agent.enabled = true;
                agent.Warp(target);
            }
            if (circle != null) circle.Finish();

            RingPulse.Spawn(target, slamRadius, new Color(1f, 0.45f, 0.2f, 0.95f), 0.4f, 0.3f);
            if (IsometricCameraRig.Main != null) IsometricCameraRig.Main.Shake(0.55f, 0.25f);
            BrokenDice.Core.Haptics.Play(0.5f, 0.3f, 0.2f);
            if (PlayerInCircle(target, slamRadius)) HitPlayer();
        }

        /// <summary>Çağırma: yanına İskelet Gardiyanlar çağırır (ödülsüz, zayıf).</summary>
        private IEnumerator Summon()
        {
            if (minionPrefab == null) yield break;

            controller.StopMoving();
            DamageNumbers.Show(transform.position + Vector3.up * 4f, "NÖBETÇİLER!", UITextKey.EliteLabel, 1.4f, 40f);
            int count = Mathf.Min(summonCount, maxMinions - AliveMinions());
            for (int i = 0; i < count; i++)
            {
                Vector3 offset = Quaternion.Euler(0f, i * 360f / Mathf.Max(1, count) + Random.Range(-30f, 30f), 0f) * Vector3.forward * 3f;
                pendingMinions++;
                SpawnWarning.Spawn(minionPrefab, transform.position + offset, 0.8f, spawned =>
                {
                    pendingMinions--;
                    if (spawned == null) return;
                    // Boss doğma sırasında öldüyse çağrılan da hemen ölür (oda temizlenebilsin)
                    if (controller == null || controller.IsDead) { spawned.Kill(false); return; }
                    spawned.MakeMinion();
                    minions.Add(spawned);
                });
            }
            yield return Wait(0.9f, true);
        }

        // ---------------------------------------------------------------- Ölüm

        private void OnKilled(EnemyController self)
        {
            StopAllCoroutines();
            transitioning = false;

            // Çağrılanlar da ölür (oda temizlensin)
            foreach (EnemyController m in minions.ToArray()) if (m != null && !m.IsDead) m.Kill(false);
            minions.Clear();

            if (IsometricCameraRig.Main != null) IsometricCameraRig.Main.Shake(0.8f, 0.6f);
            RingPulse.Spawn(transform.position, 6f, new Color(1f, 0.85f, 0.4f, 1f), 0.8f, 0.35f);
            BossHealthBar.HideSoon(1.5f);
        }
    }
}
