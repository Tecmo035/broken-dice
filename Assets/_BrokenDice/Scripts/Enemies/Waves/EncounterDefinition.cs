using System;
using UnityEngine;

namespace BrokenDice.Enemies
{
    /// <summary>
    /// Bir odanın düşman dalgaları (veri dosyası). Aşama 5'te her oda bir karşılaşma dosyası kullanacak.
    /// Oluşturmak için: Create > Broken Dice > Karşılaşma (Dalgalar)
    /// </summary>
    [CreateAssetMenu(menuName = "Broken Dice/Karşılaşma (Dalgalar)", fileName = "Encounter_")]
    public class EncounterDefinition : ScriptableObject
    {
        [Serializable]
        public class WaveEntry
        {
            [Tooltip("EnemyController taşıyan düşman prefabı.")] public GameObject enemyPrefab;
            [Min(1)] public int count = 1;
        }

        [Serializable]
        public class Wave
        {
            public WaveEntry[] entries;
            [Tooltip("Bu dalgadaki her düşmanın elit olma ihtimali.")] [Range(0f, 1f)] public float eliteChance = 0f;
            [Tooltip("Dalga başlamadan önceki bekleme (sn).")] public float delayBefore = 1f;
            [Tooltip("Bu dalgadan en fazla bu kadar düşman kalınca bir sonraki dalga gelir (0 = hepsi ölünce).")] public int nextWaveWhenAliveAtMost = 0;
        }

        public Wave[] waves;

        [Header("Elitler")]
        [Tooltip("Elit olan düşmanların rastgele özellik alacağı havuz.")] public EliteAffix[] elitePool;
        [Range(1, 3)] public int maxAffixesPerElite = 2;
        public Color eliteTint = new Color(0.75f, 0.35f, 1f);
    }
}
