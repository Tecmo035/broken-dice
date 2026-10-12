using BrokenDice.Enemies;
using UnityEngine;

namespace BrokenDice.Dungeons
{
    /// <summary>
    /// Tek bir zindanın verisi (örn. Mahzen 3): zorluk, ödül, boss zindanı mı?
    /// Odaları diyarından alır. Oluşturmak için: Create > Broken Dice > Zindan
    /// </summary>
    [CreateAssetMenu(menuName = "Broken Dice/Zindan", fileName = "Dungeon_")]
    public class DungeonDefinition : ScriptableObject
    {
        [Header("Kimlik")]
        public string displayName = "Mahzen 1";
        public RealmDefinition realm;
        [Tooltip("Oyundaki sırası (1-35).")] public int number = 1;
        [Tooltip("Bu zindan bitince açılan zindan.")] public DungeonDefinition next;

        [Header("Yapı")]
        [Tooltip("Boss zindanı: birkaç oda + boss arenası, sonunda parça verilir.")] public bool isBossDungeon;
        [Tooltip("Boss zindanında arenadan önceki oda sayısı (en az / en çok).")] public Vector2Int bossApproachRooms = new Vector2Int(2, 3);
        [Tooltip("0 ise diyarın oda sayısı kullanılır.")] public int minRoomsOverride;
        [Tooltip("0 ise diyarın oda sayısı kullanılır.")] public int maxRoomsOverride;

        [Header("Zorluk")]
        public float enemyHealthMultiplier = 1f;
        public float enemySpeedMultiplier = 1f;
        [Tooltip("Dalgalardaki düşman sayısı çarpanı.")] public float enemyCountMultiplier = 1f;
        [Tooltip("Elit ihtimaline eklenen değer (0-1).")] [Range(0f, 1f)] public float eliteChanceBonus;

        [Header("Ödül")]
        [Tooltip("Zindan bitince verilen Kırıntı.")] public int completionCurrency = 20;

        public int MinRooms => minRoomsOverride > 0 ? minRoomsOverride : (realm != null ? realm.minRooms : 5);
        public int MaxRooms => maxRoomsOverride > 0 ? maxRoomsOverride : (realm != null ? realm.maxRooms : 9);

        public DifficultySettings ToDifficulty() => new DifficultySettings
        {
            enemyHealthMultiplier = enemyHealthMultiplier,
            enemySpeedMultiplier = enemySpeedMultiplier,
            enemyCountMultiplier = enemyCountMultiplier,
            eliteChanceBonus = eliteChanceBonus,
        };
    }
}
