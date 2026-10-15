using UnityEngine;

namespace BrokenDice.Dungeons
{
    /// <summary>
    /// Sonsuz dünya kuralları (Resources/Dungeons/WorldCatalog).
    /// Her dünyanın tek bir teması ve 9 bölümü vardır: 1-1 ... 1-9, 2-1 ... 2-9 ...
    /// 9. bölümün son odası boss arenasıdır; boss yenilince o temanın kalıcı gücü kazanılır.
    /// Tema havuzu sırayla döner; oda sayısı ve zorluk dünya numarasıyla büyür.
    /// Yeni tema eklemek = yeni RealmDefinition (odaları + boss arenası) ve bu listeye eklemek.
    /// </summary>
    [CreateAssetMenu(menuName = "Broken Dice/Dünya Kataloğu (Sonsuz)", fileName = "WorldCatalog")]
    public class WorldCatalog : ScriptableObject
    {
        public const string ResourcePath = "Dungeons/WorldCatalog";

        [Header("Temalar (sırayla döner)")]
        public RealmDefinition[] themes;
        [Tooltip("Dünya başına bölüm sayısı. Son bölüm boss bölümüdür.")] public int dungeonsPerWorld = 9;

        [Header("Oda sayısı: 1. dünya 5–9, her dünya +2, en çok 15–19")]
        public int firstWorldMinRooms = 5;
        public int roomGrowthPerWorld = 2;
        public int roomSpread = 4;
        public int roomCapMin = 15;

        [Header("Zorluk: dünya içi (zindan başına) ve dünyalar arası artış")]
        public float healthPerDungeon = 0.1f;
        public float healthPerWorld = 0.35f;
        public float countPerDungeon = 0.06f;
        public float countPerWorld = 0.05f;
        public float countCap = 2f;
        public float elitePerDungeon = 0.03f;
        public float elitePerWorld = 0.05f;
        public float eliteCap = 0.6f;
        public float speedPerDungeon = 0.02f;
        public float speedPerWorld = 0.02f;
        public float speedCap = 1.4f;

        [Header("Ödül (Kırıntı)")]
        public int baseReward = 20;
        public int rewardPerDungeon = 8;
        [Tooltip("Her dünyada ödülün artış oranı (0,5 = %50).")] public float rewardGrowthPerWorld = 0.5f;
        public int bossReward = 60;

        private static WorldCatalog instance;

        public static WorldCatalog Instance
        {
            get
            {
                if (instance == null) instance = Resources.Load<WorldCatalog>(ResourcePath);
                return instance;
            }
        }
    }
}
