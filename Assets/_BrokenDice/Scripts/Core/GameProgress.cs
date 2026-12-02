using System;
using System.Collections.Generic;

namespace BrokenDice.Core
{
    /// <summary>
    /// Oyuncunun kalıcı ilerlemesi: açılan zindanlar ve toplanan parçalar.
    /// SaveSystem ile diske kaydedilir.
    /// </summary>
    public static class GameProgress
    {
        /// <summary>İlk hikâye zarını veren zindan numarası (1-1).</summary>
        public const int FirstStoryDieDungeonNumber = 1;

        /// <summary>1-1 ilk kez bitirildiğinde verilen kalıcı hikâye zarının yüz sayısı (d4).</summary>
        public const int FirstStoryDieFaces = 4;

        /// <summary>1-1 hikâye zarının Loadout kaynak etiketi.</summary>
        public const string FirstStoryDieSource = "1-1 hikâye zarı";

        /// <summary>Açık olan en yüksek zindan numarası (1'den başlar).</summary>
        public static int HighestUnlockedDungeon { get; private set; } = 1;

        /// <summary>1-1 ilk kez bitirildiğinde verilen kalıcı hikâye zarı daha önce verildi mi? (SaveSystem ile saklanır.)</summary>
        public static bool FirstDungeonDieGranted { get; private set; }

        /// <summary>Parçası alınmış diyarlar (diyar numarası).</summary>
        public static readonly HashSet<int> Shards = new HashSet<int>();

        /// <summary>Parça Sunağı'nda yerine oturma animasyonu bir kez oynamış parçalar (diyar numarası).</summary>
        public static readonly HashSet<int> PlacedShards = new HashSet<int>();

        /// <summary>
        /// Zindanda bulunup Sığınak'a katılan NPC'ler (SanctuaryRole adı: "Trainer", "Merchant").
        /// Bulunmamış kilitli NPC Sığınak'ta görünmez. Kilitli olanlar: <see cref="LockedNpcs"/>.
        /// </summary>
        public static readonly HashSet<string> FoundNpcs = new HashSet<string>();

        /// <summary>Bulunana kadar Sığınak'ta görünmeyen NPC'ler. (Zar Ustası şimdilik baştan açık.)</summary>
        public static readonly string[] LockedNpcs = { "Trainer", "Merchant" };

        /// <summary>NPC Sığınak'ta görünür mü? Kilitli listede değilse her zaman açık.</summary>
        public static bool IsNpcAvailable(string npcId) => System.Array.IndexOf(LockedNpcs, npcId) < 0 || FoundNpcs.Contains(npcId);

        /// <summary>NPC'yi bulundu olarak işaretler. Kaydetmez. Yeni bulunduysa true.</summary>
        public static bool MarkNpcFound(string npcId)
        {
            if (string.IsNullOrEmpty(npcId) || !FoundNpcs.Add(npcId)) return false;
            Changed?.Invoke();
            return true;
        }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        /// <summary>Geliştirici: NPC kilitlerini sıfırlar (hepsi kilitli) ya da hepsini açar. Kaydetmez.</summary>
        public static void DevSetAllNpcsFound(bool found)
        {
            FoundNpcs.Clear();
            if (found) foreach (string id in LockedNpcs) FoundNpcs.Add(id);
            Changed?.Invoke();
        }
#endif

        /// <summary>Demo sonu ekranı gösterildi mi? (Bir kez gösterilir; geliştirici panelinden tekrar tetiklenebilir.)</summary>
        public static bool DemoEndSeen { get; private set; }

        /// <summary>Parçanın sunağa oturma animasyonu oynadı olarak işaretler. Kaydetmez.</summary>
        public static void MarkShardPlaced(int realmIndex)
        {
            if (PlacedShards.Add(realmIndex)) Changed?.Invoke();
        }

        /// <summary>Demo sonu ekranı bayrağını değiştirir. Kaydetmez.</summary>
        public static void SetDemoEndSeen(bool seen)
        {
            if (DemoEndSeen == seen) return;
            DemoEndSeen = seen;
            Changed?.Invoke();
        }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        /// <summary>Geliştirici: parçayı verir ya da geri alır (geri alınca oturma animasyonu da sıfırlanır). Kaydetmez.</summary>
        public static void DevSetShard(int realmIndex, bool owned)
        {
            bool changed = owned ? Shards.Add(realmIndex) : Shards.Remove(realmIndex);
            if (!owned) changed |= PlacedShards.Remove(realmIndex);
            if (changed) Changed?.Invoke();
        }

