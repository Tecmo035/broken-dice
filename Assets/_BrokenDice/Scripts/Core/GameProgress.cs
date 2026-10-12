using System;
using System.Collections.Generic;

namespace BrokenDice.Core
{
    /// <summary>
    /// Oyuncunun kalıcı ilerlemesi: açılan zindanlar ve toplanan parçalar.
    /// Şimdilik oturum boyunca tutulur; JSON kayıt Aşama 8'de bağlanacak.
    /// </summary>
    public static class GameProgress
    {
        /// <summary>Açık olan en yüksek zindan numarası (1'den başlar).</summary>
        public static int HighestUnlockedDungeon { get; private set; } = 1;

        /// <summary>Parçası alınmış diyarlar (diyar numarası).</summary>
        public static readonly HashSet<int> Shards = new HashSet<int>();

        public static event Action Changed;

        /// <summary>Zindan bitince çağrılır: sıradaki açılır, boss zindanıysa parça eklenir.</summary>
        public static void CompleteDungeon(int dungeonNumber, bool isBoss, int realmIndex)
        {
            if (dungeonNumber + 1 > HighestUnlockedDungeon) HighestUnlockedDungeon = dungeonNumber + 1;
            if (isBoss) Shards.Add(realmIndex);
            Changed?.Invoke();
        }

        public static bool IsUnlocked(int dungeonNumber) => dungeonNumber <= HighestUnlockedDungeon;

        /// <summary>Kayıttan yükleme için (Aşama 8).</summary>
        public static void Load(int highestUnlocked, IEnumerable<int> shards)
        {
            HighestUnlockedDungeon = Math.Max(1, highestUnlocked);
            Shards.Clear();
            foreach (int s in shards) Shards.Add(s);
            Changed?.Invoke();
        }
    }
}
