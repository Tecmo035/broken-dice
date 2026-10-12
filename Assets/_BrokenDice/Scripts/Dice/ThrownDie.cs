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

    /// <summary>
    /// Fırlatılan tek bir zar.
    /// Akış: ileri uçar → düşmana değince tepesinde döner → sonuç gelir, hasar verir → bumerang gibi geri döner → yakalanır.
    /// Duvara çarparsa orada kısa süre dönüp sonucunu atar (hasar yok) ve geri döner.
    /// </summary>
    public class ThrownDie : MonoBehaviour
    {
        [Header("Uçuş")]
        [SerializeField, Tooltip("İleri uçuş hızı (birim/sn).")] private float throwSpeed = 26f;
        [SerializeField, Tooltip("Hiçbir şeye çarpmazsa gideceği en uzak mesafe.")] private float range = 12f;
        [SerializeField, Tooltip("Çarpışma yarıçapı.")] private float hitRadius = 0.35f;
        [SerializeField, Tooltip("Geri dönüş hızı.")] private float returnSpeed = 30f;
        [SerializeField, Tooltip("Dönüşte saniyede eklenen hız.")] private float returnAcceleration = 25f;
        [SerializeField, Tooltip("Oyuncuya bu kadar yaklaşınca yakalanır.")] private float catchRadius = 1f;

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

        private static readonly RaycastHit[] Hits = new RaycastHit[16];

        private DiceHand owner;
        private Vector3 direction;
        private float travelled;
        private float timer;
        private IDamageable target;
        private Transform targetTransform;
        private Vector3 hoverOffset;
        private float currentReturnSpeed;
        private bool spinningOnWall;
        private float holdTimer;

        /// <summary>Zarın durumu.</summary>
        public DieState State { get; private set; } = DieState.InHand;

        /// <summary>Son atılan sonuç.</summary>
        public int LastRoll { get; private set; }

        private float SpeedMultiplier => owner != null && owner.Modifiers != null ? owner.Modifiers.ThrowSpeedMultiplier : 1f;
        private float SpinMultiplier => owner != null && owner.Modifiers != null ? owner.Modifiers.SpinTimeMultiplier : 1f;

        /// <summary>Zarı verilen yönde fırlatır.</summary>
        public void Launch(DiceHand hand, Vector3 origin, Vector3 aimDirection)
        {
            owner = hand;
            aimDirection.y = 0f;
            direction = aimDirection.sqrMagnitude > 0.0001f ? aimDirection.normalized : hand.transform.forward;

            transform.position = origin;
            travelled = 0f;
            holdTimer = 0f;
            target = null;
            targetTransform = null;
            State = DieState.Outbound;
            gameObject.SetActive(true);
        }

        /// <summary>Zarı ele geri koyar (görünmez olur).</summary>
        public void Stow()
        {
            State = DieState.InHand;
            target = null;
            targetTransform = null;
            gameObject.SetActive(false);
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

            // Görsel dönüş: düşman üstünde hızlı, uçarken yuvarlanır gibi
            Transform v = visual != null ? visual : transform;
            float speed = State == DieState.Spinning ? spinSpeed : 720f;
            v.Rotate(new Vector3(0.7f, 1f, 0.3f), speed * dt, Space.Self);
        }

        // ---------------------------------------------------------------- Uçuş

        private void UpdateOutbound(float dt)
        {
            float step = throwSpeed * SpeedMultiplier * dt;

            if (CastForward(step, out RaycastHit hit, out IDamageable damageable))
            {
                transform.position += direction * Mathf.Max(0f, hit.distance);

                if (damageable != null)
                {
                    // Kalkan gibi özel durumlar: zar sonuç atmadan geri seker
                    IDieContactHandler contact = hit.collider.GetComponentInParent<IDieContactHandler>();
                    if (contact != null && contact.OnDieContact(direction) == DieContactResult.Deflect)
                    {
                        DamageNumbers.Show(transform.position + Vector3.up * 0.4f, "ENGELLENDİ", UITextKey.Hint, 1f, 40f);
                        BeginReturn();
                        return;
                    }
                    BeginSpin(damageable, hit.collider.transform);
                }
                else BeginWallSpin();
                return;
            }

            transform.position += direction * step;
            travelled += step;

            if (travelled >= range) BeginReturn();
        }

        /// <summary>Önündeki ilk engeli bulur (oyuncunun kendisi ve ölü düşmanlar hariç).</summary>
        private bool CastForward(float distance, out RaycastHit best, out IDamageable bestDamageable)
        {
            best = default;
            bestDamageable = null;
            bool found = false;

            int count = Physics.SphereCastNonAlloc(transform.position, hitRadius, direction, Hits, distance, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                Collider col = Hits[i].collider;
                if (col == null) continue;
                if (owner != null && col.GetComponentInParent<DiceHand>() == owner) continue;

                IDamageable damageable = col.GetComponentInParent<IDamageable>();
                if (damageable != null && !damageable.IsAlive) continue;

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
            target = damageable;
            targetTransform = damageable is Component c ? c.transform : hitTransform;
            spinningOnWall = false;

            // Aynı düşmana birden fazla zar gelirse üst üste binmesinler
            Vector2 r = Random.insideUnitCircle * 0.4f;
            hoverOffset = new Vector3(r.x, Random.Range(0f, 0.3f), r.y);

            timer = spinDuration * SpinMultiplier;
            State = DieState.Spinning;
        }

        private void BeginWallSpin()
        {
            target = null;
            targetTransform = null;
            spinningOnWall = true;
            timer = wallSpinDuration * SpinMultiplier;
            State = DieState.Spinning;
        }

        private void UpdateSpin(float dt)
        {
            if (targetTransform != null)
            {
                Vector3 goal = targetTransform.position + Vector3.up * hoverHeight + hoverOffset;
                transform.position = Vector3.Lerp(transform.position, goal, 1f - Mathf.Exp(-followSharpness * dt));
            }

            // Zar Yutan gibi düşmanlar zarı sonuçtan sonra bir süre tutar
            if (holdTimer > 0f)
            {
                holdTimer -= dt;
                if (holdTimer <= 0f || targetTransform == null || target == null || !target.IsAlive) BeginReturn();
                return;
            }

            timer -= dt;
            if (timer <= 0f) Resolve();
        }

        /// <summary>Sonucu atar, hasarı uygular ve geri dönüşü başlatır.</summary>
        private void Resolve()
        {
            int faces = owner != null ? owner.Faces : 6;
            LastRoll = Random.Range(1, faces + 1);
            bool isMax = LastRoll >= faces;

            DamageNumbers.ShowRoll(transform.position + Vector3.up * 0.5f, LastRoll, isMax);

            if (!spinningOnWall && target != null && target.IsAlive && targetTransform != null)
            {
                int damage = DamageCalculator.Calculate(LastRoll, faces, owner != null ? owner.Modifiers : null, out bool critical);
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
                    DamageNumbers.ShowDamage(point, damage, critical);
                    PlayFeedback(critical);
                }

                // Zarı tutan düşman
                IDieHoldHandler holder = targetTransform.GetComponent<IDieHoldHandler>();
                float hold = holder != null && target.IsAlive ? holder.GetHoldTime() : 0f;
                if (hold > 0f)
                {
                    holdTimer = hold;
                    DamageNumbers.Show(transform.position + Vector3.up * 0.4f, "TUTULDU", UITextKey.Hint, 1f, 40f);
                    return;
                }
            }

            BeginReturn();
        }

        private void PlayFeedback(bool critical)
        {
            if (IsometricCameraRig.Main != null)
            {
                IsometricCameraRig.Main.Shake(critical ? criticalShake : normalShake, critical ? criticalShakeTime : normalShakeTime);
            }
            HitStop.Play(critical ? criticalHitStop : normalHitStop);
        }

        // ---------------------------------------------------------------- Dönüş

        private void BeginReturn()
        {
            holdTimer = 0f;
            target = null;
            targetTransform = null;
            currentReturnSpeed = returnSpeed * SpeedMultiplier * 0.6f;
            State = DieState.Returning;
        }

        private void UpdateReturn(float dt)
        {
            if (owner == null || !owner.IsAlive)
            {
                Stow();
                return;
            }

            Vector3 goal = owner.ThrowOrigin;
            float maxSpeed = returnSpeed * SpeedMultiplier * 1.5f;
            currentReturnSpeed = Mathf.Min(currentReturnSpeed + returnAcceleration * dt, maxSpeed);

            // Geri dönerken engellerden geçer (oyuncu zarını hiç kaybetmesin)
            transform.position = Vector3.MoveTowards(transform.position, goal, currentReturnSpeed * dt);

            if (Vector3.Distance(transform.position, goal) <= catchRadius)
            {
                owner.Catch(this);
            }
        }
    }
}
