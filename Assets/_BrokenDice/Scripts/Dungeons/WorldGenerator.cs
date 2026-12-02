using UnityEngine;

namespace BrokenDice.Dungeons
{
    /// <summary>
    /// Bölüm numarasından (1, 2, 3 ... sonsuz) bölüm verisini o an üretir.
    /// 9 bölümlü dünyada: numara 1-9 = "1-1"..."1-9", 10-18 = "2-1"..."2-9" ... Her dünyanın son bölümü boss bölümüdür.
    /// </summary>
    public static class WorldGenerator
    {
        public static int WorldOf(int dungeonNumber, int perWorld = 9) => (Mathf.Max(1, dungeonNumber) - 1) / Mathf.Max(1, perWorld) + 1;
        public static int IndexInWorld(int dungeonNumber, int perWorld = 9) => (Mathf.Max(1, dungeonNumber) - 1) % Mathf.Max(1, perWorld) + 1;

        /// <summary>
        /// Bölüm numarasını eski dünya düzeninden (ör. dünya başına 5 bölüm) yenisine (9 bölüm) taşır.
        /// Dünya numarası korunur; dünyanın son (boss) bölümü yeni düzende de son bölüme, diğerleri orantılı yere düşer.
        /// Eski düzendeki ilerleme hiçbir zaman geri gitmez (taşınan numara en az eski dünyanın başıdır).
        /// </summary>
        public static int RemapDungeonNumber(int number, int oldPerWorld, int newPerWorld)
        {
            oldPerWorld = Mathf.Max(1, oldPerWorld);
            newPerWorld = Mathf.Max(1, newPerWorld);
            number = Mathf.Max(1, number);
            if (oldPerWorld == newPerWorld) return number;

            int world = WorldOf(number, oldPerWorld);
            int index = IndexInWorld(number, oldPerWorld);
            int newIndex = index >= oldPerWorld
                ? newPerWorld
                : Mathf.Clamp(Mathf.RoundToInt((index - 1) * (newPerWorld - 1) / (float)(oldPerWorld - 1)) + 1, 1, newPerWorld - 1);
            return (world - 1) * newPerWorld + newIndex;
        }

        /// <summary>"Dünya-Bölüm" etiketinden (örn. 2, 5 → "2-5") bölüm numarası.</summary>
        public static int NumberOf(int world, int level)
        {
            WorldCatalog c = WorldCatalog.Instance;
            int per = c != null ? Mathf.Max(1, c.dungeonsPerWorld) : 9;
            return (Mathf.Max(1, world) - 1) * per + Mathf.Clamp(level, 1, per);
        }

        /// <summary>Verilen numaralı zindanı üretir. Katalog ya da tema yoksa null.</summary>
        public static DungeonDefinition CreateDungeon(int dungeonNumber)
        {
            WorldCatalog c = WorldCatalog.Instance;
            if (c == null || c.themes == null || c.themes.Length == 0) return null;

            int per = Mathf.Max(1, c.dungeonsPerWorld);
            int w = WorldOf(dungeonNumber, per);
            int k = IndexInWorld(dungeonNumber, per);
            int wi = w - 1, ki = k - 1;

            RealmDefinition theme = c.themes[wi % c.themes.Length];

            DungeonDefinition d = ScriptableObject.CreateInstance<DungeonDefinition>();
            d.hideFlags = HideFlags.DontUnloadUnusedAsset; // Sahne değişince silinmesin
            d.name = $"Dungeon_{dungeonNumber}";
            d.realm = theme;
            d.number = dungeonNumber;
            d.isBossDungeon = k == per;
            d.displayName = d.isBossDungeon ? $"{w}-{k} · {theme.displayName} · BOSS" : $"{w}-{k} · {theme.displayName}";

            // Oda sayısı: her dünyada artar, bir noktada sabitlenir
            int min = Mathf.Min(c.firstWorldMinRooms + c.roomGrowthPerWorld * wi, c.roomCapMin);
            d.minRoomsOverride = min;
            d.maxRoomsOverride = min + c.roomSpread;
            // Boss bölümü: 2–3 oda ve ardından boss arenası
            d.bossApproachRooms = c.bossApproachRooms;

            // Zorluk: dünya içinde ve dünyalar arasında birlikte artar
            d.enemyHealthMultiplier = (1f + c.healthPerWorld * wi) * (1f + c.healthPerDungeon * ki);
            d.enemyCountMultiplier = Mathf.Min(c.countCap, (1f + c.countPerDungeon * ki) * (1f + c.countPerWorld * wi));
            d.eliteChanceBonus = Mathf.Min(c.eliteCap, c.elitePerDungeon * ki + c.elitePerWorld * wi);
            d.enemySpeedMultiplier = Mathf.Min(c.speedCap, 1f + c.speedPerDungeon * ki + c.speedPerWorld * wi);

            float worldGrowth = 1f + c.rewardGrowthPerWorld * wi;
            d.completionCurrency = Mathf.RoundToInt((d.isBossDungeon ? c.bossReward : c.baseReward + c.rewardPerDungeon * ki) * worldGrowth);

            return d;
        }
    }
}
