using UnityEngine;

namespace BrokenDice.Combat
{
    /// <summary>
    /// Oyuncunun hasar ve zar davranışını değiştiren çarpanlar.
    /// Şimdilik Inspector'dan elle ayarlanır; ileride statlar, eşyalar ve Lütuflar bu değerleri yazacak.
    /// </summary>
    public class CombatModifiers : MonoBehaviour
    {
        [Header("Hasar")]
        [SerializeField, Tooltip("Güç statından gelen taban hasar bonusu (taban 10'a eklenir).")]
        private float strengthBonus = 0f;

        [SerializeField, Tooltip("Eşyalardan gelen toplam hasar çarpanı.")]
        private float itemMultiplier = 1f;

        [SerializeField, Tooltip("Lütuflardan gelen toplam hasar çarpanı.")]
        private float buffMultiplier = 1f;

        [SerializeField, Tooltip("Kritik vuruş çarpanı (zarın en yüksek yüzü gelince).")]
        private float criticalMultiplier = 2f;

        [Header("Zar")]
        [SerializeField, Tooltip("Çeviklik: zarın gidiş ve dönüş hızı çarpanı.")]
        private float throwSpeedMultiplier = 1f;

        [SerializeField, Tooltip("Zekâ: zarın düşman üstünde dönme süresi çarpanı (küçük = daha hızlı sonuç).")]
        private float spinTimeMultiplier = 1f;

        public float StrengthBonus { get => strengthBonus; set => strengthBonus = value; }
        public float ItemMultiplier { get => itemMultiplier; set => itemMultiplier = value; }
        public float BuffMultiplier { get => buffMultiplier; set => buffMultiplier = value; }
        public float CriticalMultiplier { get => criticalMultiplier; set => criticalMultiplier = value; }
        public float ThrowSpeedMultiplier { get => throwSpeedMultiplier; set => throwSpeedMultiplier = Mathf.Max(0.1f, value); }
        public float SpinTimeMultiplier { get => spinTimeMultiplier; set => spinTimeMultiplier = Mathf.Max(0.1f, value); }
    }
}
