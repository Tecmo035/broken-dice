using System;
using BrokenDice.Core;
using UnityEngine;

namespace BrokenDice.Boons
{
    /// <summary>Bir Lütufun yapabileceği etkiler. Yeni etki = buraya yeni değer + BoonInventory'de uygulaması.</summary>
    public enum BoonEffectType
    {
        DamagePercent = 0,          // Hasar +%X (0,15 = %15)
        CriticalMultiplier = 1,     // Kritik çarpanına eklenir (0,5 → ×2,5)
        CritFaceBonus = 2,          // Kritik için en yüksek yüzden X aşağısı da sayılır
        MinRoll = 3,                // En düşük atış en az X olur
        ThrowSpeedPercent = 4,      // Zar hızı +%X
        SpinTimePercent = 5,        // Zarın dönme süresi -%X
        StrengthFlat = 6,           // Taban hasara +X
        ExtraMaxDice = 7,           // KULLANILMIYOR: maksimum zar sadece lobideki dost NPC'lerden artar (numara kayıtlı dosyalar bozulmasın diye duruyor)
        InvulnerabilitySeconds = 8, // Vurulduktan sonraki dokunulmazlık +X sn
        CrackedLifetimeSeconds = 9, // Çatlak zar +X sn yerde kalır
        DashCooldownPercent = 10,   // Dash bekleme süresi -%X
        CurrencyPercent = 11,       // Toplanan Kırıntı +%X
        RootOnHit = 12,             // Zarın vurduğu düşman X sn yerinde kalır (Zindan Bekçisi'nin gücü: Zincir)

        // Davranış değiştirenler: zarın nasıl çalıştığını değiştirir
        Ricochet = 13,              // Zar sonuçtan sonra yakındaki başka düşmana X kez seker ve tekrar atılır
        CritExplosion = 14,         // Kritik vuruş X yarıçapında patlar (vuruşun yarısı kadar alan hasarı)
        PoisonOnHit = 15,           // Vurulan düşman 3 sn boyunca saniyede X zehir hasarı alır
        SpinAura = 16,              // Dönen zar çevresindeki düşmanlara sürekli X hasar verir
        CrackedMine = 17,           // Toplanmayan çatlak zar kaybolurken X hasarla patlar
        RotPool = 18,               // Zarın değdiği yerde 3 sn çürüme alanı kalır (içindekiler saniyede X zehir alır) — Çürük Cadı'nın gücü
    }

    [Serializable]
    public struct BoonEffect
    {
        public BoonEffectType type;
        public float value;
    }

    /// <summary>
    /// Bir Lütuf (veri dosyası). Tek stat şartı, bir ya da birkaç etki.
    /// Oluşturmak için: Create > Broken Dice > Lütuf. Lütuf Kataloğu'na eklenmeden sandıkta çıkmaz.
    /// </summary>
    [CreateAssetMenu(menuName = "Broken Dice/Lütuf", fileName = "Boon_")]
    public class BoonDefinition : ScriptableObject
    {
        [Header("Kimlik")]
        public string displayName = "Lütuf";
        [TextArea(2, 4), Tooltip("Etkinin oyuncuya anlatımı.")] public string description = "";
        [TextArea(1, 3), Tooltip("Atmosfer cümlesi (isteğe bağlı).")] public string flavor = "";
        [Tooltip("İkon. Boşsa gri kutu modunda stat rengi kullanılır.")] public Sprite icon;

        [Header("Şart (tek stat)")]
        public StatType requiredStat = StatType.None;
        public int requiredValue = 0;

        [Header("Etkiler")]
        public BoonEffect[] effects;

        [Header("Yüz Gücü")]
        [Tooltip("Boss yüzünden gelen güç: stat şartı aranmaz, sandıkta çıkmaz.")] public bool isFacePower;

        public bool IsUnlocked => isFacePower || PlayerStats.Meets(requiredStat, requiredValue);

        public string RequirementText => requiredStat == StatType.None || isFacePower
            ? ""
            : $"{PlayerStats.DisplayName(requiredStat)} {requiredValue}";
    }
}
