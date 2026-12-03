using BrokenDice.Rooms;
using UnityEngine;

namespace BrokenDice.Dungeons
{
    /// <summary>
    /// Bir diyarın verisi (örn. Mahzen): odaları, oda sayısı aralığı ve bossu.
    /// Bölümler WorldGenerator ile üretilir (dünya başına 9; X-9 boss bölümü). "dungeons" listesi eski elle bağlanmış veridir.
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

        [Header("Elle tasarlanan odalar (Broken Dice > Boş Oda Oluştur)")]
        [Tooltip("Elle yapılmış savaş odaları. Varsa rastgele/üretilmiş odalardan önce tercih edilir; bir bölümde aynısı tekrar gelmez.")]
        public Room[] handmadeRooms;
        [Tooltip("Elle odalar yatayda aynalanarak ikinci bir varyant olarak da kullanılsın mı?")] public bool mirrorHandmadeRooms = true;

        [Header("Savaşsız odalar (oranlar WorldCatalog'da)")]
        [Tooltip("Boş odalar: sadece geçiş.")] public Room[] emptyRooms;
        [Tooltip("NPC odaları: bir karakterin durduğu güvenli oda.")] public Room[] npcRooms;
        [Tooltip("Tuzak odaları: düşman yok, tuzaklar ve sonda ödül.")] public Room[] trapRooms;
        [Tooltip("Ödül odaları: sadece sandık.")] public Room[] treasureRooms;

        /// <summary>Verilen savaşsız tür için oda havuzu (yoksa null).</summary>
        public Room[] PoolFor(RoomKind kind) => kind switch
        {
            RoomKind.Empty => emptyRooms,
            RoomKind.Npc => npcRooms,
            RoomKind.Trap => trapRooms,
            RoomKind.Treasure => treasureRooms,
            _ => null,
        };

        [Header("Mini boss")]
        [Tooltip("Dünya içi bölüm sırası (ör. 8 = 1-8). 0 ise bu diyarda mini boss yok.")] public int miniBossDungeonIndex;
        [Tooltip("Mini boss bölümünde elit oda yerine açılacak arena. Boşsa özellik kapalı.")] public Room miniBossRoom;

        [Header("NPC kurtarma (kilitli güvenli oda)")]
        [Tooltip("Bu diyarda bulunacak NPC'ler: bölümün rastgele bir ara odası, NPC ile konuşulana kadar kapısı açılmayan güvenli oda olur.")]
        public BrokenDice.Rooms.NpcRescue[] npcRescues;

        [Header("Ses")]
        [Tooltip("Bu diyarın zindan müziği (boşsa Ses Kütüphanesi'ndeki varsayılan).")]
        public BrokenDice.Audio.SoundEvent music;
        [Tooltip("Bu diyarın ambiyansı (boşsa Ses Kütüphanesi'ndeki varsayılan).")]
        public BrokenDice.Audio.SoundEvent ambience;

        [Header("Boss ödülü")]
        [Tooltip("Boss bölümü bitince bu diyarın parçası verilir mi? (Mahzen: hayır, Sahte Peygamber ölmeden geri çekilir.)")]
        public bool bossGivesShard = true;

        [Header("Kalıcı güç")]
        [Tooltip("Bu temanın bossu yenilince kazanılan kalıcı güç (stat şartsız, her bölüme takılı başlar).")]
        public BrokenDice.Boons.BoonDefinition facePower;

        [Header("Zindanlar (sırayla)")]
        public DungeonDefinition[] dungeons;
    }
}
