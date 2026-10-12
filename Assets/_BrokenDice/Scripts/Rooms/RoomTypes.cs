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
        Normal,
        Elite,   // Normal zindanın son odası: daha zor dalgalar
        Boss,    // Boss zindanının son odası (arena)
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
