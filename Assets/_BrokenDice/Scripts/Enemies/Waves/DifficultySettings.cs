namespace BrokenDice.Enemies
{
    /// <summary>
    /// O anki zindanın düşman zorluğu. Zindan başlarken DungeonRun ayarlar, dalga sistemi doğan her düşmana uygular.
    /// Böylece aynı oda prefabı Mahzen 1'de kolay, Mahzen 4'te zor olur.
    /// </summary>
    public struct DifficultySettings
    {
        public float enemyHealthMultiplier;
        public float enemySpeedMultiplier;
        public float enemyCountMultiplier;
        public float eliteChanceBonus;

        public static DifficultySettings Default => new DifficultySettings
        {
            enemyHealthMultiplier = 1f,
            enemySpeedMultiplier = 1f,
            enemyCountMultiplier = 1f,
            eliteChanceBonus = 0f,
        };

        /// <summary>Şu an geçerli zorluk.</summary>
        public static DifficultySettings Current = Default;
    }
}
