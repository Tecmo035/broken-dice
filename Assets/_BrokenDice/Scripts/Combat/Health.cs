using System;
using UnityEngine;

namespace BrokenDice.Combat
{
    /// <summary>
    /// Oyuncu ve düşmanların ortak can bileşeni.
    /// Hasar, iyileşme ve ölüm olaylarını yayınlar; görsel geri bildirimler bu olaylara bağlanır.
    /// </summary>
    public class Health : MonoBehaviour, IDamageable
    {
        [SerializeField, Tooltip("Azami can.")]
        private int maxHealth = 80;

        [SerializeField, Tooltip("Hasar aldıktan sonraki dokunulmazlık süresi (saniye). 0 = dokunulmazlık yok.")]
        private float invulnerabilityAfterHit = 0f;

        /// <summary>Azami can.</summary>
        public int Max => maxHealth;

        /// <summary>Şu anki can.</summary>
        public int Current { get; private set; }

        /// <summary>Hayatta mı?</summary>
        public bool IsAlive => Current > 0;

        /// <summary>Şu an hasar alamıyor mu? (vuruş sonrası süre ya da dışarıdan eklenen koşul)</summary>
        public bool IsInvulnerable => invulnerableTimer > 0f || (ExtraInvulnerability != null && ExtraInvulnerability());

        /// <summary>Dışarıdan eklenen dokunulmazlık koşulu. Örnek: oyuncu kaçınma hamlesindeyken.</summary>
        public Func<bool> ExtraInvulnerability { get; set; }

        /// <summary>Hasar işlendiğinde çağrılır.</summary>
        public event Action<DamageInfo> Damaged;

        /// <summary>Herhangi bir Health hasar aldığında (öfke barı gibi genel dinleyiciler için).</summary>
        public static event Action<Health, DamageInfo> AnyDamaged;

        /// <summary>İyileşme olduğunda çağrılır (iyileşen miktar).</summary>
        public event Action<int> Healed;

        /// <summary>Can sıfıra indiğinde bir kez çağrılır.</summary>
        public event Action Died;

        /// <summary>Can ya da azami can değiştiğinde çağrılır (şu anki, azami).</summary>
        public event Action<int, int> Changed;

        private float invulnerableTimer;

        private void Awake()
        {
            Current = maxHealth;
        }

        private void Update()
        {
            if (invulnerableTimer > 0f)
            {
                invulnerableTimer -= Time.deltaTime;
            }
        }

        /// <inheritdoc/>
        public bool TakeDamage(DamageInfo info)
        {
            if (!IsAlive || IsInvulnerable || info.Amount <= 0)
            {
                return false;
            }

            Current = Mathf.Max(0, Current - info.Amount);
            invulnerableTimer = invulnerabilityAfterHit;

            Damaged?.Invoke(info);
            AnyDamaged?.Invoke(this, info);
            Changed?.Invoke(Current, maxHealth);

            if (Current == 0)
            {
                Died?.Invoke();
            }

            return true;
        }

        /// <summary>Canı artırır, azami canı geçmez.</summary>
        public void Heal(int amount)
        {
            if (!IsAlive || amount <= 0) return;

            int before = Current;
            Current = Mathf.Min(maxHealth, Current + amount);

            if (Current != before)
            {
                Healed?.Invoke(Current - before);
                Changed?.Invoke(Current, maxHealth);
            }
        }

        /// <summary>Azami canı değiştirir. İstenirse can da tamamen doldurulur.</summary>
        public void SetMax(int newMax, bool fill)
        {
            maxHealth = Mathf.Max(1, newMax);
            Current = fill ? maxHealth : Mathf.Min(Current, maxHealth);
            Changed?.Invoke(Current, maxHealth);
        }

        /// <summary>Canı tamamen doldurur ve dokunulmazlığı sıfırlar (yeniden başlama için).</summary>
        public void ResetHealth()
        {
            Current = maxHealth;
            invulnerableTimer = 0f;
            Changed?.Invoke(Current, maxHealth);
        }
    }
}
