using BrokenDice.Core;
using UnityEngine;

namespace BrokenDice.Enemies
{
    /// <summary>
    /// Saldırıların ortak kullandığı prefabların listesi (uyarı çemberi, çizgi, Kırıntı).
    /// Resources/Combat/CombatAssets dosyasında durur; kodun her yerinden bağlantısız erişilir.
    /// </summary>
    [CreateAssetMenu(menuName = "Broken Dice/Savaş Varlıkları", fileName = "CombatAssets")]
    public class CombatAssets : ScriptableObject
    {
        public const string ResourcePath = "Combat/CombatAssets";

        public Telegraph telegraphCircle;
        public Telegraph telegraphLine;
        public CurrencyPickup currencyPrefab;

        private static CombatAssets instance;

        public static CombatAssets Instance
        {
            get
            {
                if (instance == null) instance = Resources.Load<CombatAssets>(ResourcePath);
                return instance;
            }
        }
    }
}
