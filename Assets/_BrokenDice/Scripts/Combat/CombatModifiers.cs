using UnityEngine;

namespace BrokenDice.Combat
{
    /// <summary>
    /// Oyuncunun hasar ve zar davranışını değiştiren çarpanlar.
    /// Inspector'daki değerler TABANDIR; Lütuflar (BoonInventory) ve ileride eşyalar/statlar bunun üstüne ekler.
    /// Her değişiklikte ResetToBase() + katkılar uygulanır, böylece bir Lütuf çıkarılınca etkisi temizce geri alınır.
    /// </summary>
    public class CombatModifiers : MonoBehaviour
    {
        [Header("Hasar (taban)")]
        [SerializeField, Tooltip("Güç statından gelen taban hasar bonusu (taban 10'a eklenir).")] private float strengthBonus = 0f;
        [SerializeField, Tooltip("Eşyalardan gelen toplam hasar çarpanı.")] private float itemMultiplier = 1f;
        [SerializeField, Tooltip("Lütuflardan gelen toplam hasar çarpanı.")] private float buffMultiplier = 1f;
        [SerializeField, Tooltip("Kritik vuruş çarpanı.")] private float criticalMultiplier = 2f;
        [SerializeField, Tooltip("Kritik için en yüksek yüzden kaç aşağısı da sayılsın (0 = sadece en yüksek).")] private int critFaceBonus = 0;
        [SerializeField, Tooltip("Zarın atabileceği en düşük sonuç.")] private int minRoll = 1;

        [Header("Zar (taban)")]
        [SerializeField, Tooltip("Çeviklik: zarın gidiş ve dönüş hızı çarpanı.")] private float throwSpeedMultiplier = 1f;
        [SerializeField, Tooltip("Zekâ: zarın dönme süresi çarpanı (küçük = daha hızlı sonuç).")] private float spinTimeMultiplier = 1f;

        [Header("Hayatta kalma (taban)")]
        [SerializeField, Tooltip("Vurulduktan sonraki dokunulmazlığa eklenen süre.")] private float invulnerabilityBonus = 0f;
        [SerializeField, Tooltip("Çatlak zarın yerde kalma süresine eklenen süre.")] private float crackedLifetimeBonus = 0f;
        [SerializeField, Tooltip("Dash bekleme süresi çarpanı.")] private float dashCooldownMultiplier = 1f;

        [SerializeField, Tooltip("Zarın vurduğu düşmanı yerinde tutma süresi (Zincir gücü).")] private float rootOnHitSeconds = 0f;

        [Header("Ekonomi (taban)")]
        [SerializeField, Tooltip("Toplanan Kırıntı çarpanı.")] private float currencyGainMultiplier = 1f;

        // Anlık değerler (taban + katkılar)
        public float StrengthBonus { get; set; }
        public float ItemMultiplier { get; set; }
        public float BuffMultiplier { get; set; }
        public float CriticalMultiplier { get; set; }
        public int CritFaceBonus { get; set; }
        public int MinRoll { get; set; }
        public float ThrowSpeedMultiplier { get; set; }
        public float SpinTimeMultiplier { get; set; }
        public float InvulnerabilityBonus { get; set; }
        public float CrackedLifetimeBonus { get; set; }
        public float DashCooldownMultiplier { get; set; }
        public float CurrencyGainMultiplier { get; set; }
        public float RootOnHitSeconds { get; set; }

        // Öfke (ulti) sırasında geçici değerler. ResetToBase bunlara dokunmaz; PlayerRage açıp kapatır.
        /// <summary>Öfke: hasar çarpanı (normalde 1).</summary>
        public float RageDamageMultiplier { get; set; } = 1f;
        /// <summary>Öfke: zarın dönme süresi çarpanı (küçük = daha hızlı sonuç; normalde 1).</summary>
        public float RageSpinMultiplier { get; set; } = 1f;
        /// <summary>Öfke: en düşük sonucun zar yüzüne oranı (0,5 = d6'da en az 3; normalde 0).</summary>
        public float RageMinRollFraction { get; set; }

        // Davranış değiştiren Lütuflar (tabanı hep 0; sadece Lütuf ve eşyalar açar)
        /// <summary>Seken Zar: sonuçtan sonra kaç kez başka düşmana sekeceği.</summary>
        public int RicochetCount { get; set; }
        /// <summary>Patlayan Talih: kritik vuruşta patlama yarıçapı (0 = kapalı).</summary>
        public float CritExplosionRadius { get; set; }
        /// <summary>Zehirli Kemik: vurulan düşmana saniyelik zehir hasarı.</summary>
        public float PoisonDamagePerSecond { get; set; }
        /// <summary>Dönen Bıçak: dönen zarın çevresine her vuruşta verdiği hasar.</summary>
        public float SpinAuraDamage { get; set; }
        /// <summary>Kemik Mayın: toplanmayan çatlak zarın patlama hasarı.</summary>
        public float CrackedMineDamage { get; set; }
        /// <summary>Çürüme (Yüz Gücü): zarın değdiği yerde kalan alanın saniyelik zehir hasarı.</summary>
        public float RotPoolDamage { get; set; }

        private void Awake()
        {
            ResetToBase();
        }

        /// <summary>Tüm değerleri Inspector'daki tabana döndürür.</summary>
        public void ResetToBase()
        {
            StrengthBonus = strengthBonus;
            ItemMultiplier = itemMultiplier;
            BuffMultiplier = buffMultiplier;
            CriticalMultiplier = criticalMultiplier;
            CritFaceBonus = critFaceBonus;
            MinRoll = minRoll;
            ThrowSpeedMultiplier = throwSpeedMultiplier;
            SpinTimeMultiplier = spinTimeMultiplier;
            InvulnerabilityBonus = invulnerabilityBonus;
            CrackedLifetimeBonus = crackedLifetimeBonus;
            DashCooldownMultiplier = dashCooldownMultiplier;
            CurrencyGainMultiplier = currencyGainMultiplier;
            RootOnHitSeconds = rootOnHitSeconds;
            RicochetCount = 0;
            CritExplosionRadius = 0f;
            PoisonDamagePerSecond = 0f;
            SpinAuraDamage = 0f;
            CrackedMineDamage = 0f;
            RotPoolDamage = 0f;
        }

        /// <summary>Uygulama sonrası değerlerin mantıklı aralıkta kalmasını sağlar.</summary>
        public void Clamp()
        {
            ThrowSpeedMultiplier = Mathf.Max(0.2f, ThrowSpeedMultiplier);
            SpinTimeMultiplier = Mathf.Clamp(SpinTimeMultiplier, 0.2f, 3f);
            DashCooldownMultiplier = Mathf.Clamp(DashCooldownMultiplier, 0.2f, 3f);
            MinRoll = Mathf.Max(1, MinRoll);
            CritFaceBonus = Mathf.Max(0, CritFaceBonus);
        }

#if UNITY_EDITOR
        // Play modunda Inspector'dan taban değiştirilince anında yansısın
        private void OnValidate()
        {
            if (!Application.isPlaying) return;
            // Lütuflar varsa onlar da yeniden uygulanır
            BrokenDice.Boons.BoonInventory boons = GetComponent<BrokenDice.Boons.BoonInventory>();
            if (boons != null) boons.Recalculate();
            else ResetToBase();
        }
#endif
    }
}
