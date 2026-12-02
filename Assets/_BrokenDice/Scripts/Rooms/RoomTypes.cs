namespace BrokenDice.Rooms
{
    /// <summary>Kapının üstündeki kader işareti = o odanın sonunda çıkacak sandık.</summary>
    public enum RoomReward
    {
        None = 0,
        Boon = 1,      // Lütuf sandığı
        Currency = 2,  // Kırıntı sandığı
        Dice = 3,      // Zar sandığı
    }

    /// <summary>Odanın türü.</summary>
    public enum RoomKind
    {
        Normal = 0,
        Elite = 1,    // Normal zindanın son odası: daha zor dalgalar
        Boss = 2,     // Boss zindanının son odası (arena)
        // Savaşsız odalar: temizlenince +1 zar vermez
        Empty = 3,    // Boş oda: sadece geçiş, kapılar hemen açılır
        Npc = 4,      // NPC odası: bir karakterin durduğu güvenli oda
        Trap = 5,     // Tuzak odası: düşman yok, tuzaklar ve sonda ödül sandığı
        Treasure = 6, // Ödül odası: sadece sandık
    }

    public static class RoomKindUtility
    {
        /// <summary>Savaş odası mı? (Normal, elit, boss.) Savaşsız odalar temizlenince zar vermez.</summary>
        public static bool IsCombat(RoomKind kind) => kind == RoomKind.Normal || kind == RoomKind.Elite || kind == RoomKind.Boss;

        /// <summary>Bu odaya giden kapı ödül işareti taşır mı? (Boş ve NPC odası sandık vermez.)</summary>
        public static bool GivesReward(RoomKind kind) => kind != RoomKind.Empty && kind != RoomKind.Npc;
    }

    /// <summary>Çıkış kapısının nereye götürdüğü.</summary>
    public enum ExitKind
    {
        Normal,  // Sıradaki oda, işaret = ödül
        Elite,   // Elit odaya götürür (kırmızı işaret)
        Boss,    // Boss arenasına götürür (koyu kırmızı işaret)
        Finish,  // Zindan bitti, Sığınak'a dönüş
    }
}
