using UnityEngine;

namespace BrokenDice.Enemies
{
    /// <summary>Elit özellik türleri.</summary>
    public enum EliteAffixType
    {
        Swift,      // Hızlı
        Tough,      // Kalın Derili
        Volatile,   // Ölünce Patlayan
        Summoner,   // Çağırıcı
        Armored,    // Zırhlı: düşük zar sonucu seker
        DiceEater,  // Zar Yutan: zarı bir süre tutar
        Parity,     // Sayı Laneti: sadece tek ya da çift sayı işler
    }

    /// <summary>
    /// Bir elit özelliği (veri dosyası). Herhangi bir düşman elit olunca havuzdan 1-2 özellik alır.
    /// Oluşturmak için: Create > Broken Dice > Elit Özellik
    /// </summary>
    [CreateAssetMenu(menuName = "Broken Dice/Elit Özellik", fileName = "Affix_")]
    public class EliteAffix : ScriptableObject
    {
        public EliteAffixType type;
        [Tooltip("Düşmanın üstünde yazacak isim.")] public string displayName = "Özellik";

        [Header("Hızlı")]
        public float speedMultiplier = 1.5f;

        [Header("Kalın Derili")]
        public float healthMultiplier = 2f;

        [Header("Ölünce Patlayan")]
        public float explosionRadius = 2.6f;
        public float explosionDelay = 0.9f;

        [Header("Çağırıcı")]
        public GameObject minionPrefab;
        public float summonInterval = 6f;
        public int summonCount = 2;
        public int maxMinions = 4;

        [Header("Zırhlı")]
        [Tooltip("Zarın en düşük bu oranı seker. d6'da 0,34 → 1-2, d20'de 1-6.")] [Range(0f, 0.9f)] public float armorFraction = 0.34f;

        [Header("Zar Yutan")]
        public float holdTime = 2f;

        /// <summary>Özelliği düşmana uygular ve üstünde yazacak ismi döndürür.</summary>
        public string Apply(EnemyController enemy)
        {
            switch (type)
            {
                case EliteAffixType.Swift:
                    enemy.SpeedMultiplier *= speedMultiplier;
                    break;

                case EliteAffixType.Tough:
                    enemy.Health.SetMax(Mathf.RoundToInt(enemy.Health.Max * healthMultiplier), true);
                    break;

                case EliteAffixType.Volatile:
                    float radius = explosionRadius, delay = explosionDelay;
                    enemy.Killed += e => DelayedExplosion.Spawn(e.transform.position, radius, delay, 1);
                    break;

                case EliteAffixType.Summoner:
                    enemy.gameObject.AddComponent<SummonerAffix>().Setup(minionPrefab, summonInterval, summonCount, maxMinions);
                    break;

                case EliteAffixType.Armored:
                    enemy.gameObject.AddComponent<ArmoredAffix>().Setup(armorFraction);
                    break;

                case EliteAffixType.DiceEater:
                    enemy.gameObject.AddComponent<DiceEaterAffix>().Setup(holdTime);
                    break;

                case EliteAffixType.Parity:
                    // İsim rastgele seçilen tek/çift kuralına göre değişir
                    return enemy.gameObject.AddComponent<ParityAffix>().Label;
            }

            return displayName;
        }
    }
}
