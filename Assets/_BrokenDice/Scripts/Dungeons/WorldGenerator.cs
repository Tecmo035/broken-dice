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

        /// <summary>Verilen numaralı zindanı üretir. Katalog ya da tema yoksa null.</summary>
        /// <summary>"Dünya-Bölüm" etiketinden (örn. 2, 5 → "2-5") bölüm numarası.</summary>
        public static int NumberOf(int world, int level)
        {
            WorldCatalog c = WorldCatalog.Instance;
            int per = c != null ? Mathf.Max(1, c.dungeonsPerWorld) : 9;
            return (Mathf.Max(1, world) - 1) * per + Mathf.Clamp(level, 1, per);
        }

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
