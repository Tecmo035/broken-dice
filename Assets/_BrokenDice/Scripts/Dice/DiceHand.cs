using System;
using System.Collections.Generic;
using BrokenDice.Combat;
using BrokenDice.Player;
using UnityEngine;

namespace BrokenDice.Dice
{
    /// <summary>
    /// Oyuncunun zarları = canı.
    /// Can = elindeki zar + havadaki zar. Vurulunca bir zar çatlar ve yere düşer (önce eldeki, yoksa havadaki en yakın).
    /// Çatlak zar süresi içinde toplanırsa geri gelir. Son zar çatladığı an oyuncu ölür.
    /// </summary>
    public class DiceHand : MonoBehaviour, IDamageable
    {
        /// <summary>Oyunun izin verdiği en yüksek zar sayısı (Dayanıklılık tavanı).</summary>
        public const int AbsoluteMaxDice = 6;

        [Header("Zar sayısı")]
        [SerializeField, Range(1, AbsoluteMaxDice), Tooltip("Zindana kaç zarla girilir.")] private int startingDice = 3;
        [SerializeField, Range(1, AbsoluteMaxDice), Tooltip("Şu anki maksimum zar (ileride Dayanıklılık belirleyecek).")] private int maxDice = 3;

        [Header("Zar")]
        [SerializeField, Tooltip("Zarın yüz sayısı (Zar Ustası ile 6 → 8 → 10 → 12 → 20).")] private int faces = 6;
        [SerializeField] private ThrownDie diePrefab;
        [SerializeField] private CrackedDiePickup crackedDiePrefab;

        [Header("Hasar alma")]
        [SerializeField, Tooltip("Vurulduktan sonraki dokunulmazlık süresi.")] private float invulnerabilityAfterHit = 0.6f;
        [SerializeField, Tooltip("Çatlak zarın yerde kalma süresi.")] private float crackedDieLifetime = 3f;
        [SerializeField, Tooltip("Dokunulmazken yanıp sönme hızı.")] private float blinkRate = 14f;
        [SerializeField, Tooltip("Eldeki çatlak zar oyuncudan ne kadar uzağa fırlar (en az / en çok).")] private Vector2 crackKnockDistance = new Vector2(2.5f, 3.5f);

        private readonly List<ThrownDie> dice = new List<ThrownDie>();
        private readonly List<CrackedDiePickup> cracked = new List<CrackedDiePickup>();

        private PlayerRoot root;
        private Renderer[] renderers;
        private float invulnerableTimer;
        private bool dead;
        private bool renderersVisible = true;

        // ---------------------------------------------------------------- Olaylar

        /// <summary>Zar durumlarında herhangi bir değişiklik olunca (HUD için).</summary>
        public event Action Changed;
        /// <summary>Oyuncu hasar alınca.</summary>
        public event Action<DamageInfo> Damaged;
        /// <summary>Son zar çatlayınca bir kez.</summary>
        public event Action Died;

        // ---------------------------------------------------------------- Bilgiler

        public bool IsAlive => !dead;
        public bool IsInvulnerable => invulnerableTimer > 0f || (ExtraInvulnerability != null && ExtraInvulnerability());

        /// <summary>Dışarıdan eklenen dokunulmazlık koşulu (örn. dash).</summary>
        public Func<bool> ExtraInvulnerability { get; set; }

        /// <summary>Can: elde + havadaki zar sayısı.</summary>
        public int Life => dice.Count;
        public int MaxDice => maxDice;
        public int InHandCount { get { int n = 0; foreach (ThrownDie d in dice) if (d.State == DieState.InHand) n++; return n; } }
        public int InAirCount => Life - InHandCount;
        public IReadOnlyList<CrackedDiePickup> CrackedDice => cracked;

        public int Faces
        {
            get => faces;
            set { faces = Mathf.Clamp(value, 2, 100); Changed?.Invoke(); }
        }

