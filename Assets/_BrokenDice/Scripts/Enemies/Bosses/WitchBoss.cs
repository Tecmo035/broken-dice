using System.Collections;
using System.Collections.Generic;
using BrokenDice.CameraSystem;
using BrokenDice.Cinematics;
using BrokenDice.Combat;
using BrokenDice.Player;
using BrokenDice.UI;
using UnityEngine;
using UnityEngine.AI;

namespace BrokenDice.Enemies
{
    /// <summary>
    /// ÇÜRÜK CADI — Çürük Orman'ın bossu. Uzaktan savaşır, yakına gelinince ışınlanır. Üç aşamalı:
    ///   1. Aşama (%100–60): Çürük Dalga (yelpaze mermi) ve Zehir Göletleri (oyuncunun çevresine düşer, yerde kalır).
    ///   2. Aşama (%60–30): "Orman uyanıyor": Bölünen Balçık çağırır, Kök Hapsi ekler (altına çember, isabet eden kökle tutulur).
    ///   3. Aşama (%30–0): "Çürüme": Çürüme Fırtınası (çevresine halka hâlinde mermiler), daha sık ışınlanır, dalga genişler.
    /// Aşama geçişlerinde kısa süre hasar almaz. Ölünce çağırdıkları da ölür.
    /// </summary>
    [RequireComponent(typeof(EnemyController))]
    public class WitchBoss : MonoBehaviour
    {
        [Header("Aşamalar (can oranı)")]
        [SerializeField, Range(0f, 1f)] private float phase2At = 0.6f;
        [SerializeField, Range(0f, 1f)] private float phase3At = 0.3f;
        [SerializeField] private float transitionTime = 1.4f;
        [SerializeField] private float introTime = 2.2f;

        [Header("Mesafe ve ışınlanma")]
        [SerializeField, Tooltip("Tercih ettiği uzaklık.")] private float preferredDistance = 8f;
        [SerializeField, Tooltip("Oyuncu bundan yakına gelince ışınlanır.")] private float blinkTrigger = 3.5f;
        [SerializeField, Tooltip("Işınlanma uyarısı süresi.")] private float blinkWindup = 0.5f;
        [SerializeField] private float blinkCooldown = 3f;

        [Header("Çürük Dalga (yelpaze)")]
        [SerializeField] private EnemyProjectile projectilePrefab;
        [SerializeField] private float projectileSpeed = 12.5f;
        [SerializeField] private int waveCount = 5;
        [SerializeField] private float waveSpread = 50f;
        [SerializeField] private float waveWindup = 0.7f;

        [Header("Zehir Göleti")]
        [SerializeField] private int poolCount = 3;
        [SerializeField] private float poolRadius = 2.6f;
        [SerializeField] private float poolWindup = 1f;
        [SerializeField, Tooltip("Göletin yerde kalma süresi.")] private float poolDuration = 4f;

        [Header("Kök Hapsi (2. aşama)")]
        [SerializeField] private float rootRadius = 2.2f;
        [SerializeField] private float rootWindup = 0.8f;
        [SerializeField] private float rootSeconds = 1f;

        [Header("Çürüme Fırtınası (3. aşama)")]
        [SerializeField] private int stormCount = 14;
        [SerializeField] private int stormBursts = 2;
        [SerializeField] private float stormWindup = 0.9f;

        [Header("Çağırma (2. aşamadan itibaren)")]
        [SerializeField] private GameObject minionPrefab;
        [SerializeField] private int summonCount = 2;
        [SerializeField] private int maxMinions = 3;
        [SerializeField] private float summonInterval = 15f;

        [Header("Toparlanma")]
        [SerializeField] private float recoverTime = 0.9f;

        private EnemyController controller;
        private Health health;
        private int phase = 1;
        private bool transitioning;
        private float summonTimer;
        private float blinkTimer;
        private readonly List<EnemyController> minions = new List<EnemyController>();
        private int pendingMinions;

        private float WindupScale => phase >= 3 ? 0.8f : 1f;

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
            CinematicPlayer.PlayBossIntro(CinematicIds.IntroCadi, transform,
                () => BossHealthBar.Show(health, d != null ? d.displayName.ToUpperInvariant() : "BOSS", d != null ? d.bossSubtitle : "", new[] { phase2At, phase3At }));
            StartCoroutine(Brain());
        }

