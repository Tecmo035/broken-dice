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
        private readonly List<Telegraph> activeTelegraphs = new List<Telegraph>();

        /// <summary>Sahnedeki canlı düşmanlar (dalga sistemi oda temizliğini buradan sayar).</summary>
        public static readonly List<EnemyController> Active = new List<EnemyController>();

        /// <summary>Düşman ölünce (yok edilmeden önce) çağrılır. Elit özellikleri buna bağlanır.</summary>
        public event Action<EnemyController> Killed;

        /// <summary>Hareket hızı çarpanı (Hızlı elit özelliği vb.).</summary>
        public float SpeedMultiplier { get; set; } = 1f;

        /// <summary>Düşen Kırıntı çarpanı (elitler daha çok verir, çağrılan yaratıklar hiç vermez).</summary>
        public float CurrencyMultiplier { get; set; } = 1f;

        public bool IsElite { get; private set; }
        public bool IsMinion { get; private set; }

        /// <summary>Elitin üstünde yazan özellik listesi (örn. "ELİT · Hızlı · Zırhlı").</summary>
        public string EliteLabel { get; private set; }

        public EnemyDefinition Definition => definition;
        public Health Health => health;
        public NavMeshAgent Agent => agent;
        public bool IsDead => state == State.Dead;

        /// <summary>Merminin çıktığı yükseklik.</summary>
        public Vector3 ChestPosition => transform.position + Vector3.up * 1.2f;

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
        }

        private void Start()
        {
            float height = (definition != null ? definition.healthBarHeight : 2.4f) * transform.localScale.y;
            EnemyHealthBars.Register(health, transform, height);
            if (IsElite) EnemyHealthBars.RegisterLabel(health, transform, height + 0.45f, EliteLabel);
        }

        // ---------------------------------------------------------------- Elit ve çağrılan

        /// <summary>Düşmanı elit yapar: büyür, canı artar, rengi değişir, özellikleri uygulanır. Doğduğu karede çağrılmalı.</summary>
        public void MakeElite(IList<EliteAffix> affixes, Color tint)
        {
            if (IsElite || state == State.Dead) return;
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
                    MoveTowards(target, 1f);
                    break;

                case EnemyMovementType.KeepDistance:
                    if (distance < definition.retreatDistance)
                    {
                        // Oyuncudan uzaklaş
                        Vector3 away = -FlatDirectionTo(target);
                        Vector3 goal = transform.position + away * 4f;
                        if (NavMesh.SamplePosition(goal, out NavMeshHit hit, 2f, NavMesh.AllAreas)) MoveTowards(hit.position, 1f);
                        else MoveTowards(target, 0f);
                    }
                    else if (distance > definition.preferredDistance) MoveTowards(target, 1f);
                    else
                    {
                        StopMoving();
                        FaceTowards(target);
                    }
                    break;

                case EnemyMovementType.Stationary:
                    StopMoving();
                    FaceTowards(target);
                    break;
            }
        }

        /// <summary>Hedefe doğru verilen hız oranıyla yürür (0 = durur).</summary>
        public void MoveTowards(Vector3 position, float speedFactor)
        {
            if (state == State.Dead) return;

            float speed = definition != null ? definition.moveSpeed * speedFactor * SpeedMultiplier : 0f;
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

                StartCoroutine(RunAttack(i, attack, player));
                return;
            }
        }

        private IEnumerator RunAttack(int index, EnemyAttack attack, PlayerRoot player)
        {
            state = State.Attacking;
            yield return attack.Perform(this, player);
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

        private void CancelTelegraphs()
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
