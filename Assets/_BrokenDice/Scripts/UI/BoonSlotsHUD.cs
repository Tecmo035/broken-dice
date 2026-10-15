using System.Collections.Generic;
using BrokenDice.Boons;
using BrokenDice.Player;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace BrokenDice.UI
{
    /// <summary>Sol alttaki 8 Lütuf yuvası. Lütuf ikonu yoksa stat rengi ve baş harfi gösterilir.</summary>
    public class BoonSlotsHUD : MonoBehaviour
    {
        [SerializeField] private RectTransform slotPrefab;
        [SerializeField] private RectTransform container;

        private readonly List<RectTransform> slots = new List<RectTransform>();
        private BoonInventory inventory;

        private void Update()
        {
            // Oyuncu sahne başında hazır olmayabilir; bağlanana kadar dene
            if (inventory != null) return;
            if (PlayerRoot.Instance == null) return;

            inventory = PlayerRoot.Instance.GetComponent<BoonInventory>();
            if (inventory == null) return;
            inventory.Changed += Refresh;
            BuildSlots();
            Refresh();
        }

        private void OnDestroy()
        {
            if (inventory != null) inventory.Changed -= Refresh;
        }

        private void BuildSlots()
        {
            if (slotPrefab == null) return;
            RectTransform parent = container != null ? container : (RectTransform)transform;
            for (int i = 0; i < BoonInventory.SlotCount; i++) slots.Add(Instantiate(slotPrefab, parent));
        }

        private void Refresh()
        {
            for (int i = 0; i < slots.Count; i++)
            {
                BoonDefinition boon = inventory != null && i < inventory.Boons.Count ? inventory.Boons[i] : null;
                RectTransform slot = slots[i];

                Image icon = slot.Find("Icon")?.GetComponent<Image>();
                TMP_Text letter = slot.Find("Letter")?.GetComponent<TMP_Text>();

                if (icon != null)
                {
                    icon.gameObject.SetActive(boon != null);
                    if (boon != null)
                    {
                        ThemedImage themed = icon.GetComponent<ThemedImage>();
                        if (boon.icon != null)
                        {
                            if (themed != null) themed.enabled = false;
                            icon.sprite = boon.icon;
                            icon.color = Color.white;
                        }
                        else
                        {
                            if (themed != null) { themed.enabled = true; themed.Apply(); }
                            icon.color = BoonVisuals.ColorFor(boon.requiredStat);
                        }
                    }
                }

                if (letter != null)
                {
                    bool showLetter = boon != null && boon.icon == null;
                    letter.gameObject.SetActive(showLetter);
                    if (showLetter) letter.text = boon.displayName.Substring(0, 1).ToUpperInvariant();
                }
            }
        }
    }
}
