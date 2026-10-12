namespace BrokenDice.Dungeons
{
    /// <summary>
    /// Sahneler arasında "hangi zindana giriliyor" bilgisini taşır.
    /// Sığınak'taki zindan seçimi (Aşama 9) burayı doldurur; ölünce aynı zindan tekrar başlar.
    /// </summary>
    public static class DungeonSession
    {
        public static DungeonDefinition Selected { get; set; }
    }
}
