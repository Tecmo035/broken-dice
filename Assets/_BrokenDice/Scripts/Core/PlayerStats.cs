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

        // Dayanıklılık zarı: 10. seviyede +1, 15. seviyede +1 daha (kalıcı, Loadout'a eklenir)
        public const int VitalityDiceThresholdStart = 5;       // Eşik sayımının başladığı seviye
        public const int VitalityDiceThresholdStep = 5;        // Her kaç seviyede bir zar
        public const int VitalityMaxBonusDice = 2;             // Dayanıklılıktan en fazla kaç zar
        private const string VitalityDiceSource = "Dayanıklılık";

        public static int Strength { get; private set; } = StartingValue;
        public static int Agility { get; private set; } = StartingValue;
        public static int Intellect { get; private set; } = StartingValue;
        public static int Vitality { get; private set; } = StartingValue;

        /// <summary>
        /// Dayanıklılık eşiklerinden şimdiye kadar "tüketilen" zar hakkı (kayıtta tutulur).
        /// Zar tavanı doluyken verilemeyen hak da tüketilmiş sayılır; böylece bir eşiğe asla iki kez zar verilmez.
        /// </summary>
        public static int VitalityDiceGranted { get; private set; }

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
            // Dayanıklılık arttıysa yeni eşiğin kalıcı zarını ver (kaydı çağıran taraf yazar, örn. Eğitmen)
            if (stat == StatType.Vitality) SyncVitalityDice();
            Changed?.Invoke();
        }

        /// <summary>Verilen Dayanıklılık seviyesinin hak ettiği bonus zar sayısı (5→0, 10→1, 15 ve üstü→2).</summary>
        public static int VitalityBonusDice(int vitality)
        {
            int dice = (vitality - VitalityDiceThresholdStart) / VitalityDiceThresholdStep; // tamsayı bölme
            return Math.Max(0, Math.Min(dice, VitalityMaxBonusDice));
        }

        /// <summary>
        /// Dayanıklılığın hak ettiği ama henüz verilmemiş kalıcı zarları Loadout'a ekler.
        /// Zarlar asla azalmadığı için sayaç yalnızca artar; Loadout tavanda olduğundan GrantPermanentDie false
        /// dönse bile eşik tüketilmiş sayılır (sonradan tekrar denenmez). Kaydetmez.
        /// </summary>
        /// <returns>En az bir zar gerçekten eklendiyse true (çağıran kaydı yazmalı ve eli yeniden kurmalı).</returns>
        public static bool SyncVitalityDice()
        {
            bool added = false;
            int target = VitalityBonusDice(Vitality);
            while (VitalityDiceGranted < target)
            {
                if (Loadout.GrantPermanentDie(Loadout.StartingFaces, VitalityDiceSource)) added = true;
                VitalityDiceGranted++;
            }
            return added;
        }

        /// <summary>Kayıttan yükleme: tüketilmiş Dayanıklılık zarı sayacı (eski kayıtlarda 0).</summary>
        public static void LoadVitalityDiceGranted(int granted)
        {
            VitalityDiceGranted = Math.Max(0, granted);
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
                case StatType.Vitality:
                {
                    string text = $"Dokunulmazlık +{n * VitalityInvulPerLevel:0.##} sn, çatlak zar +{n * VitalityCrackedPerLevel:0.#} sn";
                    int bonusDice = VitalityBonusDice(level);
                    return bonusDice > 0 ? $"{text}, +{bonusDice} zar" : text;
                }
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

        public static void Reset()
        {
            VitalityDiceGranted = 0;
            Load(StartingValue, StartingValue, StartingValue, StartingValue);
        }

        /// <summary>Bir sonraki Dayanıklılık zarının açılacağı seviye; bütün zarlar alındıysa -1 (Eğitmen ipucu için).</summary>
        public static int NextVitalityDiceLevel(int vitality)
        {
            int current = VitalityBonusDice(vitality);
            if (current >= VitalityMaxBonusDice) return -1;
            return VitalityDiceThresholdStart + (current + 1) * VitalityDiceThresholdStep;
        }

        private static int Above(int level) => Math.Max(0, level - StartingValue);
    }
}