        public CombatModifiers Modifiers { get; private set; }
        public Vector3 ThrowOrigin => root != null ? root.ThrowOrigin : transform.position + Vector3.up * 1.3f;

        // ---------------------------------------------------------------- Yaşam döngüsü

        private void Awake()
        {
            root = GetComponent<PlayerRoot>();
            Modifiers = GetComponent<CombatModifiers>();
            renderers = GetComponentsInChildren<Renderer>();

            maxDice = Mathf.Clamp(maxDice, 1, AbsoluteMaxDice);
            startingDice = Mathf.Clamp(startingDice, 1, maxDice);

            for (int i = 0; i < startingDice; i++) CreateDie();
        }

        private void Update()
        {
            if (invulnerableTimer > 0f) invulnerableTimer -= Time.deltaTime;

            bool visible = dead || invulnerableTimer <= 0f || Mathf.Repeat(Time.time * blinkRate, 1f) > 0.5f;
            if (visible != renderersVisible)
            {
                renderersVisible = visible;
                foreach (Renderer r in renderers) if (r != null) r.enabled = visible;
            }
        }

        private void OnDestroy()
        {
            foreach (ThrownDie d in dice) if (d != null) Destroy(d.gameObject);
            foreach (CrackedDiePickup p in cracked) if (p != null) Destroy(p.gameObject);
        }

        // ---------------------------------------------------------------- Atış

        /// <summary>Eldeki bir zarı fırlatır. Elde zar yoksa false.</summary>
        public bool TryThrow(Vector3 aimDirection)
        {
            if (dead) return false;

            foreach (ThrownDie d in dice)
            {
                if (d.State != DieState.InHand) continue;
                d.Launch(this, ThrowOrigin, aimDirection);
                Changed?.Invoke();
                return true;
            }
            return false;
        }

        /// <summary>Geri dönen zar yakalanınca ThrownDie çağırır.</summary>
        public void Catch(ThrownDie die)
        {
            die.Stow();
            Changed?.Invoke();
        }

        // ---------------------------------------------------------------- Hasar

        /// <inheritdoc/>
        public bool TakeDamage(DamageInfo info)
        {
            if (dead || IsInvulnerable || info.Amount <= 0) return false;
            if (dice.Count == 0)
            {
                Debug.LogWarning("[Broken Dice] DiceHand: Hiç zar yok (zar prefabı atanmamış olabilir).", this);
                return false;
            }

            // Her vuruş miktarından bağımsız olarak tam bir zar çatlatır
            ThrownDie victim = PickVictim();
            bool fromHand = victim.State == DieState.InHand;

            // Eldeki zar vuruşun tersi yönüne fırlar: geri almak için oyuncu risk alıp gitmeli
            Vector3 startPosition = fromHand ? ThrowOrigin : victim.transform.position;
            Vector3 dropPosition = fromHand ? KnockedPosition(info) : victim.transform.position;

            dice.Remove(victim);
            Destroy(victim.gameObject);
            SpawnCrackedDie(startPosition, dropPosition);

            invulnerableTimer = invulnerabilityAfterHit;
            Damaged?.Invoke(info);

            if (dice.Count == 0)
            {
                dead = true;
                Changed?.Invoke();
                Died?.Invoke();
            }
            else
            {
                Changed?.Invoke();
            }

            return true;
        }

        /// <summary>Çatlayacak zar: önce eldekiler, elde yoksa havadaki en yakın zar.</summary>
        private ThrownDie PickVictim()
        {
            foreach (ThrownDie d in dice) if (d.State == DieState.InHand) return d;

            ThrownDie nearest = null;
            float best = float.MaxValue;
            foreach (ThrownDie d in dice)
            {
                float dist = (d.transform.position - transform.position).sqrMagnitude;
                if (dist < best) { best = dist; nearest = d; }
            }
            return nearest;
        }

