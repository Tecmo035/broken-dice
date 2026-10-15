using UnityEngine;

namespace BrokenDice.Enemies
{
    /// <summary>
    /// Ölünce bölünme: düşman öldüğü yerde verilen sayıda küçük kopyasını doğurur (Bölünen Balçık).
    /// Küçük kopyalar bir daha bölünmez (onların tanımında bu etki olmamalı).
    /// </summary>
    [CreateAssetMenu(menuName = "Broken Dice/Ölüm Etkisi/Bölünme", fileName = "Death_Split_")]
    public class SplitOnDeath : EnemyDeathEffect
    {
        [Tooltip("Doğacak küçük düşman.")] public GameObject childPrefab;
        [Min(1)] public int count = 2;
        [Tooltip("Kopyaların ölünen yerden uzaklığı.")] public float spread = 1.2f;
        [Tooltip("Doğma uyarısı süresi.")] public float delay = 0.35f;

        public override void Trigger(EnemyController enemy)
        {
            if (childPrefab == null || enemy == null || enemy.DiedSilently) return;
            Vector3 center = enemy.transform.position;
            bool minion = enemy.IsMinion;
            for (int i = 0; i < count; i++)
            {
                Vector3 offset = Quaternion.Euler(0f, i * 360f / count + Random.Range(-25f, 25f), 0f) * Vector3.forward * spread;
                SpawnWarning.Spawn(childPrefab, center + offset, delay, spawned =>
                {
                    // Çağrılmış (ödülsüz) bir balçıktan doğanlar da ödülsüz olur
                    if (spawned != null && minion) spawned.CurrencyMultiplier = 0f;
                });
            }
        }
    }
}
