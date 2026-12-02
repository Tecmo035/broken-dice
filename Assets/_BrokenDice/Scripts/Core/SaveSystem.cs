using System;
using System.Collections.Generic;
using System.IO;
using BrokenDice.Boons;
using BrokenDice.Dungeons;
using BrokenDice.Sanctuary;
using UnityEngine;

namespace BrokenDice.Core
{
    /// <summary>
    /// Kalıcı ilerlemenin diske kaydı (JSON). Oyun açılırken otomatik yüklenir.
    /// Kaydedilenler: Kırıntı, statlar, açılan zindanlar, geri alınan yüzler ve Yüz Güçleri,
    /// zarlar (sayı + her birinin yüzü), sahip olunan ve takılı kalıcı eşyalar.
    /// Kaydetme anları: Sığınak'ta her satın alma/ekran kapanışı, zindan bitişi, ölüm ve oyundan çıkış.
    /// Dosya: Application.persistentDataPath/brokendice_save.json
    /// </summary>
    public static class SaveSystem
    {
        private const string FileName = "brokendice_save.json";
        private const int Version = 2; // 2: Parça Sunağı animasyonları ve demo sonu bayrağı

        [Serializable]
        private class SaveData
        {
            public int version = Version;
            public int currency;
            public int highestUnlocked = 1;
            /// <summary>Kaydın yazıldığı dünya düzeni (dünya başına bölüm). 0 = eski kayıt → mevcut düzen (9) sayılır.</summary>
            public int dungeonsPerWorld;
            /// <summary>1-1 ilk kez bitirildiğinde verilen kalıcı hikâye zarı verildi mi (eski kayıtlarda yok → false).</summary>
            public bool firstDungeonDieGranted;
            public List<int> shards = new List<int>();
            /// <summary>Sunağa oturma animasyonu oynamış parçalar (sürüm 1 kayıtlarda yok → sahip olunanlar oynamış sayılır).</summary>
            public List<int> placedShards = new List<int>();
            /// <summary>Demo sonu ekranı gösterildi mi?</summary>
            public bool demoEndSeen;
            public bool prophetDieGranted;
            /// <summary>Zindanda bulunup Sığınak'a katılan NPC'ler.</summary>
            public List<string> foundNpcs = new List<string>();
            public List<string> seenCinematics = new List<string>();
            public List<string> facePowers = new List<string>();
            public List<string> chosenFacePowers = new List<string>();
            public int strength = PlayerStats.StartingValue;
            public int agility = PlayerStats.StartingValue;
            public int intellect = PlayerStats.StartingValue;
            public int vitality = PlayerStats.StartingValue;
            /// <summary>Dayanıklılık eşiklerinden tüketilen zar hakkı (eski kayıtlarda yok → 0, Load göç yapar).</summary>
            public int vitalityDiceGranted;
            public List<int> dieFaces = new List<int>();
            public List<string> ownedRelics = new List<string>();
            public List<string> equippedRelics = new List<string>();
        }

