using UnityEngine;

namespace BrokenDice.Boons
{
    /// <summary>
    /// Kalıcı eşya: Sığınak'taki Tüccar'dan Kırıntı ile satın alınır, ölünce kaybolmaz.
    /// Satın almak için stat şartı tutmalıdır; statın ne kadar yüksekse o kadar güçlü eşyalar açılır.
    /// En fazla 6 tanesi takılı olarak zindana girilir. Etkileri Lütuflarla aynı sistemi kullanır,
    /// tek fark hasar yüzdesinin formüldeki "Eşya" çarpanına yazılmasıdır.
    /// Oluşturmak için: Create > Broken Dice > Kalıcı Eşya, sonra Resources/Sanctuary/SanctuaryCatalog listesine ekle.
    /// </summary>
    [CreateAssetMenu(menuName = "Broken Dice/Kalıcı Eşya", fileName = "Relic_")]
    public class RelicDefinition : BoonDefinition
    {
        [Header("Tüccar")]
        [Tooltip("Kırıntı fiyatı.")] public int price = 100;
    }
}
