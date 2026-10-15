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
        /// <param name="currencyOverride">0'dan büyükse Kırıntı sandığı bu kadar verir (elit oda sandığı).</param>
        public static void Give(RoomReward reward, Vector3 position, int currencyOverride = 0)
        {
            PlayerRoot player = PlayerRoot.Instance;
            RoomAssets assets = RoomAssets.Instance;
            if (player == null || assets == null) return;

            Vector3 textPos = position + Vector3.up * 2f;

            switch (reward)
            {
                case RoomReward.Currency:
                    SpawnCurrency(position, currencyOverride > 0 ? currencyOverride : assets.currencyChestAmount);
                    break;

                case RoomReward.Dice:
                    if (player.Dice.AddDie()) DamageNumbers.Show(textPos, "+1 ZAR", UITextKey.DieResult, 1.4f, 50f);
                    else SpawnCurrency(position, assets.currencyChestAmount); // Maksimumdaysa Kırıntı olarak verilir
                    break;

                case RoomReward.Boon:
                    // Lütuf seçim ekranı açılır; teklif edilecek Lütuf kalmadıysa Kırıntı verilir
                    if (BoonChoiceScreen.Instance == null || !BoonChoiceScreen.Instance.Open())
                    {
                        SpawnCurrency(position, assets.currencyChestAmount);
                    }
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
