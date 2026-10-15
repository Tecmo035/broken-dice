using UnityEngine;

namespace BrokenDice.Combat
{
    /// <summary>
    /// Hasar formülü (oyun tasarım belgesindeki kural):
    /// Hasar = (Taban 10 + Güç bonusu) × Zar Çarpanı × Eşya × Lütuf × Kader Payı × Kritik
    /// Zar Çarpanı = 1 + (sonuç − 1) × 0,2  → zar sonucu hasarın sadece bir etkenidir.
    /// </summary>
    public static class DamageCalculator
    {
        /// <summary>Taban hasar.</summary>
        public const float BaseDamage = 10f;

        /// <summary>Zar sonucundaki her bir artışın çarpana etkisi.</summary>
        public const float RollStep = 0.2f;

        /// <summary>Zar sonucunun hasar çarpanı. d6: 1,0–2,0 / d20: 1,0–4,8</summary>
        public static float RollMultiplier(int roll) => 1f + (Mathf.Max(1, roll) - 1) * RollStep;

        /// <summary>Zarın en yüksek yüzü geldiyse kritiktir.</summary>
        public static bool IsCritical(int roll, int faces, int critFaceBonus = 0) => roll >= faces - Mathf.Max(0, critFaceBonus);

        /// <summary>Bir zar atışının vereceği hasarı hesaplar.</summary>
        public static int Calculate(int roll, int faces, CombatModifiers modifiers, out bool isCritical)
        {
            isCritical = IsCritical(roll, faces, modifiers != null ? modifiers.CritFaceBonus : 0);

            float strength = modifiers != null ? modifiers.StrengthBonus : 0f;
            float item = modifiers != null ? modifiers.ItemMultiplier : 1f;
            float buff = modifiers != null ? modifiers.BuffMultiplier : 1f;
            float crit = modifiers != null ? modifiers.CriticalMultiplier : 2f;
            float fate = modifiers != null ? modifiers.FateMultiplier : 1f;

            float damage = (BaseDamage + strength) * RollMultiplier(roll) * item * buff * fate;
            if (isCritical) damage *= crit;

            return Mathf.Max(1, Mathf.RoundToInt(damage));
        }
    }
}
