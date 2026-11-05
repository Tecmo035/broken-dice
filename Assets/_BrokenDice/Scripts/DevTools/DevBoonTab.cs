#if UNITY_EDITOR || DEVELOPMENT_BUILD
using BrokenDice.Boons;
using BrokenDice.Player;

namespace BrokenDice.DevTools
{
    /// <summary>
    /// LÜTUF sekmesi: katalogdaki bütün Lütuflar. Tıklayınca yuvaya eklenir (stat şartı aranmaz, BoonInventory.Add
    /// zaten şarta bakmaz). Etki hemen uygulanır; sadece bu koşu için (kayda yazılmaz). Yuvaları temizle.
    /// </summary>
    public class DevBoonTab : IDevTab
    {
        private string status = "";

        public string Title => "LÜTUF";

        public void Build(DevPanelView view, DevPanel panel)
        {
            PlayerRoot player = PlayerRoot.Instance;
            // Sekme kurulurken bir kez alınır (Update içinde değil)
            BoonInventory inventory = player != null ? player.GetComponent<BoonInventory>() : null;
            BoonCatalog catalog = BoonCatalog.Instance;

            if (inventory == null)
            {
                view.AddHeader("Sahnede oyuncu (Lütuf envanteri) yok.");
                return;
            }
            if (catalog == null || catalog.boons == null)
            {
                view.AddHeader("Lütuf kataloğu bulunamadı (Resources/Boons/BoonCatalog).");
                return;
            }

            view.AddHeader(() => $"YUVALAR {inventory.Boons.Count}/{BoonInventory.SlotCount} · bu koşu için, kayda yazılmaz{status}");
            view.AddButton("Yuvaları temizle", () =>
            {
                inventory.DevClear();
                status = "";
            });

            view.AddHeader("BÜTÜN LÜTUFLAR · tıkla = ekle (stat şartı yok sayılır)");
            foreach (BoonDefinition boon in catalog.boons)
            {
                if (boon == null) continue;
                BoonDefinition b = boon;
                view.AddButton(() => Label(inventory, b), () => Add(inventory, b));
            }
        }

        private static string Label(BoonInventory inventory, BoonDefinition boon)
        {
            string owned = inventory.Has(boon) ? "<color=#7fd67f>[VAR]</color> " : "";
            string power = boon.isFacePower ? " <color=#8a7f6a>(Yüz Gücü)</color>" : "";
            return owned + boon.displayName + power;
        }

        private void Add(BoonInventory inventory, BoonDefinition boon)
        {
            if (inventory.Has(boon)) status = $"\n<color=#f2c24f>{boon.displayName} zaten takılı.</color>";
            else if (inventory.IsFull) status = "\n<color=#e0574c>Yuvalar dolu: önce temizle.</color>";
            else
            {
                inventory.Add(boon);
                status = "";
            }
        }
    }
}
#endif
