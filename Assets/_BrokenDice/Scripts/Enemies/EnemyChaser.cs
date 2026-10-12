using BrokenDice.Combat;
using BrokenDice.Core;
using BrokenDice.Player;
using BrokenDice.UI;
using UnityEngine;
using UnityEngine.AI;

namespace BrokenDice.Enemies
{
    /// <summary>
    /// Yakın dövüşçü düşman (Mahzen: İskelet Gardiyan).
    /// Oyuncuyu kovalar → menzile girince durup saldırıya hazırlanır (renk uyarısı) → vurur → kısa bekler.
    /// Uyarı süresi oyuncuya dash ile kaçma şansı verir.
    /// </summary>
    [RequireComponent(typeof(NavMeshAgent), typeof(Health))]
    public class EnemyChaser : MonoBehaviour
    {
        private enum State { Chase, Windup, Recover, Dead }

        [Header("Hareket")]
        [SerializeField] private float moveSpeed = 3.4f;
        [SerializeField, Tooltip("Hedefi yenileme aralığı (sn).")] private float repathInterval = 0.15f;

        [Header("Saldırı")]
        [SerializeField, Tooltip("Bu mesafeye gelince saldırıya hazırlanır.")] private float attackRange = 1.6f;
        [SerializeField, Tooltip("Vuruş anında oyuncu bu kadar uzaklaştıysa ıskalar.")] private float hitReach = 2.5f;
        [SerializeField, Tooltip("Uyarı sırasında oyuncuya doğru yavaşça ilerleme oranı (0 = durur).")] private float windupMoveFactor = 0.35f;
        [SerializeField, Tooltip("Saldırıları konsola yazar (test için).")] private bool debugLogs = true;
        [SerializeField, Tooltip("Saldırı öncesi uyarı süresi.")] private float windupTime = 0.4f;
        [SerializeField, Tooltip("Saldırıdan sonra bekleme süresi.")] private float recoverTime = 1f;
        [SerializeField, Tooltip("Vuruş başına hasar (oyuncuda her vuruş 1 zar çatlatır).")] private int damage = 1;

        [Header("Ödül")]
        [SerializeField] private CurrencyPickup currencyPrefab;
        [SerializeField] private int minCurrency = 1;
        [SerializeField] private int maxCurrency = 3;

        [Header("Görsel geri bildirim")]
        [SerializeField, Tooltip("Rengi değişecek gövde parçaları.")] private Renderer[] bodyRenderers;
        [SerializeField] private Color windupColor = new Color(1f, 0.55f, 0.1f);
        [SerializeField] private Color hitFlashColor = Color.white;
        [SerializeField, Tooltip("Can barının pivotun ne kadar üstünde duracağı.")] private float healthBarHeight = 2.4f;

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        private NavMeshAgent agent;
        private Health health;
        private State state = State.Chase;
        private float timer;
        private float repathTimer;
        private float flashTimer;
        private MaterialPropertyBlock block;
        private Color[] originalColors;

        public Health Health => health;

        private void Awake()
        {
            agent = GetComponent<NavMeshAgent>();
            health = GetComponent<Health>();
            block = new MaterialPropertyBlock();

            if (bodyRenderers == null || bodyRenderers.Length == 0) bodyRenderers = GetComponentsInChildren<Renderer>();
            originalColors = new Color[bodyRenderers.Length];
            for (int i = 0; i < bodyRenderers.Length; i++)
            {
                Material m = bodyRenderers[i].sharedMaterial;
                originalColors[i] = m != null && m.HasProperty(BaseColorId) ? m.GetColor(BaseColorId) : Color.white;
            }

            agent.speed = moveSpeed;
            agent.baseOffset = 0f;
            health.Damaged += OnDamaged;
            health.Died += OnDied;
        }

        private void Start()
        {
            EnemyHealthBars.Register(health, transform, healthBarHeight);
            if (!agent.isOnNavMesh) Debug.LogWarning($"[Broken Dice] {name} NavMesh üzerinde değil, doğrudan yürüyecek. Arena'da NavMeshSurface var mı?", this);
        }

        private void OnDestroy()
        {
            if (health != null)
            {
                health.Damaged -= OnDamaged;
                health.Died -= OnDied;
            }
        }

