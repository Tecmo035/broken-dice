using BrokenDice.Core;
using BrokenDice.Player;
using BrokenDice.Sanctuary;
using UnityEngine;

namespace BrokenDice.UI
{
    /// <summary>
    /// Zar Ustası: iki iş yapar.
    ///   1) Yeni zar: maksimum zar (can) +1, en fazla 6. Yeni zar d6 gelir.
    ///   2) Yüz yükseltme: oyuncu hangi zarı yükselteceğini kendisi seçer; her yükseltme o zara +2 yüz verir
    ///      (d6 → d8 → d10 ... → d20). Zarlar tek tek yükseltilir.
    /// Yüz sayısı arttıkça zarın çarpanı yükselir (d20'de ×4,8'e kadar) ama kritik (en yüksek yüz) gelmesi zorlaşır.
    /// </summary>
    public class DiceMasterScreen : SanctuaryScreen
    {
        private static readonly Color DieColor = new Color(0.95f, 0.76f, 0.31f);
        private static readonly Color NewDieColor = new Color(0.9f, 0.9f, 0.85f);

        private SanctuaryCatalog Catalog => SanctuaryCatalog.Instance;
        private int MaxFaces => Catalog != null ? Catalog.maxFaces : 20;

        protected override string Title => "ZAR USTASI";

        // Kart 0: yeni zar · Kart 1..n: sahip olunan zarlar
        protected override void BuildCards()
        {
            int max = Loadout.MaxDice;
            int newCost = Catalog != null ? Catalog.NewDieCost(max) : -1;
            BoonCardView add = AddCard();
            if (add != null)
            {
                bool atCap = newCost < 0;
                add.BindCustom("YENİ ZAR",
                    atCap ? "Tavan: 6 zar" : $"Maksimum zar {max} → {max + 1}",
                    atCap ? "Daha fazla zar taşıyamazsın." : "Bir can daha. Yeni zar d6 olarak gelir; Zar Ustası'ndan ayrıca yükseltilebilir.",
                    "Zarcı'nın ruhu her zarda biraz daha sağlam.", NewDieColor, atCap);
            }

            for (int i = 0; i < Loadout.DieFaces.Count; i++)
            {
                BoonCardView card = AddCard();
                if (card == null) continue;
                int faces = Loadout.DieFaces[i];
                bool atCap = faces + Loadout.FaceStep > MaxFaces;
                string req = atCap ? $"d{faces} · en yüksek" : $"d{faces} → d{faces + Loadout.FaceStep}";
                string desc = $"Atış aralığı 1–{faces}\nEn yüksek çarpan ×{1f + (faces - 1) * 0.2f:0.0}" +
                              (atCap ? "" : $"\n<color=#f2c24f>Yükseltince ×{1f + (faces + Loadout.FaceStep - 1) * 0.2f:0.0}</color>");
                card.BindCustom($"ZAR {i + 1} · d{faces}", req, desc, "", DieColor, atCap);
            }
        }

        protected override string CardHint(int index)
        {
            if (Catalog == null) return "";
            if (index == 0) return Price(Catalog.NewDieCost(Loadout.MaxDice));
            int die = index - 1;
            if (die < 0 || die >= Loadout.DieFaces.Count) return "";
            int cost = Catalog.FaceUpgradeCost(Loadout.DieFaces[die]);
            return cost < 0 ? "" : "Yükselt · " + Price(cost);
        }

        protected override string Info
        {
            get
            {
                System.Text.StringBuilder sb = new System.Text.StringBuilder($"Zarların ({Loadout.MaxDice}/{Loadout.AbsoluteMaxDice}):  ");
                for (int i = 0; i < Loadout.DieFaces.Count; i++) sb.Append(i > 0 ? "  ·  " : "").Append("d").Append(Loadout.DieFaces[i]);
                return sb.ToString();
            }
        }

        protected override void OnConfirm(int index)
        {
            if (Catalog == null) return;

            if (index == 0)
            {
                int cost = Catalog.NewDieCost(Loadout.MaxDice);
                if (cost < 0) { Deny(index, "Zar tavanına ulaştın."); return; }
                if (!Currency.TrySpend(cost)) { Deny(index, $"Yeterli Kırıntı yok ({Currency.Amount}/{cost})."); return; }
                Loadout.AddDie();
                AfterPurchase();
                Success(index, $"Yeni zar! Artık {Loadout.MaxDice} zarın var.");
                return;
            }

            int die = index - 1;
            if (die < 0 || die >= Loadout.DieFaces.Count) return;
            int faces = Loadout.DieFaces[die];
            int upgradeCost = Catalog.FaceUpgradeCost(faces);
            if (upgradeCost < 0) { Deny(index, $"Bu zar zaten d{faces}."); return; }
            if (!Currency.TrySpend(upgradeCost)) { Deny(index, $"Yeterli Kırıntı yok ({Currency.Amount}/{upgradeCost})."); return; }

            Loadout.UpgradeFace(die, MaxFaces);
            AfterPurchase();
            Success(index, $"Zar {die + 1}: d{faces} → d{Loadout.DieFaces[die]}");
        }

        /// <summary>Oyuncunun elindeki zarlar yeni duruma göre yeniden kurulur ve kaydedilir.</summary>
        private static void AfterPurchase()
        {
            if (PlayerRoot.Instance != null) PlayerRoot.Instance.Dice.BuildFromLoadout();
            SaveSystem.Save();
        }
    }
}
