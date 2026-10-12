using UnityEngine;

namespace BrokenDice.Combat
{
    /// <summary>
    /// Bir hasar olayının tüm bilgisi. Hasar veren ve hasar alan sistemler arasında taşınır.
    /// </summary>
    public struct DamageInfo
    {
        /// <summary>Uygulanacak hasar miktarı.</summary>
        public int Amount;

        /// <summary>Hasarın dünyadaki noktası (efekt ve yazılar için).</summary>
        public Vector3 Point;

        /// <summary>Hasarı veren nesne (zar, düşman, mermi...).</summary>
        public GameObject Source;

        /// <summary>Kritik vuruş mu?</summary>
        public bool IsCritical;

        public DamageInfo(int amount, Vector3 point, GameObject source, bool isCritical = false)
        {
            Amount = amount;
            Point = point;
            Source = source;
            IsCritical = isCritical;
        }
    }
}
