using System.Collections.Generic;
using BrokenDice.Boons;
using BrokenDice.Core;
using BrokenDice.Sanctuary;
using UnityEngine;

namespace BrokenDice.UI
{
    /// <summary>
    /// Tüccar: kalıcı eşya marketi. Sekmeler statlara göre ayrılır (Güç, Çeviklik, Zekâ, Dayanıklılık, Şartsız);
    /// her sekmede eşyalar şart sırasıyla dizilir, böylece oyuncu "bu stata yatırım yaparsam neler açılır" görür.
    ///
    /// Kart durumları:
    ///   Kilitli   → hangi stattan kaç gerektiği ve oyuncunun şu anki değeri yazar, satın alınamaz.
    ///   Açık      → fiyat görünür; para yetiyorsa satın alınır.
    ///   Sahip     → seçilince takılır (6 yuva).   Takılı → seçilince çıkarılır.
    /// </summary>
    public class RelicShopScreen : SanctuaryScreen
    {
        private static readonly StatType[] TabOrder = { StatType.Strength, StatType.Agility, StatType.Intellect, StatType.Vitality, StatType.None };

        private readonly List<StatType> tabs = new List<StatType>();
        private readonly List<RelicDefinition> shown = new List<RelicDefinition>();

        private SanctuaryCatalog Catalog => SanctuaryCatalog.Instance;
        private int Slots => Catalog != null ? Catalog.relicSlots : 6;

        protected override string Title => "TÜCCAR · KALICI EŞYALAR";
        protected override int TabCount => tabs.Count;
        protected override string TabLabel(int index) => tabs[index] == StatType.None ? "ŞARTSIZ" : PlayerStats.DisplayName(tabs[index]).ToUpperInvariant();

        protected override void BuildCards()
        {
            // Sadece eşyası olan statlar sekme olur
            tabs.Clear();
            if (Catalog != null) foreach (StatType s in TabOrder) if (Catalog.RelicsFor(s).Count > 0) tabs.Add(s);
            if (tabs.Count == 0) return;
            tab = Mathf.Clamp(tab, 0, tabs.Count - 1);

            shown.Clear();
            shown.AddRange(Catalog.RelicsFor(tabs[tab]));

            foreach (RelicDefinition relic in shown)
            {
                BoonCardView card = AddCard();
                if (card == null) continue;
                card.Bind(relic, false);
                card.SetRequirement(StatusLine(relic));
            }
        }

        private static string StatusLine(RelicDefinition relic)
        {
            if (Loadout.IsEquipped(relic)) return "<color=#f2c24f>TAKILI</color>";
            if (Loadout.Owns(relic)) return "SAHİPSİN · takılı değil";

            string req = relic.RequirementText;
            if (string.IsNullOrEmpty(req)) return "Şartsız";
            if (!relic.IsUnlocked)
            {
                int have = PlayerStats.Get(relic.requiredStat);
                return $"<color=#d9534a>KİLİTLİ · {req} (sende {have})</color>";
            }
            return $"Şart: {req} ✓";
        }

        protected override string CardHint(int index)
        {
            if (index < 0 || index >= shown.Count) return "";
            RelicDefinition relic = shown[index];
            bool pad = UIInput.UsingGamepad;
            bool active = index == highlighted || !pad;

            if (Loadout.IsEquipped(relic)) return active ? (pad ? "A · ÇIKAR" : "Çıkar") : "";
            if (Loadout.Owns(relic)) return active ? (pad ? "A · TAK" : "Tak") : "";
            return Price(relic.price);
        }

        protected override string Info
        {
            get
            {
                List<string> names = new List<string>();
                foreach (RelicDefinition r in Loadout.EquippedRelics) if (r != null) names.Add(r.displayName);
                string list = names.Count > 0 ? string.Join("  ·  ", names) : "boş";
                return $"Takılı eşyalar ({Loadout.EquippedRelics.Count}/{Slots}):  {list}";
            }
        }

        protected override void OnConfirm(int index)
        {
            if (index < 0 || index >= shown.Count) return;
            RelicDefinition relic = shown[index];

            // Sahip olunan eşya: tak / çıkar
            if (Loadout.Owns(relic))
            {
                bool wasEquipped = Loadout.IsEquipped(relic);
                if (Loadout.ToggleEquip(relic, Slots)) Success(index, wasEquipped ? $"{relic.displayName} çıkarıldı" : $"{relic.displayName} takıldı");
                else Deny(index, $"Yuvalar dolu ({Slots}/{Slots}). Önce bir eşyayı çıkar.");
                return;
            }

            if (!relic.IsUnlocked)
            {
                Deny(index, $"{relic.RequirementText} gerekli. Eğitmen'den statını yükselt.");
                return;
            }

            if (!Currency.TrySpend(relic.price))
            {
                Deny(index, $"Yeterli Kırıntı yok ({Currency.Amount}/{relic.price}).");
                return;
            }

            Loadout.Buy(relic);
            // Boş yuva varsa satın alınan eşya hemen takılır
            bool equipped = Loadout.EquippedRelics.Count < Slots && Loadout.ToggleEquip(relic, Slots);
            SaveSystem.Save();
            Success(index, equipped ? $"{relic.displayName} satın alındı ve takıldı" : $"{relic.displayName} satın alındı (yuvalar dolu)");
        }
    }
}
