using System;
using BrokenDice.Combat;

namespace BrokenDice.Core
{
    /// <summary>Kalıcı statlar.</summary>
    public enum StatType
    {
        None = 0,
        Strength = 1,   // Güç
        Agility = 2,    // Çeviklik
        Intellect = 3,  // Zekâ
        Vitality = 4,   // Dayanıklılık
    }

    /// <summary>
    /// Oyuncunun kalıcı stat seviyeleri (Sığınak'ta Eğitmen'den yükseltilir).
    /// Her stat iki şey yapar: Lütuf ve eşya şartlarını açar + küçük bir kalıcı bonus verir.
    /// Bonuslar başlangıç seviyesinin (5) üstündeki her seviye için eklenir.
    /// </summary>
    public static class PlayerStats
    {
        public const int StartingValue = 5;

        // Seviye başına bonuslar
        public const float StrengthDamagePerLevel = 0.5f;     // Taban hasara +0,5
        public const float AgilitySpeedPerLevel = 0.01f;      // Zar hızı +%1
        public const float IntellectSpinPerLevel = 0.01f;     // Dönme süresi -%1
        public const float VitalityInvulPerLevel = 0.02f;     // Dokunulmazlık +0,02 sn
        public const float VitalityCrackedPerLevel = 0.1f;    // Çatlak zar +0,1 sn yerde kalır

        public static int Strength { get; private set; } = StartingValue;
        public static int Agility { get; private set; } = StartingValue;
        public static int Intellect { get; private set; } = StartingValue;
        public static int Vitality { get; private set; } = StartingValue;

        public static readonly StatType[] All = { StatType.Strength, StatType.Agility, StatType.Intellect, StatType.Vitality };

        public static event Action Changed;

        public static int Get(StatType stat)
        {
            switch (stat)
            {
                case StatType.Strength: return Strength;
                case StatType.Agility: return Agility;
                case StatType.Intellect: return Intellect;
                case StatType.Vitality: return Vitality;
                default: return int.MaxValue;
            }
        }

        public static void Set(StatType stat, int value)
        {
            value = Math.Max(StartingValue, value);
            switch (stat)
            {
                case StatType.Strength: Strength = value; break;
                case StatType.Agility: Agility = value; break;
                case StatType.Intellect: Intellect = value; break;
                case StatType.Vitality: Vitality = value; break;
                default: return;
            }
            Changed?.Invoke();
        }

        /// <summary>Şart tutuyor mu? (StatType.None her zaman tutar.)</summary>
        public static bool Meets(StatType stat, int required) => stat == StatType.None || Get(stat) >= required;

        /// <summary>Statların kalıcı bonuslarını çarpanlara ekler (BoonInventory her yeniden hesaplamada çağırır).</summary>
        public static void ApplyBonuses(CombatModifiers m)
        {
            if (m == null) return;
            m.StrengthBonus += Above(Strength) * StrengthDamagePerLevel;
            m.ThrowSpeedMultiplier += Above(Agility) * AgilitySpeedPerLevel;
            m.SpinTimeMultiplier -= Above(Intellect) * IntellectSpinPerLevel;
            m.InvulnerabilityBonus += Above(Vitality) * VitalityInvulPerLevel;
            m.CrackedLifetimeBonus += Above(Vitality) * VitalityCrackedPerLevel;
        }

        /// <summary>Verilen seviyedeki toplam bonusun okunur hâli (Eğitmen ekranı için).</summary>
        public static string BonusText(StatType stat, int level)
        {
            int n = Above(level);
            switch (stat)
            {
                case StatType.Strength: return $"Taban hasar +{n * StrengthDamagePerLevel:0.#}";
                case StatType.Agility: return $"Zar hızı +%{n * AgilitySpeedPerLevel * 100f:0}";
                case StatType.Intellect: return $"Dönme süresi -%{n * IntellectSpinPerLevel * 100f:0}";
                case StatType.Vitality: return $"Dokunulmazlık +{n * VitalityInvulPerLevel:0.##} sn, çatlak zar +{n * VitalityCrackedPerLevel:0.#} sn";
                default: return "";
            }
        }

        public static string DisplayName(StatType stat)
        {
            switch (stat)
            {
                case StatType.Strength: return "Güç";
                case StatType.Agility: return "Çeviklik";
                case StatType.Intellect: return "Zekâ";
                case StatType.Vitality: return "Dayanıklılık";
                default: return "";
            }
        }

        /// <summary>Kayıttan yükleme.</summary>
        public static void Load(int strength, int agility, int intellect, int vitality)
        {
            Strength = Math.Max(StartingValue, strength);
            Agility = Math.Max(StartingValue, agility);
            Intellect = Math.Max(StartingValue, intellect);
            Vitality = Math.Max(StartingValue, vitality);
            Changed?.Invoke();
        }

        public static void Reset() => Load(StartingValue, StartingValue, StartingValue, StartingValue);

        private static int Above(int level) => Math.Max(0, level - StartingValue);
    }
}
