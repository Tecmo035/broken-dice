using BrokenDice.Rooms;
using UnityEngine;

namespace BrokenDice.Dungeons
{
    /// <summary>
    /// Bir diyarın verisi (örn. Mahzen): odaları, oda sayısı aralığı ve 5 zindanı.
    /// Her diyarın kendi görünümü, düşmanları ve bossu vardır; 5. zindanı boss zindanıdır.
    /// </summary>
    [CreateAssetMenu(menuName = "Broken Dice/Diyar", fileName = "Realm_")]
    public class RealmDefinition : ScriptableObject
    {
        [Header("Kimlik")]
        public string displayName = "Mahzen";
        [Tooltip("1 = Mahzen, 2 = Çürük Orman, 3 = Yıkık Katedral...")] public int realmIndex = 1;
        [Tooltip("Diyarın ana rengi (ileride ışık ve UI için).")] public Color themeColor = new Color(0.3f, 0.6f, 0.35f);

        [Header("Oda sayısı (elit oda dahil)")]
        [Tooltip("Mahzen 5, Orman 7, Katedral 9")] public int minRooms = 5;
        [Tooltip("Mahzen 9, Orman 11, Katedral 13")] public int maxRooms = 9;

        [Header("Odalar")]
        [Tooltip("Normal odalar bu havuzdan rastgele seçilir.")] public Room[] normalRooms;
        [Tooltip("Zindanın son odası (elit) bu havuzdan seçilir.")] public Room[] eliteRooms;
        [Tooltip("Boss bölümünün son odası.")] public Room bossArena;

        [Header("Mini boss")]
        [Tooltip("Dünya içi bölüm sırası (ör. 8 = 1-8). 0 ise bu diyarda mini boss yok.")] public int miniBossDungeonIndex;
        [Tooltip("Mini boss bölümünde elit oda yerine açılacak arena. Boşsa özellik kapalı.")] public Room miniBossRoom;

        [Header("Kalıcı güç")]
        [Tooltip("Bu temanın bossu yenilince kazanılan kalıcı güç (stat şartsız, her bölüme takılı başlar).")]
        public BrokenDice.Boons.BoonDefinition facePower;

        [Header("Zindanlar (sırayla)")]
        public DungeonDefinition[] dungeons;
    }
}