        private void OnDestroy()
        {
            if (controller != null) controller.Killed -= OnKilled;
        }

        // ---------------------------------------------------------------- Beyin

        private IEnumerator Brain()
        {
            yield return Wait(introTime);
            summonTimer = 5f;

            while (!controller.IsDead)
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
                int wanted = CurrentPhase();
                if (wanted > phase) { yield return PhaseTransition(wanted); continue; }

                yield return Reposition(Random.Range(0.8f, 1.4f));
                if (controller.IsDead) yield break;
                if (CurrentPhase() > phase) continue;

                yield return ChooseAttack();
                if (controller.IsDead) yield break;
                controller.SetWindup(0f, 0f);
                yield return Wait(recoverTime * (phase >= 3 ? 0.7f : 1f));
            }
        }

        private int CurrentPhase()
        {
            float ratio = health.Max > 0 ? (float)health.Current / health.Max : 0f;
            return ratio <= phase3At ? 3 : ratio <= phase2At ? 2 : 1;
        }

        private IEnumerator ChooseAttack()
        {
            if (phase >= 2 && summonTimer <= 0f && AliveMinions() < maxMinions)
            {
                yield return Summon();
                summonTimer = summonInterval;
                yield break;
            }

            float r = Random.value;
            if (phase >= 3)
            {
                if (r < 0.35f) yield return Storm();
                else if (r < 0.6f) yield return Wave(waveCount + 2, waveSpread + 20f);
                else if (r < 0.8f) yield return RootTrap();
                else yield return Pools();
            }
            else if (phase == 2)
            {
                if (r < 0.35f) yield return Wave(waveCount, waveSpread);
                else if (r < 0.65f) yield return RootTrap();
                else yield return Pools();
            }
            else
            {
                if (r < 0.55f) yield return Wave(waveCount, waveSpread);
                else yield return Pools();
            }
        }

        private IEnumerator PhaseTransition(int newPhase)
        {
            transitioning = true;
            controller.StopMoving();
            controller.CancelTelegraphs();
            phase = newPhase;
            CinematicPlayer.Play(CinematicIds.FazCadi, new CinematicCast(transform).Actor("Boss", transform), null);
            BrokenDice.Audio.SoundManager.Play(BrokenDice.Audio.SoundId.BossFazGecis, transform.position);

            Vector3 textPos = transform.position + Vector3.up * 4f;
            if (IsometricCameraRig.Main != null) IsometricCameraRig.Main.Shake(0.5f, 0.4f);
            RingPulse.Spawn(transform.position, 5f, CombatUtility.PoisonColor, 0.6f, 0.3f);
            if (phase == 2) { DamageNumbers.Show(textPos, "ORMAN UYANIYOR", UITextKey.EliteLabel, 2f, 40f); summonTimer = 0f; }
            else if (phase == 3)
            {
                DamageNumbers.Show(textPos, "ÇÜRÜME", UITextKey.EliteLabel, 2.4f, 40f);
                controller.SetBaseTint(new Color(0.4f, 0.9f, 0.2f), 0.35f);
                blinkCooldown *= 0.6f;
            }

            float t = 0f;
            while (t < transitionTime)
            {
                controller.SetWindup(Mathf.Sin(t / transitionTime * Mathf.PI) * 0.8f, 0.2f);
                FacePlayer();
                t += CinematicPlayer.DeltaTime;
                yield return null;
            }
            controller.SetWindup(0f, 0f);
            transitioning = false;
        }

        // ---------------------------------------------------------------- Hareket

        /// <summary>Tercih ettiği mesafeyi korur; oyuncu çok yaklaşırsa ışınlanır.</summary>
        private IEnumerator Reposition(float duration)
        {
            float t = 0f;
            while (t < duration && !controller.IsDead)
            {
                Tick();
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
                        Vector3 away = -controller.FlatDirectionTo(player.transform.position);
                        Vector3 goal = transform.position + away * 3f;
                        if (NavMesh.SamplePosition(goal, out NavMeshHit hit, 2f, NavMesh.AllAreas)) controller.MoveTowards(hit.position, 1f);
                    }
                    else if (d > preferredDistance + 2f) controller.MoveTowards(player.transform.position, 1f);
                    else controller.StopMoving();
                    FacePlayer();
                }
                t += Time.deltaTime;
                if (CurrentPhase() > phase) yield break;
                yield return null;
            }
            controller.StopMoving();
        }

        /// <summary>Işınlanma: gideceği yer kısa süre görünür, sonra cadı oraya geçer.</summary>
        private IEnumerator Blink(PlayerRoot player)
        {
            blinkTimer = blinkCooldown;
            controller.StopMoving();

            // Oyuncudan uzak, NavMesh üstünde bir nokta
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

            RingPulse.Spawn(transform.position, 1.5f, CombatUtility.PoisonColor, blinkWindup, 0.15f);
            RingPulse.Spawn(target, 1.5f, CombatUtility.PoisonColor, blinkWindup + 0.2f, 0.15f);
            float t = 0f;
            while (t < blinkWindup && !controller.IsDead)
            {
                controller.SetWindup(t / blinkWindup, -0.3f);
                t += Time.deltaTime;
                yield return null;
            }
            controller.SetWindup(0f, 0f);
            if (controller.IsDead) yield break;

            if (controller.Agent != null && controller.Agent.enabled) controller.Agent.Warp(target);
            else transform.position = target;
            FacePlayer();
        }

        // ---------------------------------------------------------------- Saldırılar

        /// <summary>Çürük Dalga: oyuncuya doğru yelpaze mermi.</summary>
        private IEnumerator Wave(int count, float spread)
        {
            PlayerRoot player = PlayerRoot.Instance;
            if (player == null || projectilePrefab == null) yield break;

            float windup = waveWindup * WindupScale;
            Vector3 dir = controller.FlatDirectionTo(player.transform.position);
            Telegraph line = Telegraph.Line(transform.position, dir, 12f, 1.05f, windup);
            controller.RegisterTelegraph(line);
            float t = 0f;
            while (t < windup && !controller.IsDead)
            {
                if (t / windup < 0.7f && player != null) dir = controller.FlatDirectionTo(player.transform.position);
                controller.FaceTowards(transform.position + dir);
                controller.SetWindup(t / windup, 0.05f);
                if (line != null) line.SetLine(transform.position, dir);
                t += Time.deltaTime;
                yield return null;
            }
            controller.SetWindup(0f, 0f);
            if (line != null) line.Finish();
            if (controller.IsDead) yield break;

            Fire(dir, count, spread);
        }

        /// <summary>Zehir Göleti: oyuncunun çevresine çemberler düşer, düştüğü yerde zehir göleti kalır.</summary>
        private IEnumerator Pools()
        {
            PlayerRoot player = PlayerRoot.Instance;
            if (player == null) yield break;
            controller.SetWindup(0.6f, 0.15f);
            for (int i = 0; i < poolCount; i++)
            {
                Vector3 center = player.transform.position;
                if (i > 0)
                {
                    Vector2 r = Random.insideUnitCircle * 4f;
                    center += new Vector3(r.x, 0f, r.y);
                }
                StartCoroutine(PoolDrop(center, poolWindup * WindupScale));
                yield return Wait(0.2f);
            }
            controller.SetWindup(0f, 0f);
            yield return Wait(poolWindup * WindupScale * 0.6f);
        }

        private IEnumerator PoolDrop(Vector3 center, float windup)
        {
            Telegraph circle = Telegraph.Circle(center, poolRadius, windup);
            controller.RegisterTelegraph(circle);
            yield return new WaitForSeconds(windup);
            if (circle != null) circle.Finish();
            if (controller.IsDead) yield break;
            if (PlayerInCircle(center, poolRadius)) HitPlayer();
            PlayerHazardZone.Spawn(center, poolRadius, poolDuration, gameObject);
        }

        /// <summary>Kök Hapsi: oyuncunun altında çember; isabet eden bir zar kaybeder ve kökle tutulur.</summary>
        private IEnumerator RootTrap()
        {
            PlayerRoot player = PlayerRoot.Instance;
            if (player == null) yield break;

            float windup = rootWindup * WindupScale;
            Vector3 center = player.transform.position;
            Telegraph circle = Telegraph.Circle(center, rootRadius, windup);
            controller.RegisterTelegraph(circle);
            float t = 0f;
            while (t < windup && !controller.IsDead)
            {
                // İlk üçte birde oyuncuyu takip eder
                if (t / windup < 0.35f && player != null) center = player.transform.position;
                if (circle != null) circle.SetCircle(center, rootRadius);
                controller.SetWindup(t / windup, 0.1f);
                FacePlayer();
                t += Time.deltaTime;
                yield return null;
            }
            controller.SetWindup(0f, 0f);
            if (circle != null) circle.Finish();
            if (controller.IsDead) yield break;

            RingPulse.Spawn(center, rootRadius, new Color(0.55f, 0.4f, 0.2f, 0.9f), 0.3f, 0.2f);
            if (PlayerInCircle(center, rootRadius))
            {
                HitPlayer();
                if (player != null && player.Motor != null) player.Motor.Root(rootSeconds);
            }
        }

        /// <summary>Çürüme Fırtınası: çevresine halka hâlinde mermiler (iki dalga, aralarında açı kayması).</summary>
        private IEnumerator Storm()
        {
            if (projectilePrefab == null) yield break;
            float windup = stormWindup * WindupScale;
            Telegraph circle = Telegraph.Circle(transform.position, 2.5f, windup);
            controller.RegisterTelegraph(circle);
            float t = 0f;
            while (t < windup && !controller.IsDead)
            {
                controller.SetWindup(t / windup, 0.25f);
                if (circle != null) circle.SetCircle(transform.position, 2.5f);
                t += Time.deltaTime;
                yield return null;
            }
            controller.SetWindup(0f, 0f);
            if (circle != null) circle.Finish();

            for (int b = 0; b < stormBursts && !controller.IsDead; b++)
            {
                float offset = b * (180f / stormCount);
                for (int i = 0; i < stormCount; i++)
                {
                    Vector3 dir = Quaternion.Euler(0f, offset + i * 360f / stormCount, 0f) * Vector3.forward;
                    Spawn(dir);
                }
                if (IsometricCameraRig.Main != null) IsometricCameraRig.Main.Shake(0.2f, 0.12f);
                yield return Wait(0.45f);
            }
        }

        private IEnumerator Summon()
        {
            if (minionPrefab == null) yield break;
            controller.StopMoving();
            DamageNumbers.Show(transform.position + Vector3.up * 3.5f, "BÜYÜ, ÇOĞAL!", UITextKey.EliteLabel, 1.4f, 40f);
            int count = Mathf.Min(summonCount, maxMinions - AliveMinions());
            for (int i = 0; i < count; i++)
            {
                Vector3 offset = Quaternion.Euler(0f, i * 360f / Mathf.Max(1, count) + Random.Range(-30f, 30f), 0f) * Vector3.forward * 2.5f;
                pendingMinions++;
                SpawnWarning.Spawn(minionPrefab, transform.position + offset, 0.8f, spawned =>
                {
                    pendingMinions--;
                    if (spawned == null) return;
                    if (controller == null || controller.IsDead) { spawned.Kill(false); return; }
                    spawned.CurrencyMultiplier = 0f;
                    minions.Add(spawned);
                });
            }
            yield return Wait(0.9f);
        }

        // ---------------------------------------------------------------- Yardımcılar

        private void Fire(Vector3 center, int count, float spread)
        {
            for (int i = 0; i < count; i++)
            {
                float angle = count > 1 ? Mathf.Lerp(-spread * 0.5f, spread * 0.5f, i / (float)(count - 1)) : 0f;
                Spawn(Quaternion.Euler(0f, angle, 0f) * center);
            }
        }

        private void Spawn(Vector3 dir)
        {
            Vector3 spawn = controller.ChestPosition + dir * 0.8f;
            EnemyProjectile p = Instantiate(projectilePrefab, spawn, Quaternion.LookRotation(dir));
            p.Launch(dir, projectileSpeed, 1, gameObject);
        }

        private void Tick()
        {
            if (summonTimer > 0f) summonTimer -= Time.deltaTime;
            if (blinkTimer > 0f) blinkTimer -= Time.deltaTime;
        }

        private IEnumerator Wait(float seconds)
        {
            float t = 0f;
            while (t < seconds && !controller.IsDead)
            {
                Tick();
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

        private void OnKilled(EnemyController self)
        {
            StopAllCoroutines();
            transitioning = false;
            foreach (EnemyController m in minions.ToArray()) if (m != null && !m.IsDead) m.Kill(false);
            minions.Clear();
            if (IsometricCameraRig.Main != null) IsometricCameraRig.Main.Shake(0.8f, 0.6f);
            RingPulse.Spawn(transform.position, 6f, CombatUtility.PoisonColor, 0.8f, 0.35f);
            BossHealthBar.HideSoon(1.5f);
        }
    }
}