        public static string FilePath => Path.Combine(Application.persistentDataPath, FileName);
        public static bool Loaded { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Initialize()
        {
            Load();
            Application.quitting -= Save;
            Application.quitting += Save;
        }

        public static void Save()
        {
            int currency = Currency.Amount;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            // Geliştirici koşusu sürerken yerden toplanan Kırıntı diske gitmez: koşu başındaki miktar yazılır
            // (ölüm ekranı ve duraklatma menüsü koşu bitmeden kaydeder, oyundan çıkışta da kayıt yazılır)
            int? devSnapshot = BrokenDice.DevTools.DevSession.RunCurrencySnapshot;
            if (devSnapshot.HasValue) currency = devSnapshot.Value;
#endif
            try
            {
                SaveData d = new SaveData
                {
                    currency = currency,
                    highestUnlocked = GameProgress.HighestUnlockedDungeon,
                    dungeonsPerWorld = CurrentPerWorld,
                    firstDungeonDieGranted = GameProgress.FirstDungeonDieGranted,
                    shards = new List<int>(GameProgress.Shards),
                    placedShards = new List<int>(GameProgress.PlacedShards),
                    demoEndSeen = GameProgress.DemoEndSeen,
                    prophetDieGranted = GameProgress.ProphetDieGranted,
                    foundNpcs = new List<string>(GameProgress.FoundNpcs),
                    seenCinematics = new List<string>(GameProgress.SeenCinematics),
                    strength = PlayerStats.Strength,
                    agility = PlayerStats.Agility,
                    intellect = PlayerStats.Intellect,
                    vitality = PlayerStats.Vitality,
                    vitalityDiceGranted = PlayerStats.VitalityDiceGranted,
                    dieFaces = new List<int>(Loadout.DieFaces),
                };
                foreach (BoonDefinition p in GameProgress.FacePowers) if (p != null) d.facePowers.Add(p.name);
                foreach (BoonDefinition p in GameProgress.ChosenFacePowers) if (p != null) d.chosenFacePowers.Add(p.name);
                foreach (RelicDefinition r in Loadout.OwnedRelics) if (r != null) d.ownedRelics.Add(r.name);
                foreach (RelicDefinition r in Loadout.EquippedRelics) if (r != null) d.equippedRelics.Add(r.name);

                File.WriteAllText(FilePath, JsonUtility.ToJson(d, true));
            }
            catch (Exception e)
            {
                Debug.LogWarning("[Broken Dice] Kayıt yazılamadı: " + e.Message);
            }
        }

        public static void Load()
        {
            Loaded = true;
            SaveData d = null;
            try
            {
                if (File.Exists(FilePath)) d = JsonUtility.FromJson<SaveData>(File.ReadAllText(FilePath));
            }
            catch (Exception e)
            {
                Debug.LogWarning("[Broken Dice] Kayıt okunamadı, sıfırdan başlanıyor: " + e.Message);
            }

            if (d == null)
            {
                ResetState();
                return;
            }

            // Göç: kayıt farklı bir dünya düzeniyle (ör. dünya başına 5 bölüm) yazıldıysa açık bölüm yeni düzene taşınır
            bool layoutMigrated = false;
            if (d.dungeonsPerWorld > 0 && d.dungeonsPerWorld != CurrentPerWorld)
            {
                int old = d.highestUnlocked;
                d.highestUnlocked = WorldGenerator.RemapDungeonNumber(old, d.dungeonsPerWorld, CurrentPerWorld);
                Debug.Log($"[Broken Dice] Kayıt yeni dünya düzenine taşındı: {d.dungeonsPerWorld} → {CurrentPerWorld} bölüm/dünya, açık bölüm {old} → {d.highestUnlocked}.");
                layoutMigrated = true;
            }

            Currency.Load(d.currency);
            PlayerStats.Load(d.strength, d.agility, d.intellect, d.vitality);
            PlayerStats.LoadVitalityDiceGranted(d.vitalityDiceGranted);
            // Göç (sürüm 1): eski kayıtta animasyon listesi yok; zaten alınmış parçalar yerinde sayılır, animasyon tekrar oynamaz
            List<int> placed = d.version < 2 ? new List<int>(d.shards ?? new List<int>()) : d.placedShards;
            GameProgress.Load(d.highestUnlocked, d.shards, ResolveFacePowers(d.facePowers), ResolveFacePowers(d.chosenFacePowers), d.firstDungeonDieGranted,
                placed, d.demoEndSeen, MigrateFoundNpcs(d), d.prophetDieGranted, d.seenCinematics);

            SanctuaryCatalog catalog = SanctuaryCatalog.Instance;
            List<RelicDefinition> owned = new List<RelicDefinition>();
            List<RelicDefinition> equipped = new List<RelicDefinition>();
            if (catalog != null)
            {
                foreach (string n in d.ownedRelics) { RelicDefinition r = catalog.FindRelic(n); if (r != null) owned.Add(r); }
                foreach (string n in d.equippedRelics) { RelicDefinition r = catalog.FindRelic(n); if (r != null) equipped.Add(r); }
            }
            Loadout.Load(d.dieFaces, owned, equipped);

            // Loadout.Load kaydı düzeltti mi? (tavanı aşan zarlar atıldı / yüzler sıraya oturtuldu)
            bool diceFixed = !SameList(d.dieFaces, Loadout.DieFaces);
            if (diceFixed)
                Debug.Log($"[Broken Dice] Kayıttaki zarlar düzeltildi: [{Join(d.dieFaces)}] → [{Join(Loadout.DieFaces)}].");

            // Göç: statlar ve Loadout yüklendikten SONRA Dayanıklılık eşiklerinin zarlarını ver
            // (eski kayıtta Dayanıklılık ≥10 ama sayaç 0 olabilir). Sayaç değiştiyse (zar eklendi ya da tavan
            // doluyken eşik tüketildi) kaydı hemen güncelle.
            PlayerStats.SyncVitalityDice();
            bool counterChanged = PlayerStats.VitalityDiceGranted != d.vitalityDiceGranted;
            if (counterChanged)
                Debug.Log($"[Broken Dice] Dayanıklılık zarı sayacı güncellendi: {d.vitalityDiceGranted} → {PlayerStats.VitalityDiceGranted}.");

            // Tek kayıt yazımı. Save, Load'u çağırmaz; özyineleme yok.
            if (diceFixed || counterChanged || layoutMigrated) Save();
        }

        /// <summary>
        /// Göç: NPC kilidinden önceki kayıtlarda liste yok. 1-3'ü geçmiş oyuncu Eğitmen'i, 1-5'i geçmiş oyuncu Tüccar'ı
        /// bulmuş sayılır (kurtarma bölümünü bitirmeden ileri gidilemez).
        /// </summary>
        private static List<string> MigrateFoundNpcs(SaveData d)
        {
            List<string> found = d.foundNpcs != null ? new List<string>(d.foundNpcs) : new List<string>();
            if (d.highestUnlocked > 3 && !found.Contains("Trainer")) found.Add("Trainer");
            if (d.highestUnlocked > 5 && !found.Contains("Merchant")) found.Add("Merchant");
            // Zar Ustası 1-9 bitince gelir (1-9'u geçmiş eski kayıtta zaten gelmiş sayılır)
            if (d.highestUnlocked > GameProgress.ProphetDungeonNumber && !found.Contains(GameProgress.ProphetUnlockNpc)) found.Add(GameProgress.ProphetUnlockNpc);
            return found;
        }

        private static int CurrentPerWorld => WorldCatalog.Instance != null ? Mathf.Max(1, WorldCatalog.Instance.dungeonsPerWorld) : 9;

        /// <summary>İki zar listesi aynı sırada aynı yüzleri mi taşıyor? (null boş liste sayılır)</summary>
        private static bool SameList(List<int> a, List<int> b)
        {
            int countA = a != null ? a.Count : 0;
            int countB = b != null ? b.Count : 0;
            if (countA != countB) return false;
            for (int i = 0; i < countA; i++) if (a[i] != b[i]) return false;
            return true;
        }

        private static string Join(List<int> faces) => faces != null ? string.Join(", ", faces) : "";

        /// <summary>Kaydı siler ve her şeyi başlangıca döndürür.</summary>
        public static void Delete()
        {
            try { if (File.Exists(FilePath)) File.Delete(FilePath); }
            catch (Exception e) { Debug.LogWarning("[Broken Dice] Kayıt silinemedi: " + e.Message); }
            ResetState();
        }

        private static void ResetState()
        {
            Currency.Load(0);
            PlayerStats.Reset();
            GameProgress.Reset();
            Loadout.Reset();
        }

        /// <summary>Yüz Güçleri dosya adından bulunur (tema kataloğundaki bossların güçleri).</summary>
        private static List<BoonDefinition> ResolveFacePowers(List<string> names)
        {
            List<BoonDefinition> result = new List<BoonDefinition>();
            WorldCatalog world = WorldCatalog.Instance;
            if (names == null || world == null || world.themes == null) return result;
            foreach (string n in names)
            {
                foreach (RealmDefinition realm in world.themes)
                {
                    if (realm != null && realm.facePower != null && realm.facePower.name == n)
                    {
                        result.Add(realm.facePower);
                        break;
                    }
                }
            }
            return result;
        }
    }
}