        /// <summary>Geliştirici: bütün parça oturma animasyonlarını yeniden oynatılabilir yapar. Kaydetmez.</summary>
        public static void DevResetPlacedShards()
        {
            if (PlacedShards.Count == 0) return;
            PlacedShards.Clear();
            Changed?.Invoke();
        }
#endif

        /// <summary>Bosslardan kazanılan kalıcı güçler (Yüz Gücü), kazanılma sırasıyla.</summary>
        public static readonly List<BrokenDice.Boons.BoonDefinition> FacePowers = new List<BrokenDice.Boons.BoonDefinition>();

        /// <summary>Yeni kalıcı güç ekler. Zaten varsa false.</summary>
        public static bool AddFacePower(BrokenDice.Boons.BoonDefinition power)
        {
            if (power == null || FacePowers.Contains(power)) return false;
            FacePowers.Add(power);
            Changed?.Invoke();
            return true;
        }

        /// <summary>Oyuncunun Sığınak'ta (Tanrının Zarı) seçtiği Yüz Güçleri.</summary>
        public static readonly List<BrokenDice.Boons.BoonDefinition> ChosenFacePowers = new List<BrokenDice.Boons.BoonDefinition>();

        /// <summary>Yüz Gücü yuva sayısı: 1, 10. yüzde 2, 25. yüzde 3.</summary>
        public static int FacePowerSlots => Shards.Count >= 25 ? 3 : Shards.Count >= 10 ? 2 : 1;

        /// <summary>
        /// Bölüme takılı başlayan kalıcı güçler. Oyuncu seçim yaptıysa seçtikleri (yuva sayısı kadar),
        /// hiç seçim yapmadıysa en son kazanılanlar takılır.
        /// </summary>
        public static List<BrokenDice.Boons.BoonDefinition> EquippedFacePowers()
        {
            int slots = FacePowerSlots;
            List<BrokenDice.Boons.BoonDefinition> result = new List<BrokenDice.Boons.BoonDefinition>();
            foreach (var p in ChosenFacePowers) if (p != null && FacePowers.Contains(p) && result.Count < slots) result.Add(p);
            if (result.Count > 0) return result;

            int start = System.Math.Max(0, FacePowers.Count - slots);
            return FacePowers.GetRange(start, FacePowers.Count - start);
        }

        public static bool IsFacePowerEquipped(BrokenDice.Boons.BoonDefinition power) => EquippedFacePowers().Contains(power);

        /// <summary>Yüz Gücünü takar ya da çıkarır. Yuvalar doluysa false.</summary>
        public static bool ToggleFacePower(BrokenDice.Boons.BoonDefinition power)
        {
            if (power == null || !FacePowers.Contains(power)) return false;
            // İlk seçimde şu an takılı olanlar seçim listesine alınır
            if (ChosenFacePowers.Count == 0) ChosenFacePowers.AddRange(EquippedFacePowers());

            if (ChosenFacePowers.Remove(power)) { Changed?.Invoke(); return true; }
            if (ChosenFacePowers.Count >= FacePowerSlots) return false;
            ChosenFacePowers.Add(power);
            Changed?.Invoke();
            return true;
        }

        public static event Action Changed;

        /// <summary>
        /// Verilen koşullarda 1-1 ilk bitiriş hikâye zarının verilip verilmeyeceğini belirleyen saf karar yardımcısı.
        /// MonoBehaviour gerektirmez; EditMode testlerinden doğrudan çağrılabilir.
        /// </summary>
        public static bool ShouldGrantFirstDungeonDie(int dungeonNumber, bool alreadyGranted, bool isDevRun, int currentDiceCount)
        {
            if (isDevRun) return false;
            if (alreadyGranted) return false;
            if (dungeonNumber != FirstStoryDieDungeonNumber) return false;
            return currentDiceCount < Loadout.AbsoluteMaxDice;
        }

