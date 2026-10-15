using System.Collections.Generic;
using BrokenDice.Player;
using UnityEngine;

namespace BrokenDice.Enemies
{
    /// <summary>
    /// Düşmanların ortak saldırı yönetimi ("yönetmen").
    ///
    /// Saldırı sırası: yakın dövüş ve uzak saldırılar ayrı sıradadır; yakın dövüşçüler oyuncuyu sararken
    /// atıcılar da aynı anda ateş eder (sıkıştırma). Elitler sıraya girmez, kendini patlatanlar da.
    ///
    /// Zayıflık takibi: oyuncu savunmasız kaldığında baskı artar —
    ///   elinde hiç zar yoksa, dash hakkı bitmişse, kökle tutuluyorsa ya da son zarındaysa.
    ///   Her biri +1 baskı puanı; puan kadar ek düşman aynı anda saldırabilir (en çok +2),
    ///   saldırılar arası boşluk kısalır, atıcılar oyuncunun gideceği yere nişan alır, bekleyenler yaklaşır.
    /// Uyarı süreleri hiçbir zaman kısalmaz: oyuncu her saldırıyı görüp tepki verebilir.
    /// </summary>
    public static class EnemyCoordinator
    {
        /// <summary>Aynı anda saldırabilecek yakın dövüşçü sayısı.</summary>
        public static int MaxMelee = 2;
        /// <summary>Aynı anda saldırabilecek uzak saldırgan sayısı (mermi, dalış, alan).</summary>
        public static int MaxRanged = 2;
        /// <summary>Baskı puanı başına eklenen saldırgan (en çok bu kadar puan sayılır).</summary>
        public static int MaxPressureBonus = 2;

        /// <summary>İki saldırı başlangıcı arasındaki en kısa süre (normal / baskı altında).</summary>
        public static float MinGap = 0.25f;
        public static float MinGapUnderPressure = 0.1f;

        private static readonly HashSet<EnemyController> melee = new HashSet<EnemyController>();
        private static readonly HashSet<EnemyController> ranged = new HashSet<EnemyController>();
        private static float lastStartTime = -10f;
        private static int pressureFrame = -1;
        private static int pressure;

        public static int AttackerCount { get { Prune(); return melee.Count + ranged.Count; } }

        /// <summary>
        /// Oyuncunun ne kadar savunmasız olduğu (0-4): elde zar yok, dash yok, kökle tutuluyor, son zar.
        /// Kare başına bir kez hesaplanır.
        /// </summary>
        public static int Pressure
        {
            get
            {
                if (pressureFrame == Time.frameCount) return pressure;
                pressureFrame = Time.frameCount;
                pressure = 0;
                PlayerRoot p = PlayerRoot.Instance;
                if (p == null || !p.Dice.IsAlive) return pressure;
                if (p.Dice.InHandCount == 0) pressure++;
                if (p.Motor != null && p.Motor.DashChargesLeft == 0) pressure++;
                if (p.Motor != null && p.Motor.IsRooted) pressure++;
                if (p.Dice.Life == 1) pressure++;
                return pressure;
            }
        }

        /// <summary>Oyuncu savunmasız mı? (baskı puanı en az 1)</summary>
        public static bool PlayerVulnerable => Pressure > 0;

        private static int Bonus => Mathf.Min(MaxPressureBonus, Pressure);

        /// <summary>Bu düşman şimdi bu tür bir saldırıya başlayabilir mi?</summary>
        public static bool CanAttack(EnemyController enemy, bool isRanged)
        {
            Prune();
            if (enemy != null && enemy.IsElite) return true;
            if (melee.Contains(enemy) || ranged.Contains(enemy)) return true;

            float gap = PlayerVulnerable ? MinGapUnderPressure : MinGap;
            if (Time.time - lastStartTime < gap) return false;

            HashSet<EnemyController> set = isRanged ? ranged : melee;
            int limit = (isRanged ? MaxRanged : MaxMelee) + Bonus;
            return set.Count < limit;
        }

        /// <summary>Yakın dövüşçü yaklaşabilir mi? (Sırası yoksa çevrede bekler.)</summary>
        public static bool HasFreeSlot(EnemyController enemy)
        {
            Prune();
            if (enemy != null && enemy.IsElite) return true;
            return melee.Contains(enemy) || melee.Count < MaxMelee + Bonus;
        }

        public static void Begin(EnemyController enemy, bool isRanged)
        {
            if (enemy == null) return;
            (isRanged ? ranged : melee).Add(enemy);
            lastStartTime = Time.time;
        }

        public static void End(EnemyController enemy)
        {
            if (enemy == null) return;
            melee.Remove(enemy);
            ranged.Remove(enemy);
        }

        private static void Prune()
        {
            melee.RemoveWhere(e => e == null || e.IsDead);
            ranged.RemoveWhere(e => e == null || e.IsDead);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            melee.Clear();
            ranged.Clear();
            lastStartTime = -10f;
            pressureFrame = -1;
        }
    }
}
