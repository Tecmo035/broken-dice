using UnityEngine;

namespace BrokenDice.Enemies
{
    /// <summary>Düşmanın nasıl hareket ettiği.</summary>
    public enum EnemyMovementType
    {
        Chase,          // Oyuncuya doğru gelir
        KeepDistance,   // Belli bir mesafede durur, yaklaşılınca geri çekilir
        Stationary,     // Yerinden kıpırdamaz (kule)
    }

    /// <summary>
    /// Bir düşman türünün tüm verisi. Yeni düşman = yeni veri dosyası (çoğu zaman kod gerekmez).
    /// Oluşturmak için: Project penceresinde sağ tık > Create > Broken Dice > Düşman Tanımı
    /// </summary>
    [CreateAssetMenu(menuName = "Broken Dice/Düşman Tanımı", fileName = "Enemy_")]
    public class EnemyDefinition : ScriptableObject
    {
        [Header("Kimlik")]
        public string displayName = "Düşman";

        [Header("Dayanıklılık")]
        public int maxHealth = 40;

        [Header("Hareket")]
        public EnemyMovementType movement = EnemyMovementType.Chase;
        public float moveSpeed = 3.4f;
        public float turnSpeed = 720f;
        [Tooltip("Mesafe koruyan düşman: tercih ettiği uzaklık.")] public float preferredDistance = 8f;
        [Tooltip("Mesafe koruyan düşman: oyuncu bundan yakına gelince geri çekilir.")] public float retreatDistance = 5f;

        [Header("Saldırılar (listede üstteki önceliklidir)")]
        public EnemyAttack[] attacks;

        [Header("Ölünce")]
        public EnemyDeathEffect[] deathEffects;
        public int minCurrency = 1;
        public int maxCurrency = 3;

        [Header("Görsel")]
        [Tooltip("Can barının pivotun ne kadar üstünde duracağı.")] public float healthBarHeight = 2.4f;
    }
}
