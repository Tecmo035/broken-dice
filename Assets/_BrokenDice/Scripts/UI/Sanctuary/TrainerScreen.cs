using BrokenDice.Boons;
using BrokenDice.Core;
using BrokenDice.Sanctuary;

namespace BrokenDice.UI
{
    /// <summary>
    /// Eğitmen: statları Kırıntı ile birer seviye yükseltir. Seviye sınırı yoktur; her seviye biraz daha pahalıdır.
    /// Her kart statın şu anki bonusunu, bir sonraki seviyede ne olacağını ve o statla açılacak sıradaki eşyayı gösterir.
    /// </summary>
    public class TrainerScreen : SanctuaryScreen
    {
        private SanctuaryCatalog Catalog => SanctuaryCatalog.Instance;

        protected override string Title => "EĞİTMEN · STATLAR";

        protected override void BuildCards()
        {
            foreach (StatType stat in PlayerStats.All)
            {
                BoonCardView card = AddCard();
                if (card == null) continue;

                int level = PlayerStats.Get(stat);
                string description =
                    $"Şu an: {PlayerStats.BonusText(stat, level)}\n" +
                    $"<color=#f2c24f>Sonraki: {PlayerStats.BonusText(stat, level + 1)}</color>\n\n" +
                    NextUnlockText(stat);

                card.BindCustom(PlayerStats.DisplayName(stat).ToUpperInvariant(), $"Seviye {level}", description, "", BoonVisuals.ColorFor(stat), false);
            }
        }

        private string NextUnlockText(StatType stat)
        {
            RelicDefinition next = Catalog != null ? Catalog.NextRelicFor(stat) : null;
            if (next == null) return "Bu statın bütün eşyaları açık.";
            int left = next.requiredValue - PlayerStats.Get(stat);
            return $"Sıradaki eşya: {next.displayName}\n({PlayerStats.DisplayName(stat)} {next.requiredValue}, {left} seviye kaldı)";
        }

        protected override string CardHint(int index)
        {
            if (index < 0 || index >= PlayerStats.All.Length || Catalog == null) return "";
            return "Yükselt · " + Price(Catalog.StatCost(PlayerStats.Get(PlayerStats.All[index])));
        }

        protected override string Info =>
            $"Güç {PlayerStats.Strength}   ·   Çeviklik {PlayerStats.Agility}   ·   Zekâ {PlayerStats.Intellect}   ·   Dayanıklılık {PlayerStats.Vitality}";

        protected override void OnConfirm(int index)
        {
            if (index < 0 || index >= PlayerStats.All.Length || Catalog == null) return;
            StatType stat = PlayerStats.All[index];
            int level = PlayerStats.Get(stat);
            int cost = Catalog.StatCost(level);

            if (!Currency.TrySpend(cost))
            {
                Deny(index, $"Yeterli Kırıntı yok ({Currency.Amount}/{cost}).");
                return;
            }

            PlayerStats.Set(stat, level + 1);
            SaveSystem.Save();

            // Yeni açılan eşya varsa haber ver
            string extra = "";
            if (Catalog.relics != null)
            {
                foreach (RelicDefinition r in Catalog.relics)
                {
                    if (r != null && r.requiredStat == stat && r.requiredValue == level + 1) { extra = $"  ·  Tüccar'da açıldı: {r.displayName}"; break; }
                }
            }
            Success(index, $"{PlayerStats.DisplayName(stat)} {level + 1} oldu{extra}");
        }
    }
}
