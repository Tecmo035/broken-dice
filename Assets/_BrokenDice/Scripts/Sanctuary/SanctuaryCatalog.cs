using System.Collections.Generic;
using BrokenDice.Boons;
using BrokenDice.Core;
using UnityEngine;

namespace BrokenDice.Sanctuary
{
    /// <summary>
    /// Sığınak'ın bütün fiyatları ve Tüccar'ın eşya listesi (Resources/Sanctuary/SanctuaryCatalog).
    /// Denge ayarları buradan, kod değişmeden yapılır.
    /// </summary>
    [CreateAssetMenu(menuName = "Broken Dice/Sığınak Kataloğu", fileName = "SanctuaryCatalog")]
    public class SanctuaryCatalog : ScriptableObject
    {
        public const string ResourcePath = "Sanctuary/SanctuaryCatalog";

        [Header("Tüccar")]
        [Tooltip("Tüccar'ın sattığı kalıcı eşyalar.")] public RelicDefinition[] relics;
        [Tooltip("Zindana takılı girilebilecek eşya sayısı.")] public int relicSlots = 6;

        [Header("Eğitmen (stat)")]
        [Tooltip("Başlangıç seviyesinden bir üste çıkmanın fiyatı.")] public int statBaseCost = 40;
        [Tooltip("Her seviyede fiyat artışı (1,15 = %15).")] public float statCostGrowth = 1.15f;

        [Header("Zar Ustası")]
        [Tooltip("4., 5. ve 6. zarın fiyatları.")] public int[] newDieCosts = { 400, 900, 1800 };
        [Tooltip("d6 → d8 yükseltmesinin fiyatı.")] public int faceBaseCost = 100;
        [Tooltip("Her yüz kademesinde fiyat artışı.")] public float faceCostGrowth = 1.5f;
        [Tooltip("Bir zarın çıkabileceği en yüksek yüz sayısı.")] public int maxFaces = 20;

        private static SanctuaryCatalog instance;

        public static SanctuaryCatalog Instance
        {
            get
            {
                if (instance == null) instance = Resources.Load<SanctuaryCatalog>(ResourcePath);
                return instance;
            }
        }

        // ---------------------------------------------------------------- Fiyatlar

        /// <summary>Bir statı şu anki seviyesinden bir üste çıkarmanın fiyatı.</summary>
        public int StatCost(int currentLevel)
        {
            int steps = Mathf.Max(0, currentLevel - PlayerStats.StartingValue);
            return RoundPrice(statBaseCost * Mathf.Pow(statCostGrowth, steps));
        }

        /// <summary>Yeni zarın fiyatı. Tavandaysa -1.</summary>
        public int NewDieCost(int currentMax)
        {
            int index = currentMax - Loadout.StartingDice;
            if (currentMax >= Loadout.AbsoluteMaxDice || newDieCosts == null || newDieCosts.Length == 0) return -1;
            index = Mathf.Clamp(index, 0, newDieCosts.Length - 1);
            return newDieCosts[index];
        }

        /// <summary>Verilen yüz sayısındaki zarı +2 yüze çıkarmanın fiyatı. Tavandaysa -1.</summary>
        public int FaceUpgradeCost(int faces)
        {
            if (faces + Loadout.FaceStep > maxFaces) return -1;
            int step = Mathf.Max(0, (faces - Loadout.StartingFaces) / Loadout.FaceStep);
            return RoundPrice(faceBaseCost * Mathf.Pow(faceCostGrowth, step));
        }

        /// <summary>Verilen stata bağlı eşyalar, şart sırasıyla.</summary>
        public List<RelicDefinition> RelicsFor(StatType stat)
        {
            List<RelicDefinition> list = new List<RelicDefinition>();
            if (relics == null) return list;
            foreach (RelicDefinition r in relics) if (r != null && r.requiredStat == stat) list.Add(r);
            list.Sort((a, b) => a.requiredValue != b.requiredValue ? a.requiredValue.CompareTo(b.requiredValue) : a.price.CompareTo(b.price));
            return list;
        }

        /// <summary>Statın sıradaki (henüz açılmamış) eşyası. Yoksa null.</summary>
        public RelicDefinition NextRelicFor(StatType stat)
        {
            foreach (RelicDefinition r in RelicsFor(stat)) if (!r.IsUnlocked) return r;
            return null;
        }

        public RelicDefinition FindRelic(string assetName)
        {
            if (relics == null || string.IsNullOrEmpty(assetName)) return null;
            foreach (RelicDefinition r in relics) if (r != null && r.name == assetName) return r;
            return null;
        }

        /// <summary>Fiyatları 5'in katına yuvarlar (okunaklı olsun).</summary>
        private static int RoundPrice(float value) => Mathf.Max(5, Mathf.RoundToInt(value / 5f) * 5);
    }
}