        private void SpawnCrackedDie(Vector3 from, Vector3 to)
        {
            if (crackedDiePrefab == null) return;
            CrackedDiePickup pickup = Instantiate(crackedDiePrefab);
            pickup.Init(this, from, to, crackedDieLifetime);
            cracked.Add(pickup);
        }

        /// <summary>Vuruşun geldiği yönün tersinde, duvarın içine girmeyen bir düşme noktası.</summary>
        private Vector3 KnockedPosition(DamageInfo info)
        {
            Vector3 away = transform.position - (info.Source != null ? info.Source.transform.position : info.Point);
            away.y = 0f;
            if (away.sqrMagnitude < 0.01f) away = -transform.forward;
            away = Quaternion.Euler(0f, UnityEngine.Random.Range(-40f, 40f), 0f) * away.normalized;

            float distance = UnityEngine.Random.Range(crackKnockDistance.x, crackKnockDistance.y);
            Vector3 origin = transform.position + Vector3.up * 0.5f;

            // Duvar varsa önünde dur
            if (Physics.Raycast(origin, away, out RaycastHit hit, distance, ~0, QueryTriggerInteraction.Ignore)
                && hit.collider.GetComponentInParent<IDamageable>() == null)
            {
                distance = Mathf.Max(0.8f, hit.distance - 0.6f);
            }

            return transform.position + away * distance;
        }

        /// <summary>Çatlak zar toplanınca çağrılır.</summary>
        public void RestoreFromPickup(CrackedDiePickup pickup)
        {
            cracked.Remove(pickup);
            if (!dead && dice.Count < maxDice) CreateDie();
            Changed?.Invoke();
        }

        /// <summary>Çatlak zarın süresi dolunca çağrılır.</summary>
        public void PickupExpired(CrackedDiePickup pickup)
        {
            cracked.Remove(pickup);
            Changed?.Invoke();
        }

        // ---------------------------------------------------------------- Oda geçişi

        /// <summary>Havadaki tüm zarları anında ele döndürür (oda geçişinde).</summary>
        public void RecallAll()
        {
            foreach (ThrownDie d in dice) if (d.State != DieState.InHand) d.Stow();
            Changed?.Invoke();
        }

        /// <summary>Yerdeki çatlak zarları kaldırır. restore = true ise zarlar geri verilir.</summary>
        public void ClearCracked(bool restore)
        {
            foreach (CrackedDiePickup p in cracked)
            {
                if (p == null) continue;
                if (restore && !dead && dice.Count < maxDice) CreateDie();
                Destroy(p.gameObject);
            }
            cracked.Clear();
            Changed?.Invoke();
        }

        /// <summary>Zar maksimumda mı? (Kapılarda Zar işareti çıkmasın diye.)</summary>
        public bool IsAtMax => dice.Count + cracked.Count >= maxDice;

        // ---------------------------------------------------------------- Zar ekleme (oda temizleme, sandık)

        /// <summary>Bir zar ekler. Maksimumdaysa false döner (oda temizlenince ya da Zar Sandığı'ndan).</summary>
        public bool AddDie()
        {
            // Yerdeki çatlak zarlar da yuva tutar: toplanınca geri gelecekleri için maksimum aşılmasın
            if (dead || dice.Count + cracked.Count >= maxDice) return false;
            CreateDie();
            Changed?.Invoke();
            return true;
        }

        /// <summary>Maksimum zarı değiştirir (Dayanıklılık). İstenirse eksik zarlar doldurulur.</summary>
        public void SetMaxDice(int value, bool fill)
        {
            maxDice = Mathf.Clamp(value, 1, AbsoluteMaxDice);
            if (fill) while (dice.Count < maxDice) CreateDie();
            Changed?.Invoke();
        }

        private void CreateDie()
        {
            if (diePrefab == null)
            {
                Debug.LogError("[Broken Dice] DiceHand: Zar prefabı atanmamış.", this);
                return;
            }

            ThrownDie die = Instantiate(diePrefab);
            die.name = "Die_" + dice.Count;
            die.Stow();
            dice.Add(die);
        }
    }
}
