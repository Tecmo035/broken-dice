using System.Collections.Generic;
using UnityEngine;

namespace BrokenDice.Boons
{
    /// <summary>
    /// Oyundaki tüm Lütuflar (Resources/Boons/BoonCatalog). Sandık teklifleri buradan seçilir.
    /// </summary>
    [CreateAssetMenu(menuName = "Broken Dice/Lütuf Kataloğu", fileName = "BoonCatalog")]
    public class BoonCatalog : ScriptableObject
    {
        public const string ResourcePath = "Boons/BoonCatalog";

        public BoonDefinition[] boons;

        [Header("Teklif kuralları")]
        [Tooltip("Sandıkta kaç kart çıksın.")] public int offerCount = 3;
        [Tooltip("En fazla kaç kilitli kart gösterilsin.")] public int maxLockedOffers = 1;

        private static BoonCatalog instance;

        public static BoonCatalog Instance
        {
            get
            {
                if (instance == null) instance = Resources.Load<BoonCatalog>(ResourcePath);
                return instance;
            }
        }

        /// <summary>
        /// Sandık teklifi oluşturur: sahip olunmayanlar arasından önce şartı tutanlar,
        /// sonra en fazla bir kilitli kart (oyuncu neye ihtiyacı olduğunu görsün diye).
        /// </summary>
        public List<BoonDefinition> RollOffers(ICollection<BoonDefinition> owned)
        {
            List<BoonDefinition> unlocked = new List<BoonDefinition>();
            List<BoonDefinition> locked = new List<BoonDefinition>();

            if (boons != null)
            {
                foreach (BoonDefinition b in boons)
                {
                    if (b == null || b.isFacePower || (owned != null && owned.Contains(b))) continue;
                    if (b.IsUnlocked) unlocked.Add(b);
                    else locked.Add(b);
                }
            }

            Shuffle(unlocked);
            Shuffle(locked);

            List<BoonDefinition> result = new List<BoonDefinition>();
            int lockedSlots = locked.Count > 0 ? Mathf.Min(maxLockedOffers, 1) : 0;
            int unlockedWanted = Mathf.Max(0, offerCount - lockedSlots);

            for (int i = 0; i < unlocked.Count && result.Count < unlockedWanted; i++) result.Add(unlocked[i]);
            for (int i = 0; i < locked.Count && result.Count < offerCount && i < maxLockedOffers; i++) result.Add(locked[i]);

            Shuffle(result);
            return result;
        }

        private static void Shuffle<T>(IList<T> list)
        {
            for (int i = list.Count - 1; i > 0; i--)
            {
                int j = Random.Range(0, i + 1);
                (list[i], list[j]) = (list[j], list[i]);
            }
        }
    }
}
