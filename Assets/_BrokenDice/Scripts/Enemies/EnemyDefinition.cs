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
        [Tooltip("Boss: elit olmaz, zorluk sayısını çoğaltmaz, kafasında küçük can barı yerine ekranın üstünde boss barı çıkar.")] public bool isBoss = false;
        [Tooltip("Boss giriş kartındaki alt yazı (örn. Çürüyüp yeniden büyüyen).")] public string bossSubtitle = "";

        [Header("Dayanıklılık")]
        public int maxHealth = 40;

        [Header("Hareket")]
        public EnemyMovementType movement = EnemyMovementType.Chase;
        public float moveSpeed = 3.4f;
        [Tooltip("0 = Move Speed kullanılır. 0'dan büyükse hız oyuncunun yürüme hızına göre ayarlanır (1,1 = oyuncudan %10 hızlı). Oyuncu yürüyerek kaçamaz ama dash ile kurtulur.")]
        public float speedRelativeToPlayer = 0f;
        [Tooltip("Oyuncuya göre hızlı düşmanın zorluk ve 'Hızlı' elit özelliğiyle çıkabileceği en yüksek oran (dash'ten hep yavaş kalsın).")]
        public float maxSpeedRelativeToPlayer = 1.35f;
        public float turnSpeed = 720f;
        [Tooltip("Mesafe koruyan düşman: tercih ettiği uzaklık.")] public float preferredDistance = 8f;
        [Tooltip("Mesafe koruyan düşman: oyuncu bundan yakına gelince geri çekilir.")] public float retreatDistance = 5f;

        [Header("Davranış")]
        [Tooltip("Mesafe koruyan düşman: tercih ettiği mesafedeyken yana adım atar.")] public bool strafes = true;
        [Tooltip("Mesafe koruyan düşman: önceden nişan alma (oyuncunun gideceği yere atma) ihtimali.")] [Range(0f, 1f)] public float leadChance = 0.35f;

        [Header("İsabet tepkisi")]
        [Tooltip("0 = her vuruşta sendeler ve geri itilir, 1 = hiç etkilenmez (boss). Elitler +0,5 alır.")] [Range(0f, 1f)] public float staggerResistance = 0f;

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
