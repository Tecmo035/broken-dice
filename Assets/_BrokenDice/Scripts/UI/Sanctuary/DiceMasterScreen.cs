using BrokenDice.Core;
using BrokenDice.Player;
using BrokenDice.Sanctuary;
using UnityEngine;

namespace BrokenDice.UI
{
    /// <summary>
    /// Zar Ustası: zar satmaz, yalnızca yüz yükseltir. Oyuncu hangi zarı yükselteceğini kendisi seçer;
    /// her yükseltme o zarı Loadout.FaceSequence'taki bir sonraki yüze çıkarır (d4 → d6 → d8 → d10 → d12 → d20).
    /// Yeni kalıcı zarlar başka yollardan gelir (Loadout.GrantPermanentDie).
    /// Yüz sayısı arttıkça zarın çarpanı yükselir (d20'de ×4,8'e kadar) ama kritik (en yüksek yüz) gelmesi zorlaşır.
    /// </summary>
    public class DiceMasterScreen : SanctuaryScreen
    {
        private static readonly Color DieColor = new Color(0.95f, 0.76f, 0.31f);

        private SanctuaryCatalog Catalog => SanctuaryCatalog.Instance;

        protected override string Title => "ZAR USTASI";

        // Kart i = zar i
        protected override void BuildCards()
        {
            for (int i = 0; i < Loadout.DieFaces.Count; i++)
            {
                BoonCardView card = AddCard();
                if (card == null) continue;
                int faces = Loadout.DieFaces[i];
                int next = Loadout.NextFace(faces);
                bool atCap = next < 0;
                string req = atCap ? $"d{faces} · Tavan" : $"d{faces} → d{next}";
                string desc = $"Atış aralığı 1–{faces}\nEn yüksek çarpan ×{1f + (faces - 1) * 0.2f:0.0}" +
                              (atCap ? "" : $"\n<color=#f2c24f>Yükseltince ×{1f + (next - 1) * 0.2f:0.0}</color>");
                card.BindCustom($"ZAR {i + 1} · d{faces}", req, desc, "", DieColor, atCap);
            }
        }

        protected override string CardHint(int index)
        {
            if (Catalog == null || index < 0 || index >= Loadout.DieFaces.Count) return "";
            int cost = Catalog.FaceUpgradeCost(Loadout.DieFaces[index]);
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
            if (Catalog == null || index < 0 || index >= Loadout.DieFaces.Count) return;

            int faces = Loadout.DieFaces[index];
            int upgradeCost = Catalog.FaceUpgradeCost(faces);
            if (upgradeCost < 0) { Deny(index, $"Bu zar zaten d{faces}: tavan."); return; }
            if (!Currency.TrySpend(upgradeCost)) { Deny(index, $"Yeterli Kırıntı yok ({Currency.Amount}/{upgradeCost})."); return; }

            Loadout.UpgradeFace(index);
            AfterPurchase();
            Success(index, $"Zar {index + 1}: d{faces} → d{Loadout.DieFaces[index]}");
        }

        /// <summary>Oyuncunun elindeki zarlar yeni duruma göre yeniden kurulur ve kaydedilir.</summary>
        private static void AfterPurchase()
        {
            if (PlayerRoot.Instance != null) PlayerRoot.Instance.Dice.BuildFromLoadout();
            SaveSystem.Save();
        }
    }
}
