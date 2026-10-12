using BrokenDice.Core;
using BrokenDice.Enemies;
using BrokenDice.Player;
using BrokenDice.UI;
using UnityEngine;

namespace BrokenDice.Rooms
{
    /// <summary>Sandık ödüllerini veren yardımcı.</summary>
    public static class RewardGiver
    {
        public static void Give(RoomReward reward, Vector3 position)
        {
            PlayerRoot player = PlayerRoot.Instance;
            RoomAssets assets = RoomAssets.Instance;
            if (player == null || assets == null) return;

            Vector3 textPos = position + Vector3.up * 2f;

            switch (reward)
            {
                case RoomReward.Currency:
                    SpawnCurrency(position, assets.currencyChestAmount);
                    break;

                case RoomReward.Dice:
                    if (player.Dice.AddDie()) DamageNumbers.Show(textPos, "+1 ZAR", UITextKey.DieResult, 1.4f, 50f);
                    else SpawnCurrency(position, assets.currencyChestAmount); // Maksimumdaysa Kırıntı olarak verilir
                    break;

                case RoomReward.Boon:
                    // GEÇİCİ: Aşama 7'de 3 Lütuf kartından seçim ekranı gelecek
                    if (player.Modifiers != null) player.Modifiers.BuffMultiplier += assets.boonPlaceholderBonus;
                    DamageNumbers.Show(textPos, $"LÜTUF: +%{Mathf.RoundToInt(assets.boonPlaceholderBonus * 100f)} HASAR", UITextKey.EliteLabel, 1.6f, 50f);
                    break;
            }
        }

        private static void SpawnCurrency(Vector3 position, int amount)
        {
            CombatAssets combat = CombatAssets.Instance;
            if (combat == null || combat.currencyPrefab == null)
            {
                Currency.Add(amount);
                return;
            }

            for (int i = 0; i < amount; i++)
            {
                CurrencyPickup pickup = Object.Instantiate(combat.currencyPrefab);
                pickup.Scatter(position, 2f);
            }
            CurrencyPickup.AttractAll();
        }
    }
}