        /// <summary>
        /// 1-1 ilk kez normal koşuda bitirildiğinde <see cref="Loadout.GrantPermanentDie"/> ile kalıcı d4 ekler
        /// ve tek seferlik bayrağı işaretler. Geliştirici koşusunda zar vermez ve bayrağı değiştirmez.
        /// Zar tavanı doluyken zar eklenmez (false döner) ancak 1-1 hakkı tüketilmiş sayılır.
        /// Kaydetmez: kaydetmek çağıranın işidir.
        /// </summary>
        /// <returns>Zar gerçekten Loadout'a eklendiyse true.</returns>
        public static bool TryGrantFirstDungeonDie(int dungeonNumber, bool isDevRun = false)
        {
            bool granted = GrantFirstDungeonDieCore(dungeonNumber, isDevRun, out bool flagChanged);
            if (flagChanged) Changed?.Invoke();
            return granted;
        }

        /// <summary>
        /// Zindan bitince çağrılır: sıradaki açılır, boss zindanıysa parça eklenir,
        /// 1-1 ilk kez normal koşuda bitirildiyse 2. kalıcı zar verilir.
        /// Geliştirici koşusunda ilerleme ve hikâye zarı yazılmaz.
        /// </summary>
        /// <returns>Bu bitirişte 1-1 hikâye zarı gerçekten verildiyse true.</returns>
        public static bool CompleteDungeon(int dungeonNumber, bool isBoss, int realmIndex, bool isDevRun = false)
        {
            if (isDevRun) return false;
            if (dungeonNumber + 1 > HighestUnlockedDungeon) HighestUnlockedDungeon = dungeonNumber + 1;
            if (isBoss) Shards.Add(realmIndex);

            bool grantedFirstDie = GrantFirstDungeonDieCore(dungeonNumber, isDevRun, out _);
            Changed?.Invoke();
            return grantedFirstDie;
        }

        private static bool GrantFirstDungeonDieCore(int dungeonNumber, bool isDevRun, out bool flagChanged)
        {
            flagChanged = false;
            if (isDevRun || FirstDungeonDieGranted || dungeonNumber != FirstStoryDieDungeonNumber)
                return false;

            bool granted = ShouldGrantFirstDungeonDie(dungeonNumber, FirstDungeonDieGranted, isDevRun, Loadout.MaxDice)
                           && Loadout.GrantPermanentDie(FirstStoryDieFaces, FirstStoryDieSource);
            FirstDungeonDieGranted = true;
            flagChanged = true;
            return granted;
        }

        public static bool IsUnlocked(int dungeonNumber) => dungeonNumber <= HighestUnlockedDungeon;

        /// <summary>Kayıttan yükleme.</summary>
        public static void Load(int highestUnlocked, IEnumerable<int> shards, IEnumerable<BrokenDice.Boons.BoonDefinition> facePowers,
            IEnumerable<BrokenDice.Boons.BoonDefinition> chosen = null, bool firstDungeonDieGranted = false,
            IEnumerable<int> placedShards = null, bool demoEndSeen = false, IEnumerable<string> foundNpcs = null)
        {
            FoundNpcs.Clear();
            if (foundNpcs != null) foreach (string n in foundNpcs) if (!string.IsNullOrEmpty(n)) FoundNpcs.Add(n);
            PlacedShards.Clear();
            if (placedShards != null) foreach (int s in placedShards) PlacedShards.Add(s);
            DemoEndSeen = demoEndSeen;
            ChosenFacePowers.Clear();
            if (chosen != null) foreach (var c in chosen) if (c != null && !ChosenFacePowers.Contains(c)) ChosenFacePowers.Add(c);
            HighestUnlockedDungeon = Math.Max(1, highestUnlocked);
            FirstDungeonDieGranted = firstDungeonDieGranted;
            Shards.Clear();
            if (shards != null) foreach (int s in shards) Shards.Add(s);
            FacePowers.Clear();
            if (facePowers != null) foreach (var p in facePowers) if (p != null && !FacePowers.Contains(p)) FacePowers.Add(p);
            Changed?.Invoke();
        }

        public static void Reset() => Load(1, null, null, null, false, null, false, null);
    }
}
