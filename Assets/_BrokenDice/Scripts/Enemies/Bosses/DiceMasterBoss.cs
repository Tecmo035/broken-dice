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
    /// 1-8 bölümünün mini boss beyni. Uzaktan savaşır, oyuncu yaklaşınca geri çekilir:
    ///   - Zar Yelpazesi: mevcut ProjectileAttack ile 3-5 küçük zar fırlatır.
    ///   - Zar Yağmuru: mevcut GroundAreaAttack verileriyle oyuncunun çevresine 3-4 çember uyarısı bırakır.
    /// Canı kaçış eşiğine (%50) inince dokunulmaz olur, saldırıları keser, "KAÇTI!" yazısı ve halka/duman
    /// efektiyle kaybolur; ölüm yolunu (ölüm efekti, Kırıntı, Yüz Gücü, parça) tetiklemeden odayı temizler.
    /// </summary>
    [RequireComponent(typeof(EnemyController))]
    public class DiceMasterBoss : MonoBehaviour
    {
        [Header("Giriş ve can barı")]
        [SerializeField, Tooltip("Dövüş başlamadan önce giriş kartı boyunca bekleme süresi (sn).")] private float introTime = 2f;
        [SerializeField, Tooltip("Boss can barındaki aşama çizgileri (0-1).")] private float[] phaseThresholds = { 0.5f };

        [Header("Kaçış")]
        [SerializeField, Range(0.05f, 0.95f), Tooltip("Can bu orana veya altına inince kaçar.")] private float fleeHealthRatio = 0.5f;
        [SerializeField, Tooltip("Kaçış anında ekranda çıkan yazı.")] private string fleeAnnouncement = "KAÇTI!";
        [SerializeField, Tooltip("Kaçış yazısının yerden yüksekliği.")] private float fleeTextHeight = 3.2f;
        [SerializeField, Tooltip("Kaçış yazısının ölçeği.")] private float fleeTextScale = 2f;
        [SerializeField, Tooltip("Kaçış yazısının yükselme hızı.")] private float fleeTextRise = 40f;
        [SerializeField, Tooltip("Kaçış yazısından sonra kaybolmaya başlamadan önceki kısa bekleme (sn).")] private float fleePauseTime = 0.25f;
        [SerializeField, Tooltip("Duman/halka efekti içinde kaybolma süresi (sn).")] private float fleeVanishTime = 0.45f;
        [SerializeField, Tooltip("Kaybolurken hafifçe yükselme miktarı.")] private float fleeRiseHeight = 0.7f;
        [SerializeField, Tooltip("Kaçış dış halka yarıçapı.")] private float fleeOuterRingRadius = 3.4f;
        [SerializeField, Tooltip("Kaçış iç duman halkası yarıçapı.")] private float fleeInnerRingRadius = 1.9f;
        [SerializeField, Tooltip("Kaçış halka efekti süresi (sn).")] private float fleeRingDuration = 0.55f;
        [SerializeField, Tooltip("Kaçış halka çizgi kalınlığı.")] private float fleeRingWidth = 0.24f;
        [SerializeField, Tooltip("Kaçış dış halka rengi.")] private Color fleeRingColor = new Color(0.85f, 0.82f, 0.72f, 0.9f);
        [SerializeField, Tooltip("Kaçış iç duman rengi.")] private Color fleeSmokeColor = new Color(0.55f, 0.55f, 0.58f, 0.85f);
        [SerializeField, Tooltip("Kaçtıktan sonra boss can barının sönme gecikmesi (sn).")] private float fleeBarHideDelay = 1f;
        [SerializeField, Tooltip("Geliştirici paneliyle temizlenirse can barının sönme gecikmesi (sn).")] private float devKillBarHideDelay = 0.3f;

        [Header("Mesafe koruma")]
        [SerializeField, Tooltip("Tercih ettiği uzaklık.")] private float preferredDistance = 8.5f;
        [SerializeField, Tooltip("Tercih edilen mesafe payı (bu aralıkta yana adım atar).")] private float distanceTolerance = 1.5f;
        [SerializeField, Tooltip("Oyuncu bundan yakına gelince geri çekilir.")] private float retreatDistance = 5f;
        [SerializeField, Tooltip("Geri çekilirken hedeflediği adım uzaklığı.")] private float retreatStepDistance = 3.8f;
        [SerializeField, Range(0f, 1f), Tooltip("Geri çekilirken köşeye sıkışmamak için yana kayma oranı.")] private float retreatSideBlend = 0.35f;
        [SerializeField, Range(0f, 1f), Tooltip("Tercih edilen mesafenin biraz altındayken yavaş geri çekilme hız oranı.")] private float softRetreatSpeedFactor = 0.85f;
        [SerializeField, Range(0f, 1f), Tooltip("Tercih edilen mesafede yana adım hız oranı.")] private float strafeSpeedFactor = 0.55f;
        [SerializeField, Tooltip("Yana adım hedef mesafesi.")] private float strafeStepDistance = 2.2f;
        [SerializeField, Tooltip("Yana adımın geçerli sayılması için gereken en küçük mesafe.")] private float strafeMinStep = 0.5f;
        [SerializeField, Tooltip("NavMesh nokta arama yarıçapı.")] private float navSampleRadius = 2f;
        [SerializeField, Tooltip("Saldırılar arasında konumlanma en kısa süresi (sn).")] private float repositionMinTime = 0.85f;
        [SerializeField, Tooltip("Saldırılar arasında konumlanma en uzun süresi (sn).")] private float repositionMaxTime = 1.45f;

        [Header("Saldırılar (mevcut saldırı verileri)")]
        [SerializeField, Tooltip("Zar Yelpazesi saldırı verisi (3-5 küçük zar fırlatan ProjectileAttack).")] private ProjectileAttack diceFanAttack;
        [SerializeField, Tooltip("Zar Yağmuru alan saldırı verisi (çember yarıçapı, uyarı ve hasar).")] private GroundAreaAttack diceRainAttack;
        [SerializeField, Range(0f, 1f), Tooltip("Zar Yelpazesi seçilme olasılığı (kalanı Zar Yağmuru).")] private float fanAttackChance = 0.55f;
        [SerializeField, Tooltip("Aynı saldırının arka arkaya seçilebileceği en fazla sayı.")] private int maxConsecutiveSameAttack = 2;

        [Header("Zar Yağmuru dağılımı")]
        [SerializeField, Min(1), Tooltip("En az çember sayısı.")] private int rainMinCount = 3;
        [SerializeField, Min(1), Tooltip("En çok çember sayısı.")] private int rainMaxCount = 4;
        [SerializeField, Tooltip("Ek çemberlerin oyuncuya en yakın uzaklığı.")] private float rainMinOffset = 1.4f;
        [SerializeField, Tooltip("Ek çemberlerin oyuncuya en uzak mesafesi.")] private float rainScatterRadius = 4.2f;
        [SerializeField, Tooltip("Çember merkezleri arasındaki en küçük boşluk.")] private float rainMinSpacing = 2.1f;
        [SerializeField, Tooltip("Çember uyarıları arasındaki aralık (sn).")] private float rainStaggerDelay = 0.18f;
        [SerializeField, Range(0f, 1f), Tooltip("Son çember bırakıldıktan sonra uyarı süresinin bu oranı kadar beklenir.")] private float rainPostDelayFactor = 0.65f;
        [SerializeField, Tooltip("Yağmur çemberlerini bırakırken gövde uyarı parlaklığı.")] private float rainCastWindup = 0.6f;
        [SerializeField, Tooltip("Yağmur çemberlerini bırakırken gövde şişme miktarı.")] private float rainCastSwell = 0.12f;
        [SerializeField, Tooltip("Çember isabet payı (oyuncu gövde yarıçapı).")] private float playerHitPadding = 0.3f;
        [SerializeField, Tooltip("Çember patlama sarsıntı süresi (sn).")] private float rainShakeDuration = 0.14f;
        [SerializeField, Tooltip("Çember patlama halka rengi.")] private Color rainImpactColor = new Color(0.95f, 0.78f, 0.35f, 0.9f);
        [SerializeField, Tooltip("Çember patlama halka süresi (sn).")] private float rainPulseDuration = 0.3f;
        [SerializeField, Tooltip("Çember patlama halka kalınlığı.")] private float rainPulseWidth = 0.2f;
        [SerializeField, Tooltip("Konum ararken deneme sayısı.")] private int rainPlacementAttempts = 12;

        [Header("Toparlanma")]
        [SerializeField, Tooltip("Saldırı verisinde süre yoksa kullanılacak varsayılan toparlanma süresi (sn).")] private float fallbackRecoverTime = 0.85f;
        [SerializeField, Tooltip("Saldırı verisi boşsa kullanılacak yedek yağmur yarıçapı.")] private float fallbackRainRadius = 2.2f;
        [SerializeField, Tooltip("Saldırı verisi boşsa kullanılacak yedek yağmur uyarı süresi (sn).")] private float fallbackRainWindup = 0.85f;
        [SerializeField, Tooltip("Saldırı verisi boşsa kullanılacak yedek yağmur sarsıntısı.")] private float fallbackRainShake = 0.2f;

        private EnemyController controller;
        private Health health;
        private Collider[] colliders;
        private PlayerRoot cachedPlayer;
        private readonly List<Vector3> rainCenters = new List<Vector3>(4);

        private bool fleeing;
        private bool clampingToFlee;
        private float strafeSign = 1f;
        private int lastAttackId = -1;
        private int consecutiveAttackCount;

        private void Awake()
        {
            controller = GetComponent<EnemyController>();
            health = GetComponent<Health>();
            colliders = GetComponentsInChildren<Collider>();

            controller.ExternalControl = true;
            health.ExtraInvulnerability = () => fleeing;
            health.Damaged += OnHealthDamaged;
            controller.Killed += OnKilled;

            strafeSign = Random.value < 0.5f ? -1f : 1f;
        }

        private void Start()
        {
            cachedPlayer = PlayerRoot.Instance;

            // Ad ve alt başlık yalnızca EnemyDefinition veri dosyasından okunur
            EnemyDefinition def = controller.Definition;
            string title = def != null && !string.IsNullOrEmpty(def.displayName) ? def.displayName.ToUpperInvariant() : string.Empty;
            string subtitle = def != null ? def.bossSubtitle : string.Empty;
            float[] thresholds = phaseThresholds != null && phaseThresholds.Length > 0
                ? phaseThresholds
                : new[] { fleeHealthRatio };

            CinematicPlayer.PlayBossIntro(CinematicIds.IntroZarUstasi, transform, () => BossHealthBar.Show(health, title, subtitle, thresholds));
            StartCoroutine(Brain());
        }

        private void OnDestroy()
        {
            if (health != null) health.Damaged -= OnHealthDamaged;
            if (controller != null) controller.Killed -= OnKilled;
        }

        // ---------------------------------------------------------------- Beyin

        private IEnumerator Brain()
        {
            yield return Wait(introTime);

            while (!fleeing && !controller.IsDead)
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
                PlayerRoot target = GetPlayer();
                if (target == null || !target.Dice.IsAlive)
                {
                    controller.StopMoving();
                    yield return null;
                    continue;
                }

                yield return Reposition(Random.Range(repositionMinTime, repositionMaxTime));
                if (fleeing || controller.IsDead) yield break;

                float recover = fallbackRecoverTime;
                int choice = PickAttack();
                if (choice == 0 && diceFanAttack != null)
                {
                    recover = diceFanAttack.recoverTime;
                    yield return PerformDiceFan(target);
                }
                else
                {
                    if (diceRainAttack != null) recover = diceRainAttack.recoverTime;
                    yield return PerformDiceRain(target);
                }

                if (fleeing || controller.IsDead) yield break;
                controller.SetWindup(0f, 0f);
                yield return Wait(recover);
            }
        }

        /// <summary>0 = Zar Yelpazesi, 1 = Zar Yağmuru. Aynı saldırıyı üst üste kilitlemez.</summary>
        private int PickAttack()
        {
            bool hasFan = diceFanAttack != null;
            bool hasRain = diceRainAttack != null;
            if (!hasFan && !hasRain) return 1;
            if (!hasFan) return 1;
            if (!hasRain) return 0;

            int choice;
            if (consecutiveAttackCount >= maxConsecutiveSameAttack && lastAttackId >= 0)
            {
                choice = lastAttackId == 0 ? 1 : 0;
            }
            else
            {
                choice = Random.value < fanAttackChance ? 0 : 1;
            }

            if (choice == lastAttackId) consecutiveAttackCount++;
            else { lastAttackId = choice; consecutiveAttackCount = 1; }
            return choice;
        }

        // ---------------------------------------------------------------- Hareket

        /// <summary>Mesafe korur; oyuncu yaklaşırsa geri çekilir, ideal uzaklıkta yana kayar.</summary>
        private IEnumerator Reposition(float duration)
        {
            float t = 0f;
            while (t < duration && !fleeing && !controller.IsDead)
            {
                PlayerRoot target = GetPlayer();
                if (target != null && target.Dice.IsAlive)
                {
                    Vector3 playerPos = target.transform.position;
                    float distance = controller.FlatDistanceTo(playerPos);

                    if (controller.IsRooted)
                    {
                        controller.StopMoving();
                    }
                    else if (distance < retreatDistance)
                    {
                        // Oyuncu yaklaştı: köşeye sıkışmamak için hafif çapraz geri çekilir
                        MoveAwayFrom(playerPos, 1f);
                    }
                    else if (distance < preferredDistance - distanceTolerance)
                    {
                        MoveAwayFrom(playerPos, softRetreatSpeedFactor);
                    }
                    else if (distance > preferredDistance + distanceTolerance)
                    {
                        controller.MoveTowards(playerPos, 1f);
                    }
                    else
                    {
                        StrafeAround(playerPos);
                    }

                    controller.FaceTowards(playerPos);
                }
                else
                {
                    controller.StopMoving();
                }

                t += Time.deltaTime;
                yield return null;
            }

            controller.StopMoving();
        }

        private void MoveAwayFrom(Vector3 playerPos, float speedFactor)
        {
            Vector3 away = -controller.FlatDirectionTo(playerPos);
            Vector3 side = Vector3.Cross(Vector3.up, away) * strafeSign;
            Vector3 goal = transform.position + (away + side * retreatSideBlend).normalized * retreatStepDistance;
            if (NavMesh.SamplePosition(goal, out NavMeshHit hit, navSampleRadius, NavMesh.AllAreas))
            {
                controller.MoveTowards(hit.position, speedFactor);
            }
            else
            {
                strafeSign = -strafeSign;
                controller.StopMoving();
            }
        }

        private void StrafeAround(Vector3 playerPos)
        {
            Vector3 side = Vector3.Cross(Vector3.up, controller.FlatDirectionTo(playerPos)) * strafeSign;
            Vector3 goal = transform.position + side * strafeStepDistance;
            if (NavMesh.SamplePosition(goal, out NavMeshHit hit, navSampleRadius * 0.5f, NavMesh.AllAreas)
                && controller.FlatDistanceTo(hit.position) > strafeMinStep)
            {
                controller.MoveTowards(hit.position, strafeSpeedFactor);
            }
            else
            {
                strafeSign = -strafeSign;
                controller.StopMoving();
            }
        }

        // ---------------------------------------------------------------- Saldırılar

        /// <summary>Zar Yelpazesi: mevcut ProjectileAttack üzerinden 3-5 küçük zar fırlatır.</summary>
        private IEnumerator PerformDiceFan(PlayerRoot target)
        {
            if (diceFanAttack == null || target == null) yield break;
            controller.StopMoving();
            yield return diceFanAttack.Perform(controller, target);
        }

        /// <summary>Zar Yağmuru: oyuncunun çevresine 3-4 çember uyarısı bırakır, kısa gecikmeden sonra hasar verir.</summary>
        private IEnumerator PerformDiceRain(PlayerRoot target)
        {
            if (target == null) yield break;

            float radius = diceRainAttack != null ? diceRainAttack.radius : fallbackRainRadius;
            float windup = diceRainAttack != null ? diceRainAttack.windupTime : fallbackRainWindup;
            int damage = diceRainAttack != null ? diceRainAttack.damage : 1;
            float shake = diceRainAttack != null ? diceRainAttack.impactShake : fallbackRainShake;

            int minCount = Mathf.Max(1, rainMinCount);
            int maxCount = Mathf.Max(minCount, rainMaxCount);
            int count = Random.Range(minCount, maxCount + 1);

            controller.StopMoving();
            controller.SetWindup(rainCastWindup, rainCastSwell);
            rainCenters.Clear();

            for (int i = 0; i < count; i++)
            {
                if (fleeing || controller.IsDead) yield break;
                PlayerRoot current = GetPlayer();
                if (current == null || !current.Dice.IsAlive) break;

                controller.FaceTowards(current.transform.position);
                Vector3 center = PickRainCenter(current.transform.position, i == 0);
                rainCenters.Add(center);
                StartCoroutine(RainDropRoutine(center, radius, windup, damage, shake));

                if (i < count - 1) yield return Wait(rainStaggerDelay);
            }

            controller.SetWindup(0f, 0f);
            yield return Wait(windup * rainPostDelayFactor);
        }

        private Vector3 PickRainCenter(Vector3 playerPos, bool onPlayer)
        {
            if (onPlayer)
            {
                return NavMesh.SamplePosition(playerPos, out NavMeshHit directHit, navSampleRadius, NavMesh.AllAreas)
                    ? directHit.position
                    : playerPos;
            }

            float minR = Mathf.Max(0.1f, rainMinOffset);
            float maxR = Mathf.Max(minR, rainScatterRadius);

            for (int attempt = 0; attempt < rainPlacementAttempts; attempt++)
            {
                Vector2 dir = Random.insideUnitCircle;
                if (dir.sqrMagnitude < 0.001f) dir = Vector2.right;
                dir.Normalize();

                float dist = Random.Range(minR, maxR);
                Vector3 candidate = playerPos + new Vector3(dir.x, 0f, dir.y) * dist;
                if (!NavMesh.SamplePosition(candidate, out NavMeshHit hit, navSampleRadius, NavMesh.AllAreas)) continue;

                if (!TooCloseToExisting(hit.position)) return hit.position;
            }

            return playerPos;
        }

        private bool TooCloseToExisting(Vector3 point)
        {
            float minSq = rainMinSpacing * rainMinSpacing;
            for (int i = 0; i < rainCenters.Count; i++)
            {
                Vector3 d = rainCenters[i] - point;
                d.y = 0f;
                if (d.sqrMagnitude < minSq) return true;
            }
            return false;
        }

        private IEnumerator RainDropRoutine(Vector3 center, float radius, float windup, int damage, float shake)
        {
            Telegraph circle = Telegraph.Circle(center, radius, windup);
            controller.RegisterTelegraph(circle);

            float t = 0f;
            while (t < windup)
            {
                if (fleeing || controller.IsDead)
                {
                    if (circle != null) circle.Finish();
                    yield break;
                }
                t += Time.deltaTime;
                yield return null;
            }

            if (circle != null) circle.Finish();
            if (fleeing || controller.IsDead) yield break;

            RingPulse.Spawn(center, radius, rainImpactColor, rainPulseDuration, rainPulseWidth);
            if (shake > 0f && IsometricCameraRig.Main != null) IsometricCameraRig.Main.Shake(shake, rainShakeDuration);

            PlayerRoot target = GetPlayer();
            if (target != null && target.Dice.IsAlive && PlayerInCircle(target, center, radius))
            {
                target.Dice.TakeDamage(new DamageInfo(damage, target.transform.position + Vector3.up, gameObject));
            }
        }

        // ---------------------------------------------------------------- Kaçış

        private void OnHealthDamaged(DamageInfo info)
        {
            // Geliştirici paneli (Kill(false) → DiedSilently) dışındaki hasarlarda eşiği kontrol et
            if (clampingToFlee || fleeing || controller.IsDead || controller.DiedSilently) return;
            if (health.Max <= 0) return;

            int thresholdHp = Mathf.Max(1, Mathf.RoundToInt(health.Max * fleeHealthRatio));
            if (health.Current > thresholdHp) return;

            // Tek büyük vuruş canı 0'a indirdiyse Health.Died tetiklenmeden eşikte tut
            if (health.Current <= 0)
            {
                int clampDamage = Mathf.Max(0, health.Max - thresholdHp);
                clampingToFlee = true;
                health.ResetHealth();
                if (clampDamage > 0) health.TakeDamage(new DamageInfo(clampDamage, transform.position, gameObject));
                clampingToFlee = false;
            }

            BeginFlee();
        }

        private void BeginFlee()
        {
            fleeing = true;
            StopAllCoroutines();
            controller.StopMoving();
            controller.CancelTelegraphs();
            controller.SetWindup(0f, 0f);

            if (controller.Agent != null && controller.Agent.enabled) controller.Agent.enabled = false;
            if (colliders != null)
            {
                for (int i = 0; i < colliders.Length; i++)
                {
                    if (colliders[i] != null) colliders[i].enabled = false;
                }
            }

            StartCoroutine(FleeRoutine());
        }

        private IEnumerator FleeRoutine()
        {
            DamageNumbers.Show(transform.position + Vector3.up * fleeTextHeight, fleeAnnouncement, UITextKey.EliteLabel, fleeTextScale, fleeTextRise);
            RingPulse.Spawn(transform.position, fleeOuterRingRadius, fleeRingColor, fleeRingDuration, fleeRingWidth);
            RingPulse.Spawn(transform.position, fleeInnerRingRadius, fleeSmokeColor, fleeRingDuration * 0.75f, fleeRingWidth * 1.4f);
            BossHealthBar.HideSoon(fleeBarHideDelay);

            if (fleePauseTime > 0f) yield return new WaitForSeconds(fleePauseTime);

            Vector3 startPos = transform.position;
            Vector3 startScale = transform.localScale;
            float duration = Mathf.Max(0.05f, fleeVanishTime);
            float t = 0f;
            while (t < duration)
            {
                float p = t / duration;
                transform.localScale = Vector3.Lerp(startScale, Vector3.zero, p * p);
                transform.position = startPos + Vector3.up * (fleeRiseHeight * p);
                t += Time.deltaTime;
                yield return null;
            }

            RingPulse.Spawn(startPos, fleeInnerRingRadius, fleeSmokeColor, fleeRingDuration * 0.6f, fleeRingWidth);

            // Ölüm yolunu (OnDied, deathEffects, Kırıntı, Killed) tetiklemeden sahneden kaldırılır;
            // EnemyController.OnDestroy Active listesinden çıkarır ve WaveSpawner odayı temizler.
            Destroy(gameObject);
        }

        private void OnKilled(EnemyController self)
        {
            // Yalnızca geliştirici panelinin zorla temizlemesi gibi dış ölümlerde barı kapat
            StopAllCoroutines();
            BossHealthBar.HideSoon(devKillBarHideDelay);
        }

        // ---------------------------------------------------------------- Yardımcılar

        private PlayerRoot GetPlayer()
        {
            if (cachedPlayer == null) cachedPlayer = PlayerRoot.Instance;
            return cachedPlayer;
        }

        private IEnumerator Wait(float seconds)
        {
            float t = 0f;
            while (t < seconds && !fleeing && !controller.IsDead)
            {
                PlayerRoot target = GetPlayer();
                if (target != null) controller.FaceTowards(target.transform.position);
                t += Time.deltaTime;
                yield return null;
            }
        }

        private bool PlayerInCircle(PlayerRoot target, Vector3 center, float radius)
        {
            Vector3 a = target.transform.position;
            a.y = 0f;
            Vector3 b = center;
            b.y = 0f;
            return Vector3.Distance(a, b) <= radius + playerHitPadding;
        }
    }
}
