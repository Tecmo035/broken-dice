using BrokenDice.Boons;
using BrokenDice.Core;
using BrokenDice.Player;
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
                    $"<color=#f2c24f>Sonraki: {PlayerStats.BonusText(stat, level + 1)}</color>\n" +
                    NextDiceText(stat, level) + "\n" +
                    NextUnlockText(stat);

                card.BindCustom(PlayerStats.DisplayName(stat).ToUpperInvariant(), $"Seviye {level}", description, "", BoonVisuals.ColorFor(stat), false);
            }
        }

        /// <summary>
        /// Dayanıklılık kartı için sıradaki kalıcı zar eşiği ipucu (diğer statlarda boş).
        /// Zar tavanı doluysa "+1 zar" vaat edilmez; yerine tavan notu gösterilir ("Sonraki:" satırındaki
        /// "+N zar" eşik hakkını gösterir, bu not hakkın zara dönüşmeyeceğini açıklar).
        /// </summary>
        private static string NextDiceText(StatType stat, int level)
        {
            if (stat != StatType.Vitality) return "";
            int next = PlayerStats.NextVitalityDiceLevel(level);
            if (next <= 0) return "";
            if (Loadout.DieFaces.Count >= Loadout.AbsoluteMaxDice)
                return $"(zar tavanı dolu: {Loadout.DieFaces.Count}/{Loadout.AbsoluteMaxDice}, eşikler zar vermez)\n";
            return $"{next}. seviyede +1 zar\n";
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

            int diceBefore = Loadout.DieFaces.Count;
            int grantedBefore = PlayerStats.VitalityDiceGranted;
            PlayerStats.Set(stat, level + 1); // Dayanıklılık eşiğindeyse kalıcı zar burada Loadout'a eklenir
            SaveSystem.Save();

            // Yeni açılan eşya varsa haber ver
            string extra = "";
            if (Loadout.DieFaces.Count > diceBefore)
            {
                // Oyuncunun eli yeni zarı hemen görsün (Zar Ustası ile aynı desen)
                if (PlayerRoot.Instance != null) PlayerRoot.Instance.Dice.BuildFromLoadout();
                extra = $"  ·  +{Loadout.DieFaces.Count - diceBefore} kalıcı zar";
            }
            // Eşik tüketildi ama tavan dolu olduğu için zar eklenmedi: oyuncu boşuna zar beklemesin
            int consumed = PlayerStats.VitalityDiceGranted - grantedBefore;
            int added = Loadout.DieFaces.Count - diceBefore;
            if (consumed > added) extra += "  ·  zar tavanı dolu";
            if (Catalog.relics != null)
            {
                foreach (RelicDefinition r in Catalog.relics)
                {
                    if (r != null && r.requiredStat == stat && r.requiredValue == level + 1) { extra += $"  ·  Tüccar'da açıldı: {r.displayName}"; break; }
                }
            }
            Success(index, $"{PlayerStats.DisplayName(stat)} {level + 1} oldu{extra}");
        }
    }
}
