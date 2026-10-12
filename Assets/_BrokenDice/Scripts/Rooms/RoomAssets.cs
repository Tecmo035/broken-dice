using UnityEngine;

namespace BrokenDice.Rooms
{
    /// <summary>
    /// Oda sisteminin ortak varlıkları ve renkleri (Resources/Rooms/RoomAssets).
    /// Sandık modeli ve kader işareti renkleri buradan değiştirilir.
    /// </summary>
    [CreateAssetMenu(menuName = "Broken Dice/Oda Varlıkları", fileName = "RoomAssets")]
    public class RoomAssets : ScriptableObject
    {
        public const string ResourcePath = "Rooms/RoomAssets";

        [Header("Prefablar")]
        public RewardChest chestPrefab;

        [Header("Kader işareti renkleri")]
        public Color boonColor = new Color(0.72f, 0.38f, 1f);
        public Color currencyColor = new Color(1f, 0.78f, 0.3f);
        public Color diceColor = new Color(0.95f, 0.95f, 1f);
        public Color eliteColor = new Color(1f, 0.25f, 0.2f);
        public Color bossColor = new Color(0.55f, 0f, 0.05f);
        public Color finishColor = new Color(0.4f, 0.8f, 1f);

        [Header("Ödüller")]
        [Tooltip("Kırıntı sandığından çıkan miktar.")] public int currencyChestAmount = 12;
        [Tooltip("Oda temizlenince zar maksimumdaysa verilen Kırıntı.")] public int currencyWhenDiceFull = 3;
        [Tooltip("GEÇİCİ: Lütuf sistemi (Aşama 7) gelene kadar Lütuf sandığının verdiği hasar artışı.")] public float boonPlaceholderBonus = 0.1f;

        private static RoomAssets instance;

        public static RoomAssets Instance
        {
            get
            {
                if (instance == null) instance = Resources.Load<RoomAssets>(ResourcePath);
                return instance;
            }
        }

        public Color ColorFor(RoomReward reward)
        {
            switch (reward)
            {
                case RoomReward.Boon: return boonColor;
                case RoomReward.Currency: return currencyColor;
                case RoomReward.Dice: return diceColor;
                default: return Color.gray;
            }
        }
    }
}
