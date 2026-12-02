using System.Collections;
using System.Collections.Generic;
using BrokenDice.CameraSystem;
using BrokenDice.Core;
using BrokenDice.Dungeons;
using BrokenDice.Enemies;
using BrokenDice.Player;
using BrokenDice.UI;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace BrokenDice.Rooms
{
    /// <summary>
    /// Bir zindan koşusunu yönetir. Zindan verisini (DungeonDefinition) okur:
    /// - Normal zindan: diyarın oda sayısı aralığında rastgele oda (son oda elit).
    /// - Boss zindanı: 2-3 oda + boss arenası, sonunda parça.
    /// Odaları sırayla yükler, kapı ödüllerini seçer, zorluğu dalga sistemine iletir.
    /// Oyuncu odalar arasında silinmez; zarları, Kırıntıları ve Lütufları korunur.
    /// </summary>
    public class DungeonRun : MonoBehaviour
    {
        [SerializeField, Tooltip("Sığınak'tan seçim yapılmadıysa oynanacak zindan numarası (1 = Dünya 1'in ilk zindanı, 5 = ilk boss, 6 = Dünya 2...).")] private int testDungeonNumber = 1;
        [SerializeField, Tooltip("İsteğe bağlı: elle hazırlanmış bir zindan dosyası. Doluysa numara yerine bu oynanır.")] private DungeonDefinition defaultDungeon;
        [SerializeField] private float fadeTime = 0.35f;
        [SerializeField, Tooltip("Sığınak sahnesinin adı. Build Settings'te yoksa zindan sıradaki zindanla baştan başlar.")] private string sanctuarySceneName = "Sanctuary";
        [SerializeField, Tooltip("Oyuncu bu yüksekliğin altına düşerse odanın giriş noktasına ışınlanır.")] private float fallResetY = -5f;
        [SerializeField, Tooltip("1-1 hikâye zarı kazanıldığında YENİ ZAR yazısının çıkmasından önceki bekleme (sn).")] private float newDieBannerDelay = 0.5f;

        public static DungeonRun Current { get; private set; }

        public DungeonDefinition Dungeon { get; private set; }
        /// <summary>Şu ana kadar girilen oda sayısı (1'den başlar).</summary>
        public int RoomNumber { get; private set; }
        /// <summary>Bu koşunun toplam oda sayısı (son oda dahil).</summary>
        public int TotalRooms { get; private set; }
        public Room CurrentRoom { get; private set; }

        private Room finalRoom;
        private readonly List<Room> usedRooms = new List<Room>();
        private bool transitioning;

        private void Awake()
        {
            Current = this;
        }

        private void OnDestroy()
        {
            // Koşu yarıda bırakıldıysa (menüden çıkış) günlüğe yazılır
            RunStats.EndRun("Bırakıldı");
            if (Current == this) Current = null;
            DifficultySettings.Current = DifficultySettings.Default;
        }

        private void Update()
        {
            if (transitioning || CurrentRoom == null) return;

            PlayerRoot player = PlayerRoot.Instance;
            if (player == null || player.transform.position.y >= fallResetY) return;

            Transform entry = CurrentRoom.EntryPoint;
            if (entry == null) return;

            // Güvenlik ağı: oyuncu herhangi bir nedenle haritanın altına düşerse hasarsız girişe döndürülür
            float fallY = player.transform.position.y;
            player.Motor.Teleport(entry.position);
            player.transform.rotation = Quaternion.LookRotation(entry.forward, Vector3.up);
            if (IsometricCameraRig.Main != null) IsometricCameraRig.Main.SnapToTarget();
            Debug.LogWarning($"[Broken Dice] Oyuncu haritanın altına düştü (y={fallY:F2}, oda: {CurrentRoom.name}); giriş noktasına ışınlandı.", this);
        }

        private IEnumerator Start()
        {
            Dungeon = DungeonSession.Selected != null ? DungeonSession.Selected
                    : defaultDungeon != null ? defaultDungeon
                    : WorldGenerator.CreateDungeon(testDungeonNumber);
            if (Dungeon == null || Dungeon.realm == null)
            {
                Debug.LogError("[Broken Dice] DungeonRun: Zindan üretilemedi. Resources/Dungeons/WorldCatalog dosyasında tema var mı?", this);
                yield break;
            }
            DungeonSession.Selected = Dungeon;
            DifficultySettings.Current = Dungeon.ToDifficulty();
            RunStats.StartRun(Dungeon.number, Dungeon.displayName);

            PlanRun();

            // İlk karede oyuncunun hazır olmasını bekle
            yield return null;
            yield return LoadRoom(PickNormalRoom(), RandomReward(), false);

            PlayerRoot player = PlayerRoot.Instance;
            if (player != null)
            {
                DamageNumbers.Show(player.transform.position + Vector3.up * 3.2f, Dungeon.displayName.ToUpperInvariant(), UITextKey.Title, 0.8f, 30f);
            }
        }

        /// <summary>Oda sayısını ve son odayı belirler.</summary>
        private void PlanRun()
        {
            RealmDefinition realm = Dungeon.realm;

            // Normal bölüm: dünyanın oda aralığı (son oda elit). Boss bölümü: 2–3 oda + boss arenası
            if (Dungeon.isBossDungeon)
            {
                Vector2Int approach = Dungeon.bossApproachRooms;
                int lo = Mathf.Max(1, Mathf.Min(approach.x, approach.y));
                int hi = Mathf.Max(lo, Mathf.Max(approach.x, approach.y));
                TotalRooms = Random.Range(lo, hi + 1) + 1;
            }
            else
            {
                TotalRooms = Random.Range(Mathf.Max(2, Dungeon.MinRooms), Mathf.Max(Dungeon.MinRooms, Dungeon.MaxRooms) + 1);
            }
            bool isMiniBoss = false;
            if (Dungeon.isBossDungeon)
            {
                finalRoom = realm.bossArena;
            }
            else if (IsMiniBossDungeon(realm))
            {
                isMiniBoss = true;
                finalRoom = realm.miniBossRoom;
            }
            else
            {
                finalRoom = realm.eliteRooms != null && realm.eliteRooms.Length > 0
                    ? realm.eliteRooms[Random.Range(0, realm.eliteRooms.Length)]
                    : null;
            }

            string finalLabel = Dungeon.isBossDungeon ? "boss arenası"
                : isMiniBoss ? "mini boss arenası"
                : "elit oda";
            Debug.Log($"[Broken Dice] {Dungeon.displayName}: {TotalRooms} oda ({TotalRooms - 1} normal + {finalLabel})");
        }

        /// <summary>Bu bölüm diyarın mini boss bölümü mü? (Sıra 0 veya arena boşsa kapalı.)</summary>
        private bool IsMiniBossDungeon(RealmDefinition realm)
        {
            if (realm == null || realm.miniBossRoom == null || realm.miniBossDungeonIndex <= 0) return false;
            WorldCatalog catalog = WorldCatalog.Instance;
            int perWorld = catalog != null ? Mathf.Max(1, catalog.dungeonsPerWorld) : 9;
            return WorldGenerator.IndexInWorld(Dungeon.number, perWorld) == realm.miniBossDungeonIndex;
        }

        // ---------------------------------------------------------------- Oda olayları

        /// <summary>Oda temizlenince: +1 zar (maksimumdaysa biraz Kırıntı).</summary>
        public void OnRoomCleared(Room room)
        {
            PlayerRoot player = PlayerRoot.Instance;
            RoomAssets assets = RoomAssets.Instance;
            if (player == null) return;

            RunStats.RoomCleared();

            // Oda bitince yerde kalan çatlak zarlar otomatik toplanır, sonra +1 zar verilir
            player.Dice.ClearCracked(true);

            Vector3 textPos = player.transform.position + Vector3.up * 2.5f;
            if (player.Dice.AddDie())
            {
                DamageNumbers.Show(textPos, "+1 ZAR", UITextKey.DieResult, 1.4f, 50f);
            }
            else if (assets != null)
            {
                Currency.Add(assets.currencyWhenDiceFull);
                DamageNumbers.Show(textPos, $"+{assets.currencyWhenDiceFull} KIRINTI", UITextKey.Currency, 1f, 50f);
            }
        }

        /// <summary>Sandık açılınca çıkış kapılarını hedef ve ödülleriyle açar.</summary>
        public void OpenExits(Room room)
        {
            RoomExit[] exits = room.Exits;
            if (exits == null || exits.Length == 0) return;

            if (room.Kind == RoomKind.Elite || room.Kind == RoomKind.Boss)
            {
                exits[0].Open(ExitKind.Finish, RoomReward.None, OnExitPassed);
                return;
            }

            if (RoomNumber >= TotalRooms - 1)
            {
                // Son odadan önce tek kapı açılır: elit oda ya da boss arenası
                exits[0].Open(Dungeon.isBossDungeon ? ExitKind.Boss : ExitKind.Elite, Dungeon.isBossDungeon ? RoomReward.None : RoomReward.Currency, OnExitPassed);
                return;
            }

            List<RoomReward> rewards = ChooseRewards(Mathf.Min(2, exits.Length));
            for (int i = 0; i < exits.Length; i++)
            {
                if (i < rewards.Count) exits[i].Open(ExitKind.Normal, rewards[i], OnExitPassed);
            }
        }

        private void OnExitPassed(RoomExit exit)
        {
            if (transitioning) return;

            if (exit.Kind == ExitKind.Finish)
            {
                StartCoroutine(FinishDungeon());
                return;
            }

            bool toFinal = exit.Kind == ExitKind.Elite || exit.Kind == ExitKind.Boss;
            Room next = toFinal && finalRoom != null ? finalRoom : PickNormalRoom();
            StartCoroutine(LoadRoom(next, exit.Reward, true));
        }

        // ---------------------------------------------------------------- Geçiş

        private IEnumerator LoadRoom(Room prefab, RoomReward reward, bool fade)
        {
            if (prefab == null)
            {
                Debug.LogError("[Broken Dice] DungeonRun: Oda prefabı yok. Diyar dosyasındaki oda listelerini kontrol et.", this);
                yield break;
            }

            transitioning = true;
            PlayerRoot player = PlayerRoot.Instance;
            if (player != null)
            {
                player.Input.Locked = true;
                player.Motor.Frozen = true;
            }

            if (fade) yield return ScreenFader.FadeOut(fadeTime);

            // Havadaki zarlar ele döner, yerdeki çatlak zarlar kaybolur
            if (player != null)
            {
                player.Dice.RecallAll();
                player.Dice.ClearCracked(false);
            }

            if (CurrentRoom != null)
            {
                Destroy(CurrentRoom.gameObject);
                yield return null; // Eski odanın NavMesh'i kaldırılsın
            }

            CurrentRoom = Instantiate(prefab, Vector3.zero, Quaternion.identity);
            usedRooms.Add(prefab);
            RoomNumber++;
            yield return null; // Yeni odanın NavMesh'i pişsin

            if (player != null)
            {
                Transform entry = CurrentRoom.EntryPoint;
                player.Motor.Teleport(entry.position);
                player.Motor.Frozen = false;
                player.transform.rotation = Quaternion.LookRotation(entry.forward, Vector3.up);
                if (IsometricCameraRig.Main != null) IsometricCameraRig.Main.SnapToTarget();
            }

            if (fade) yield return ScreenFader.FadeIn(fadeTime);

            if (player != null && player.Dice.IsAlive) player.Input.Locked = false;
            transitioning = false;

            CurrentRoom.Enter(this, reward);
        }

        private IEnumerator FinishDungeon()
        {
            transitioning = true;
            PlayerRoot player = PlayerRoot.Instance;
            Vector3 textPos = player != null ? player.transform.position + Vector3.up * 3f : Vector3.zero;
            if (player != null) player.Input.Locked = true;

            bool devRun = false;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            // Geliştirici panelinden başlatılan zindan: ilerleme, Yüz Gücü ve Kırıntı ödülü yazılmaz
            devRun = DungeonSession.IsDevRun;
            // Koşu sırasında yerden toplanan Kırıntı da geri alınır
            if (devRun) BrokenDice.DevTools.DevSession.RestoreRunCurrency(false);
#endif

            bool grantedFirstDie = false;
            DamageNumbers.Show(textPos, "ZİNDAN TAMAMLANDI", UITextKey.Title, 0.7f, 30f);
            if (devRun)
            {
                yield return new WaitForSeconds(0.8f);
                DamageNumbers.Show(textPos + Vector3.down * 0.6f, "GELİŞTİRİCİ KOŞUSU · ÖDÜL YAZILMADI", UITextKey.Hint, 1.2f, 30f);
            }
            else
            {
                // Ödül: Kırıntı (+ boss zindanıysa parça, 1-1 ilk bitirişte 2. kalıcı zar)
                Currency.Add(Dungeon.completionCurrency);
                yield return new WaitForSeconds(0.8f);
                DamageNumbers.Show(textPos + Vector3.down * 0.6f, $"+{Dungeon.completionCurrency} KIRINTI", UITextKey.Currency, 1.2f, 30f);

                int realmIndex = Dungeon.realm != null ? Dungeon.realm.realmIndex : 0;
                grantedFirstDie = GameProgress.CompleteDungeon(Dungeon.number, Dungeon.isBossDungeon, realmIndex, devRun);
            }

            if (grantedFirstDie)
            {
                // Kalıcı 1-1 hikâye zarı gerçekten verildiyse ekranda "YENİ ZAR" vurgusunu göster
                yield return new WaitForSeconds(newDieBannerDelay);
                float bannerDuration = NewDieBanner.Show();
                yield return new WaitForSeconds(bannerDuration);
            }

            if (Dungeon.isBossDungeon && !devRun)
            {
                yield return new WaitForSeconds(0.8f);
                string realmName = Dungeon.realm != null ? Dungeon.realm.displayName.ToUpperInvariant() : "";
                DamageNumbers.Show(textPos + Vector3.down * 1.2f, $"YÜZ GERİ ALINDI: {realmName}", UITextKey.EliteLabel, 1.6f, 30f);

                // Temanın kalıcı gücü kazanılır
                if (Dungeon.realm != null && Dungeon.realm.facePower != null && GameProgress.AddFacePower(Dungeon.realm.facePower))
                {
                    yield return new WaitForSeconds(0.8f);
                    DamageNumbers.Show(textPos + Vector3.down * 1.8f, $"KALICI GÜÇ: {Dungeon.realm.facePower.displayName}", UITextKey.DieResult, 1.4f, 30f);
                }
            }

            RunStats.EndRun("Tamamlandı");
            yield return new WaitForSeconds(0.6f);
            DamageNumbers.Show(textPos + Vector3.down * 2.4f, RunStats.Summary(), UITextKey.Hint, 1f, 25f);
            if (!devRun) SaveSystem.Save();
            yield return new WaitForSeconds(2f);
            yield return ScreenFader.FadeOut(0.6f);
            GamePause.Clear();

            // Sığınak'a dön. Sığınak sahnesi yoksa: sıradaki zindan doğrudan başlar
            if (Application.CanStreamedLevelBeLoaded(sanctuarySceneName))
            {
                DungeonSession.Selected = null;
                SceneManager.LoadScene(sanctuarySceneName);
            }
            else
            {
                // Sıradaki zindan: elle bağlanmışsa o, yoksa sonsuz üreticiden bir sonraki numara
                DungeonDefinition next = Dungeon.next != null ? Dungeon.next : WorldGenerator.CreateDungeon(Dungeon.number + 1);
                if (next != null) DungeonSession.Selected = next;
                Scene scene = SceneManager.GetActiveScene();
                if (scene.buildIndex >= 0) SceneManager.LoadScene(scene.buildIndex);
                else SceneManager.LoadScene(scene.name);
            }
        }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        // ---------------------------------------------------------------- Geliştirici paneli

        /// <summary>Şu an oda geçişi yapılabilir mi? (Geçiş sürmüyor ve bir oda yüklü.)</summary>
        public bool DevCanTransition => !transitioning && CurrentRoom != null && Dungeon != null;

        /// <summary>Son odada mıyız? (Elit oda ya da boss arenası.)</summary>
        public bool DevInFinalRoom => CurrentRoom != null && (CurrentRoom.Kind == RoomKind.Elite || CurrentRoom.Kind == RoomKind.Boss);

        /// <summary>Sıradaki odaya geçer (kapıdan geçmiş gibi). Sıradaki oda son odaysa elit/boss odasına gider.</summary>
        public void DevNextRoom()
        {
            if (!DevCanTransition || DevInFinalRoom) return;
            if (RoomNumber >= TotalRooms - 1)
            {
                DevFinalRoom();
                return;
            }
            DevCleanupRoom();
            StartCoroutine(LoadRoom(PickNormalRoom(), RandomReward(), true));
        }

        /// <summary>Doğrudan elit odaya ya da boss arenasına gider.</summary>
        public void DevFinalRoom()
        {
            if (!DevCanTransition || DevInFinalRoom || finalRoom == null) return;
            DevCleanupRoom();
            // Normal akıştaki son kapının ödülüyle aynı
            StartCoroutine(LoadRoom(finalRoom, Dungeon.isBossDungeon ? RoomReward.None : RoomReward.Currency, true));
        }

        /// <summary>Düşmanlar odaya bağlı değil: geçişten önce kalanlar ve doğmak üzere olanlar silinir.</summary>
        private void DevCleanupRoom()
        {
            // Eski odanın dalgaları geçiş sırasında yeni düşman doğurmasın
            if (CurrentRoom != null) CurrentRoom.DevStopCombat();
            SpawnWarning.DevCancelAll();
            foreach (EnemyController e in EnemyController.Active.ToArray()) if (e != null) e.Kill(false);
        }
#endif

        // ---------------------------------------------------------------- Seçimler

        /// <summary>Normal oda seçer: önce bu koşuda hiç gelmemiş odalar, hepsi geldiyse arka arkaya aynısı gelmesin.</summary>
        private Room PickNormalRoom()
        {
            Room[] pool = Dungeon.realm.normalRooms;
            if (pool == null || pool.Length == 0) return finalRoom;

            List<Room> fresh = new List<Room>();
            foreach (Room r in pool) if (r != null && !usedRooms.Contains(r)) fresh.Add(r);
            if (fresh.Count > 0) return fresh[Random.Range(0, fresh.Count)];

            Room last = usedRooms.Count > 0 ? usedRooms[usedRooms.Count - 1] : null;
            List<Room> candidates = new List<Room>();
            foreach (Room r in pool) if (r != null && r != last) candidates.Add(r);
            if (candidates.Count == 0) candidates.AddRange(pool);
            return candidates[Random.Range(0, candidates.Count)];
        }

        /// <summary>Kapılar için birbirinden farklı ödüller seçer. Zar maksimumdaysa Zar işareti çıkmaz.</summary>
        private List<RoomReward> ChooseRewards(int count)
        {
            List<RoomReward> options = new List<RoomReward> { RoomReward.Boon, RoomReward.Currency };
            PlayerRoot player = PlayerRoot.Instance;
            if (player == null || !player.Dice.IsAtMax) options.Add(RoomReward.Dice);

            for (int i = options.Count - 1; i > 0; i--)
            {
                int j = Random.Range(0, i + 1);
                (options[i], options[j]) = (options[j], options[i]);
            }
            return options.GetRange(0, Mathf.Min(count, options.Count));
        }

        private RoomReward RandomReward()
        {
            List<RoomReward> one = ChooseRewards(1);
            return one.Count > 0 ? one[0] : RoomReward.Currency;
        }
    }
}
