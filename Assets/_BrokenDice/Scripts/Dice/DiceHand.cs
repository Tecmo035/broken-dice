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
    ///
    /// Her zarın kendi yüz sayısı vardır (Zar Ustası'ndan tek tek yükseltilir). Zar sayısı ve yüzler
    /// Sığınak'taki kalıcı yükseltmelerden (Loadout) gelir; zindan içinde maksimum zar artmaz.
    /// Kaybedilen bir zar geri gelince (oda temizleme, Zar Sandığı) eksik zarların en yükseği geri verilir.
    /// </summary>
    public class DiceHand : MonoBehaviour, IDamageable
    {
        /// <summary>Oyunun izin verdiği en yüksek zar sayısı.</summary>
        public const int AbsoluteMaxDice = BrokenDice.Core.Loadout.AbsoluteMaxDice;

        [Header("Zar")]
        [SerializeField] private ThrownDie diePrefab;
        [SerializeField] private CrackedDiePickup crackedDiePrefab;

        [Header("Hasar alma")]
        [SerializeField, Tooltip("Vurulduktan sonraki dokunulmazlık süresi.")] private float invulnerabilityAfterHit = 0.6f;
        [SerializeField, Tooltip("Çatlak zarın yerde kalma süresi.")] private float crackedDieLifetime = 3f;
        [SerializeField, Tooltip("Dokunulmazken yanıp sönme hızı.")] private float blinkRate = 14f;
        [SerializeField, Tooltip("Eldeki çatlak zar oyuncudan ne kadar uzağa fırlar (en az / en çok).")] private Vector2 crackKnockDistance = new Vector2(2.5f, 3.5f);

        private readonly List<ThrownDie> dice = new List<ThrownDie>();
        private readonly List<CrackedDiePickup> cracked = new List<CrackedDiePickup>();
        /// <summary>Sahip olunan zarların yüzleri (Loadout'tan, büyükten küçüğe).</summary>
        private readonly List<int> slotFaces = new List<int>();
        private int maxDice;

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
        /// <summary>Geri dönen bir zar oyuncu tarafından yakalandığında tetiklenir.</summary>
        public event Action<ThrownDie> Caught;
        /// <summary>Oyuncu hasar alıp bir zar çatladığında tetiklenir (çatlama noktası).</summary>
        public event Action<Vector3> DieCracked;
        /// <summary>Yerdeki çatlak zar toplandığında tetiklenir (toplama noktası).</summary>
        public event Action<Vector3> PickupRestored;
        /// <summary>Yerdeki çatlak zarın süresi dolup kaybolduğunda tetiklenir (kaybolma noktası).</summary>
        public event Action<Vector3> CrackedPickupExpired;

        // ---------------------------------------------------------------- Bilgiler

        public bool IsAlive => !dead;
        public bool IsInvulnerable => invulnerableTimer > 0f || BrokenDice.Cinematics.CinematicPlayer.IsPlaying
                                      || (ExtraInvulnerability != null && ExtraInvulnerability());

        /// <summary>Dışarıdan eklenen dokunulmazlık koşulu (örn. dash).</summary>
        public Func<bool> ExtraInvulnerability { get; set; }

        /// <summary>Can: elde + havadaki zar sayısı.</summary>
        public int Life => dice.Count;
        public int MaxDice => maxDice;
        public int InHandCount { get { int n = 0; foreach (ThrownDie d in dice) if (d.State == DieState.InHand) n++; return n; } }
        public int InAirCount => Life - InHandCount;
        public IReadOnlyList<CrackedDiePickup> CrackedDice => cracked;
        /// <summary>Eldeki ve havadaki zarlar.</summary>
        public IReadOnlyList<ThrownDie> Dice => dice;

        /// <summary>Kayıp zarların yüzleri (büyükten küçüğe). HUD'daki boş yuvalar için.</summary>
        public List<int> MissingFaces()
        {
            List<int> missing = new List<int>(slotFaces);
            foreach (ThrownDie d in dice) missing.Remove(d.Faces);
            foreach (CrackedDiePickup p in cracked) if (p != null) missing.Remove(p.Faces);
            return missing;
        }

        public CombatModifiers Modifiers { get; private set; }
        public Vector3 ThrowOrigin => root != null ? root.ThrowOrigin : transform.position + Vector3.up * 1.3f;

        // ---------------------------------------------------------------- Yaşam döngüsü

        private void Awake()
        {
            root = GetComponent<PlayerRoot>();
            Modifiers = GetComponent<CombatModifiers>();
            renderers = GetComponentsInChildren<Renderer>();

            BuildFromLoadout();
        }

        /// <summary>
        /// Zarları Sığınak'taki kalıcı yükseltmelere göre baştan kurar (zindan başı ve Sığınak'ta satın almadan sonra).
        /// Zindana her zaman bütün zarlarla girilir.
        /// </summary>
        public void BuildFromLoadout()
        {
            foreach (ThrownDie d in dice) if (d != null) Destroy(d.gameObject);
            dice.Clear();
            foreach (CrackedDiePickup p in cracked) if (p != null) Destroy(p.gameObject);
            cracked.Clear();

            slotFaces.Clear();
            slotFaces.AddRange(BrokenDice.Core.Loadout.DieFaces);
            if (slotFaces.Count == 0) slotFaces.Add(BrokenDice.Core.Loadout.StartingFaces);
            slotFaces.Sort((a, b) => b.CompareTo(a));
            // Güvenlik: toplam zar asla tavanı (5) geçmez; fazlası HUD'da kayıp yuva gibi görünmesin diye atılır.
            // Dayanıklılık zarları da Loadout.DieFaces içindedir, burada ayrıca bonus hesaplanmaz.
            if (slotFaces.Count > AbsoluteMaxDice) slotFaces.RemoveRange(AbsoluteMaxDice, slotFaces.Count - AbsoluteMaxDice);
            maxDice = Mathf.Clamp(slotFaces.Count, 1, AbsoluteMaxDice);

            for (int i = 0; i < maxDice; i++) CreateDie(slotFaces[i]);
            Changed?.Invoke();
        }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        /// <summary>Sahip olunan zarların yüzleri (büyükten küçüğe). Geliştirici paneli için.</summary>
        public IReadOnlyList<int> SlotFaces => slotFaces;

        /// <summary>
        /// Geliştirici paneli: zarları Loadout'a (kayda) dokunmadan verilen yüz listesinden yeniden kurar.
        /// Bütün zarlar ele gelir, yerdeki çatlak zarlar silinir. Ölü oyuncuyu diriltmez.
        /// </summary>
        public void DevSetFaces(IList<int> faces)
        {
            if (dead || faces == null || faces.Count == 0) return;

            foreach (ThrownDie d in dice) if (d != null) Destroy(d.gameObject);
            dice.Clear();
            foreach (CrackedDiePickup p in cracked) if (p != null) Destroy(p.gameObject);
            cracked.Clear();

            slotFaces.Clear();
            slotFaces.AddRange(faces);
            slotFaces.Sort((a, b) => b.CompareTo(a));
            if (slotFaces.Count > AbsoluteMaxDice) slotFaces.RemoveRange(AbsoluteMaxDice, slotFaces.Count - AbsoluteMaxDice);
            maxDice = slotFaces.Count;

            for (int i = 0; i < maxDice; i++) CreateDie(slotFaces[i]);
            Changed?.Invoke();
        }
#endif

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
        /// <param name="homingTarget">Zarın hafifçe kıvrılacağı hedef (kol nişan yardımı). Boş olabilir.</param>
        /// <param name="impactThrow">Dash-atış: zar değdiği an kesin çarpma hasarı verir.</param>
        public bool TryThrow(Vector3 aimDirection, Transform homingTarget = null, bool impactThrow = false)
        {
            if (dead) return false;

            // En çok yüzlü zar önce atılır (eldeki zayıf zarlar vurulunca ilk çatlayanlar olur)
            ThrownDie best = null;
            foreach (ThrownDie d in dice)
            {
                if (d.State != DieState.InHand) continue;
                if (best == null || d.Faces > best.Faces) best = d;
            }
            if (best == null) return false;

            best.Launch(this, ThrowOrigin, aimDirection, homingTarget, impactThrow);
            Changed?.Invoke();
            return true;
        }

        /// <summary>
        /// Ağır saldırı: eldeki en güçlü "count" zarı aynı anda yelpaze gibi fırlatır. Atılan zar sayısını döndürür.
        /// </summary>
        /// <param name="spreadDegrees">İki komşu zar arasındaki açı.</param>
        /// <param name="rangeMultiplier">Menzil çarpanı.</param>
        /// <param name="splashRadius">Sonuç hasarının etrafa yayıldığı yarıçap.</param>
        /// <param name="flame">Zarların arkasında alev izi olsun mu (3 zarlık atış).</param>
        public int ThrowHeavy(Vector3 aimDirection, int count, float spreadDegrees, float rangeMultiplier, float splashRadius, bool flame, Transform homingTarget = null)
        {
            if (dead || count <= 0) return 0;

            heavyPicks.Clear();
            foreach (ThrownDie d in dice) if (d.State == DieState.InHand) heavyPicks.Add(d);
            if (heavyPicks.Count == 0) return 0;
            heavyPicks.Sort((a, b) => b.Faces.CompareTo(a.Faces));
            int n = Mathf.Min(count, heavyPicks.Count);

            aimDirection.y = 0f;
            if (aimDirection.sqrMagnitude < 0.0001f) aimDirection = transform.forward;
            for (int i = 0; i < n; i++)
            {
                // Ortadaki zar tam nişana gider (homing sadece ona), diğerleri iki yana açılır
                float angle = (i - (n - 1) * 0.5f) * spreadDegrees;
                Vector3 dir = Quaternion.AngleAxis(angle, Vector3.up) * aimDirection;
                bool center = Mathf.Abs(angle) < 0.01f || n == 1;
                heavyPicks[i].Launch(this, ThrowOrigin, dir, center ? homingTarget : null, false);
                heavyPicks[i].SetHeavy(rangeMultiplier, splashRadius, flame);
            }
            Changed?.Invoke();
            return n;
        }

        private readonly List<ThrownDie> heavyPicks = new List<ThrownDie>();

        /// <summary>Geri dönen zar yakalanınca ThrownDie çağırır.</summary>
        public void Catch(ThrownDie die)
        {
            if (die != null) die.NotifyCaught();
            die.Stow();
            Caught?.Invoke(die);
            BrokenDice.Audio.SoundManager.Play(BrokenDice.Audio.SoundId.Yakalama, transform.position);
            Changed?.Invoke();
        }

        /// <summary>Geri çağırma: havadaki bütün zarlar hemen döner (hasar vermez). Hiç zar yoksa false.</summary>
        public bool RecallFlying()
        {
            if (dead) return false;
            bool any = false;
            foreach (ThrownDie d in dice) any |= d.Recall();
            if (any) Changed?.Invoke();
            return any;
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

            int victimFaces = victim.Faces;
            dice.Remove(victim);
            Destroy(victim.gameObject);
            SpawnCrackedDie(startPosition, dropPosition, victimFaces);
            DieCracked?.Invoke(startPosition);
            BrokenDice.Audio.SoundManager.Play(BrokenDice.Audio.SoundId.ZarCatlama, startPosition);

            invulnerableTimer = invulnerabilityAfterHit + (Modifiers != null ? Modifiers.InvulnerabilityBonus : 0f);
            BrokenDice.Core.RunStats.DieLost();
            Damaged?.Invoke(info);
            BrokenDice.Audio.SoundManager.Play(BrokenDice.Audio.SoundId.HasarAlma, transform.position);

            if (dice.Count == 0)
            {
                dead = true;
                BrokenDice.Core.Haptics.Death();
                Changed?.Invoke();
                Died?.Invoke();
                BrokenDice.Audio.SoundManager.Play(BrokenDice.Audio.SoundId.Olum, transform.position);
            }
            else
            {
                BrokenDice.Core.Haptics.Hurt();
                Changed?.Invoke();
            }

            return true;
        }

        /// <summary>Çatlayacak zar: önce eldekilerin en az yüzlüsü, elde yoksa havadaki en yakın zar.</summary>
        private ThrownDie PickVictim()
        {
            ThrownDie weakest = null;
            foreach (ThrownDie d in dice)
            {
                if (d.State != DieState.InHand) continue;
                if (weakest == null || d.Faces < weakest.Faces) weakest = d;
            }
            if (weakest != null) return weakest;

            ThrownDie nearest = null;
            float best = float.MaxValue;
            foreach (ThrownDie d in dice)
            {
                float dist = (d.transform.position - transform.position).sqrMagnitude;
                if (dist < best) { best = dist; nearest = d; }
            }
            return nearest;
        }

        private void SpawnCrackedDie(Vector3 from, Vector3 to, int dieFaces)
        {
            if (crackedDiePrefab == null) return;
            CrackedDiePickup pickup = Instantiate(crackedDiePrefab);
            pickup.Init(this, from, to, crackedDieLifetime + (Modifiers != null ? Modifiers.CrackedLifetimeBonus : 0f), dieFaces);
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
            if (!dead && dice.Count < maxDice) CreateDie(pickup.Faces);
            if (pickup != null)
            {
                PickupRestored?.Invoke(pickup.transform.position);
                BrokenDice.Audio.SoundManager.Play(BrokenDice.Audio.SoundId.CatlakZarToplama, pickup.transform.position);
            }
            Changed?.Invoke();
        }

        /// <summary>Çatlak zarın süresi dolunca çağrılır.</summary>
        public void PickupExpired(CrackedDiePickup pickup)
        {
            cracked.Remove(pickup);

            // Kemik Mayın Lütufu: kaybolan zar patlar (oyuncuya zarar vermez)
            float mine = Modifiers != null ? Modifiers.CrackedMineDamage : 0f;
            if (mine > 0f && pickup != null)
            {
                CombatUtility.Explode(pickup.transform.position, 3f, Mathf.RoundToInt(mine), pickup.gameObject, false);
            }
            if (pickup != null)
            {
                CrackedPickupExpired?.Invoke(pickup.transform.position);
                BrokenDice.Audio.SoundManager.Play(BrokenDice.Audio.SoundId.CatlakZarKaybolma, pickup.transform.position);
            }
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
                if (restore && !dead && dice.Count < maxDice) CreateDie(p.Faces);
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

            // Kayıp zarların en güçlüsü geri gelir
            List<int> missing = MissingFaces();
            int f = BrokenDice.Core.Loadout.StartingFaces;
            foreach (int m in missing) f = Mathf.Max(f, m);
            CreateDie(missing.Count > 0 ? f : BrokenDice.Core.Loadout.StartingFaces);
            Changed?.Invoke();
            return true;
        }

        private void CreateDie(int dieFaces)
        {
            if (diePrefab == null)
            {
                Debug.LogError("[Broken Dice] DiceHand: Zar prefabı atanmamış.", this);
                return;
            }

            ThrownDie die = Instantiate(diePrefab);
            die.name = "Die_d" + dieFaces;
            die.Faces = dieFaces;
            die.Stow();
            dice.Add(die);
        }
    }
}