        private void Update()
        {
            if (state == State.Dead) return;

            UpdateFlash();

            PlayerRoot player = PlayerRoot.Instance;
            if (player == null || !player.Dice.IsAlive)
            {
                if (agent.isOnNavMesh) agent.isStopped = true;
                return;
            }

            Vector3 toPlayer = player.transform.position - transform.position;
            toPlayer.y = 0f;
            float distance = toPlayer.magnitude;

            switch (state)
            {
                case State.Chase:
                    if (agent.isOnNavMesh)
                    {
                        agent.isStopped = false;
                        repathTimer -= Time.deltaTime;
                        if (repathTimer <= 0f)
                        {
                            repathTimer = repathInterval;
                            agent.SetDestination(player.transform.position);
                        }
                    }
                    else
                    {
                        // NavMesh yoksa bile düşman çalışsın: doğrudan oyuncuya yürür
                        MoveDirect(toPlayer, moveSpeed);
                    }

                    if (distance <= attackRange)
                    {
                        state = State.Windup;
                        timer = windupTime;
                        agent.speed = moveSpeed * windupMoveFactor;
                    }
                    break;

                case State.Windup:
                    Face(toPlayer);

                    // Uyarı sırasında yavaşça yaklaşmaya devam eder (kaçan oyuncuyu sonsuza dek ıskalamasın)
                    if (agent.isOnNavMesh) agent.SetDestination(player.transform.position);
                    else MoveDirect(toPlayer, moveSpeed * windupMoveFactor);

                    timer -= Time.deltaTime;
                    if (timer <= 0f)
                    {
                        agent.speed = moveSpeed;
                        if (agent.isOnNavMesh) agent.isStopped = true;

                        if (distance <= hitReach)
                        {
                            bool hit = player.Dice.TakeDamage(new DamageInfo(damage, player.transform.position + Vector3.up, gameObject));
                            if (debugLogs) Debug.Log($"[Broken Dice] {name} vurdu → {(hit ? "zar çatladı" : "etkisiz (dash/dokunulmazlık)")}");
                        }
                        else if (debugLogs)
                        {
                            Debug.Log($"[Broken Dice] {name} ıskaladı (mesafe {distance:0.0})");
                        }

                        state = State.Recover;
                        timer = recoverTime;
                    }
                    break;

                case State.Recover:
                    timer -= Time.deltaTime;
                    if (timer <= 0f) state = State.Chase;
                    break;
            }
        }

        private void MoveDirect(Vector3 toPlayer, float speed)
        {
            if (agent.isOnNavMesh || toPlayer.magnitude <= attackRange * 0.8f) return;
            transform.position += toPlayer.normalized * speed * Time.deltaTime;
            Face(toPlayer);
        }

        private void Face(Vector3 direction)
        {
            if (direction.sqrMagnitude < 0.001f) return;
            Quaternion look = Quaternion.LookRotation(direction, Vector3.up);
            transform.rotation = Quaternion.RotateTowards(transform.rotation, look, 720f * Time.deltaTime);
        }

        // ---------------------------------------------------------------- Renk geri bildirimi

        private void UpdateFlash()
        {
            if (flashTimer > 0f)
            {
                flashTimer -= Time.deltaTime;
                SetColor(hitFlashColor, 1f);
            }
            else if (state == State.Windup)
            {
                // Uyarı rengi giderek dolar: oyuncu ne zaman kaçacağını okuyabilsin
                float t = 1f - Mathf.Clamp01(timer / windupTime);
                SetColor(windupColor, t);
            }
            else
            {
                SetColor(Color.clear, 0f);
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

        private void OnDied()
        {
            state = State.Dead;
            SetColor(Color.clear, 0f);

            if (agent.isOnNavMesh) agent.isStopped = true;
            agent.enabled = false;
            foreach (Collider c in GetComponentsInChildren<Collider>()) c.enabled = false;

            DropCurrency();

            // Basit ölüm: küçülerek kaybolur (ileride animasyon ve VFX gelecek)
            StartCoroutine(ShrinkAndDestroy());
        }

        private void DropCurrency()
        {
            if (currencyPrefab == null) return;
            int count = Random.Range(minCurrency, maxCurrency + 1);
            for (int i = 0; i < count; i++)
            {
                CurrencyPickup pickup = Instantiate(currencyPrefab);
                pickup.Scatter(transform.position, 1.2f);
            }
        }

        private System.Collections.IEnumerator ShrinkAndDestroy()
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
