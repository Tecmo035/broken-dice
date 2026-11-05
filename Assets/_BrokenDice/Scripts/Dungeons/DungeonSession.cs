namespace BrokenDice.Dungeons
{
    /// <summary>
    /// Sahneler arasında "hangi zindana giriliyor" bilgisini taşır.
    /// Sığınak'taki zindan seçimi (Aşama 9) burayı doldurur; ölünce aynı zindan tekrar başlar.
    /// </summary>
    public static class DungeonSession
    {
        public static DungeonDefinition Selected { get; set; }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        /// <summary>Geliştirici panelinden başlatılan zindan. Bitince ilerleme, Yüz Gücü ve Kırıntı ödülü yazılmaz.</summary>
        public static DungeonDefinition DevRunDungeon { get; set; }

        /// <summary>Şu an oynanan zindan geliştirici koşusu mu? (Ölüp aynı zindanı tekrar başlatınca da sürer.)</summary>
        public static bool IsDevRun => DevRunDungeon != null && Selected == DevRunDungeon;
#endif
    }
}
