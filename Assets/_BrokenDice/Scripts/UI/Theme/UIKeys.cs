namespace BrokenDice.UI
{
    // ÖNEMLİ: Sayısal değerleri değiştirme, yeni anahtarı listenin sonuna yeni bir sayıyla ekle.
    // Sahnedeki ve prefablardaki referanslar bu sayılarla kayıtlıdır.

    /// <summary>Temadaki görsel (sprite) yuvaları. Her UI görseli bu anahtarlardan birini kullanır.</summary>
    public enum UIImageKey
    {
        None = 0,

        // Zar göstergesi
        DiceInHand = 10,
        DiceInAir = 11,
        DiceCracked = 12,
        DiceSlotEmpty = 13,
        DiceCrackTimer = 14,

        // Düşman can barı
        EnemyBarBack = 20,
        EnemyBarFill = 21,
        EnemyBarTrail = 22,

        // Paneller
        PanelBackground = 30,
        DeathBackground = 31,

        // İkonlar
        CurrencyIcon = 40,

        // Lütuf ekranı ve yuvaları
        BoonCard = 50,
        BoonCardLocked = 51,
        CardHighlight = 52,
        BoonIconFallback = 53,
        BoonSlot = 54,
        ScreenDim = 55,
    }

    /// <summary>Temadaki yazı stilleri. Her UI yazısı bu anahtarlardan birini kullanır.</summary>
    public enum UITextKey
    {
        None = 0,

        DamageNormal = 10,
        DamageCritical = 11,
        DieResult = 12,
        DiceLabel = 13,

        Currency = 20,

        Title = 30,
        Body = 31,
        Hint = 32,
        EliteLabel = 33,

        // Lütuf ekranı
        BoonTitle = 40,
        BoonBody = 41,
        BoonRequirement = 42,
        BoonFlavor = 43,
        ScreenTitle = 44,
        Prompt = 45,
        SlotLetter = 46,
    }
}
