using System.Collections.Generic;
using BrokenDice.Boons;
using BrokenDice.Core;
using UnityEngine;

namespace BrokenDice.UI
{
    /// <summary>
    /// Tanrının Zarı: bosslardan kazanılan Yüz Güçlerinden hangilerinin bölümlere takılı başlayacağı seçilir.
    /// Yuva sayısı geri alınan yüzlerle artar (1, 10. yüzde 2, 25. yüzde 3).
    /// </summary>
    public class FacePowerScreen : SanctuaryScreen
    {
        private readonly List<BoonDefinition> shown = new List<BoonDefinition>();

        protected override string Title => "TANRININ ZARI · YÜZ GÜÇLERİ";

        protected override void BuildCards()
        {
            shown.Clear();
            shown.AddRange(GameProgress.FacePowers);

            if (shown.Count == 0)
            {
                BoonCardView empty = AddCard();
                if (empty != null)
                {
                    empty.BindCustom("HENÜZ YÜZ YOK", "Bir dünyanın bossunu yen",
                        "Her boss yenildiğinde zarın bir yüzü geri döner ve o temanın kalıcı gücü burada seçilebilir.",
                        "Zarın yüzleri sönük.", new Color(0.4f, 0.4f, 0.45f), true);
                }
                return;
            }

            foreach (BoonDefinition power in shown)
            {
                BoonCardView card = AddCard();
                if (card == null) continue;
                card.Bind(power, false);
                card.SetRequirement(GameProgress.IsFacePowerEquipped(power) ? "<color=#f2c24f>TAKILI</color>" : "takılı değil");
            }
        }

        protected override string CardHint(int index)
        {
            if (index < 0 || index >= shown.Count) return "";
            if (UIInput.UsingGamepad && index != highlighted) return "";
            bool on = GameProgress.IsFacePowerEquipped(shown[index]);
            return UIInput.UsingGamepad ? (on ? "A · ÇIKAR" : "A · TAK") : (on ? "Çıkar" : "Tak");
        }

        protected override string Info
        {
            get
            {
                int slots = GameProgress.FacePowerSlots;
                int shards = GameProgress.Shards.Count;
                string nextSlot = slots == 1 ? "  ·  10. yüzde 2. yuva" : slots == 2 ? "  ·  25. yüzde 3. yuva" : "";
                return $"Takılı: {GameProgress.EquippedFacePowers().Count}/{slots}   ·   Geri alınan yüz: {shards}{nextSlot}";
            }
        }

        protected override void OnConfirm(int index)
        {
            if (index < 0 || index >= shown.Count) { Deny(index, "Henüz bir Yüz Gücün yok."); return; }
            BoonDefinition power = shown[index];
            bool wasOn = GameProgress.IsFacePowerEquipped(power);
            if (GameProgress.ToggleFacePower(power))
            {
                SaveSystem.Save();
                Success(index, wasOn ? $"{power.displayName} çıkarıldı" : $"{power.displayName} takıldı");
            }
            else Deny(index, $"Yuvalar dolu ({GameProgress.FacePowerSlots}). Önce birini çıkar.");
        }
    }
}
