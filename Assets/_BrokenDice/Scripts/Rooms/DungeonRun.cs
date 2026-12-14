using System.Collections;
using System.Collections.Generic;
using BrokenDice.CameraSystem;
using BrokenDice.Cinematics;
using BrokenDice.Combat;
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
        [SerializeField, Tooltip("Sahte Peygamber geri çekilince kaçış sekansı oynasın mı? (Kapalıysa bölüm doğrudan biter.)")] private bool escapeAfterProphet = true;

        public static DungeonRun Current { get; private set; }

        public DungeonDefinition Dungeon { get; private set; }
        /// <summary>Şu ana kadar girilen oda sayısı (1'den başlar).</summary>
        public int RoomNumber { get; private set; }
        /// <summary>Bu koşunun toplam oda sayısı (son oda dahil).</summary>
        public int TotalRooms { get; private set; }
        public Room CurrentRoom { get; private set; }

        /// <summary>Seçilmiş oda: prefab ve aynalanmış mı (elle odaların ikinci varyantı).</summary>
        private struct RoomPick
        {
            public Room room;
            public bool mirrored;
            public RoomPick(Room room, bool mirrored = false) { this.room = room; this.mirrored = mirrored; }
        }

        private Room finalRoom;
        private readonly List<Room> usedRooms = new List<Room>();
        // Bu koşuda gelmiş elle oda varyantları (prefab + aynalı): bir bölümde aynı oda tekrar gelmez
        private readonly HashSet<(Room, bool)> usedHandmade = new HashSet<(Room, bool)>();
        // Açılan her kapının götüreceği oda (savaşsız odalar kapı açılırken belirlenir ki işaret doğru görünsün)
        private readonly Dictionary<RoomExit, RoomPick> exitTargets = new Dictionary<RoomExit, RoomPick>();
        private int nonCombatRooms;

        // NPC kurtarma (1-3 Eğitmen, 1-5 Tüccar): bölümün rastgele bir ara odası kilitli güvenli oda olur
        private NpcRescue activeRescue;
        private int rescueRoomNumber = -1;
        private bool rescueTalked;
        private bool transitioning;
        private bool escapePending;     // Peygamber geri çekildi: arena temizlenince kaçış sekansı başlar

        private void Awake()
        {
            Current = this;
        }

        private void OnEnable()
        {
            FalseProphetBoss.Retreated += OnProphetRetreated;
        }

        private void OnDisable()
        {
            FalseProphetBoss.Retreated -= OnProphetRetreated;
        }

        private void OnProphetRetreated(FalseProphetBoss boss)
        {
            if (escapeAfterProphet && CurrentRoom != null && CurrentRoom.Kind == RoomKind.Boss) escapePending = true;
        }

        /// <summary>
        /// 1-9: Peygamber geri çekildi. Zar Ustası belirir, bir duvarı zarla patlatır, kaçış sekansı oynar;
        /// sekansın sonunda (Zar Ustası 3. zarı fırlatınca) bölüm biter ve hikâye zarı verilir.
        /// </summary>
        private IEnumerator EscapeFlow()
        {
            PlayerRoot player = PlayerRoot.Instance;
            if (player == null) yield break;
            transitioning = true;
            player.Input.Locked = true;
            yield return new WaitForSeconds(1f);

            // Zar Ustası (duvara zincirli esir; yoksa gri kutu olarak belirir) kurtulur ve duvarı patlatır: sinematik
            Vector3 forward = IsometricCameraRig.Main != null ? Vector3.ProjectOnPlane(IsometricCameraRig.Main.transform.forward, Vector3.up).normalized : Vector3.forward;
            Vector3 side = Vector3.Cross(Vector3.up, forward);
            Vector3 besidePlayer = player.transform.position + side * 2.5f + Vector3.up * 1.2f;
            Vector3 wall = player.transform.position + forward * 8f;

            Transform master = FalseProphetBoss.CaptiveMaster;
            if (master == null)
            {
                GameObject go = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                go.name = "ZarUstasi_Kurtarici";
                Destroy(go.GetComponent<Collider>());
                go.transform.position = besidePlayer + side * 1.5f;
                go.transform.localScale = new Vector3(0.9f, 1.2f, 0.9f);
                go.GetComponent<Renderer>().material.color = new Color(0.78f, 0.75f, 0.68f);
                master = go.transform;
            }
            // Zincirler kırılır
            for (int i = master.childCount - 1; i >= 0; i--) Destroy(master.GetChild(i).gameObject);
            RingPulse.Spawn(master.position, 1.6f, new Color(1f, 0.78f, 0.25f, 0.9f), 0.4f, 0.2f);

            Transform m = master;
            bool cinematicDone = false;
            CinematicCast cast = new CinematicCast(player.transform)
                .Actor("Ek1", master)
                .Anchor("OyuncuYani", besidePlayer)
                .Anchor(CinematicPlayer.AnchorTarget, wall)
                .On("BURADAN", () => DamageNumbers.Show(m.position + Vector3.up * 2f, "BURADAN! DUVARI AÇIYORUM!", UITextKey.EliteLabel, 1.3f, 30f))
                .On("ZAR_AT", () => StartCoroutine(ThrowRescueDie(m.position + Vector3.up * 0.4f, wall + Vector3.up * 1.2f)))
                .On("PATLAMA", () => BlastWall(wall));
            CinematicPlayer.Play(CinematicIds.UstaDuvarPatlatir, cast, () => cinematicDone = true);
            while (!cinematicDone) yield return null;
            yield return new WaitForSeconds(0.4f);
            if (master != null) Destroy(master.gameObject);

            player.Input.Locked = false;
            bool done = false;
            EscapeSequence.Play(player, () => done = true);
            while (!done && EscapeSequence.IsRunning) yield return null;
            if (!done) yield break; // oyuncu öldü: ölüm ekranı devralır

            transitioning = false;
            StartCoroutine(FinishDungeon());
        }

        /// <summary>Zar Ustası'nın zarı duvara uçar (sinematikte gerçek zamanla).</summary>
        private IEnumerator ThrowRescueDie(Vector3 from, Vector3 to)
        {
            GameObject die = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Destroy(die.GetComponent<Collider>());
            die.transform.localScale = Vector3.one * 0.4f;
            float t = 0f;
            while (t < 0.5f && die != null)
            {
                die.transform.position = Vector3.Lerp(from, to, t / 0.5f) + Vector3.up * Mathf.Sin(t / 0.5f * Mathf.PI) * 1.5f;
                die.transform.Rotate(Vector3.one, 900f * CinematicPlayer.DeltaTime);
                t += CinematicPlayer.DeltaTime;
                yield return null;
            }
            if (die != null) Destroy(die);
        }

        /// <summary>Duvar patlar: halka, sarsıntı, parlama, titreşim, yazı.</summary>
        private static void BlastWall(Vector3 wall)
        {
            RingPulse.Spawn(wall, 4f, CombatUtility.ExplosionColor, 0.6f, 0.35f);
            RingPulse.Spawn(wall, 2.2f, new Color(0.55f, 0.55f, 0.58f, 0.85f), 0.5f, 0.4f);
            if (IsometricCameraRig.Main != null) IsometricCameraRig.Main.Shake(0.7f, 0.45f);
            if (BrokenDice.VFX.ScreenFlashOverlay.Instance != null) BrokenDice.VFX.ScreenFlashOverlay.Instance.Flash(new Color(1f, 0.8f, 0.5f), 0.4f, 0.2f, 1f);
            Haptics.Play(0.8f, 0.9f, 0.35f);
            DamageNumbers.Show(wall + Vector3.up * 2.5f, "YOL AÇILDI", UITextKey.Title, 1f, 30f);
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

            PlanRescue(realm);

            string finalLabel = Dungeon.isBossDungeon ? "boss arenası"
                : isMiniBoss ? "mini boss arenası"
                : "elit oda";
            Debug.Log($"[Broken Dice] {Dungeon.displayName}: {TotalRooms} oda ({TotalRooms - 1} normal + {finalLabel})");
        }

        /// <summary>
        /// Bu bölümde bulunacak, henüz bulunmamış bir NPC varsa güvenli odanın sırasını seçer (ilk ve son oda olamaz).
        /// NPC zaten bulunmuşsa bölüm normal oynanır.
        /// </summary>
        private void PlanRescue(RealmDefinition realm)
        {
            activeRescue = null;
            rescueRoomNumber = -1;
            rescueTalked = false;
            if (realm == null || realm.npcRescues == null || Dungeon.isBossDungeon || TotalRooms < 3) return;
            if (realm.npcRooms == null || System.Array.TrueForAll(realm.npcRooms, r => r == null)) return;

            WorldCatalog catalog = WorldCatalog.Instance;
            int perWorld = catalog != null ? Mathf.Max(1, catalog.dungeonsPerWorld) : 9;
            int index = WorldGenerator.IndexInWorld(Dungeon.number, perWorld);
            int world = WorldGenerator.WorldOf(Dungeon.number, perWorld);
            foreach (NpcRescue rescue in realm.npcRescues)
            {
                if (rescue == null || rescue.dungeonIndex != index || (rescue.world > 0 && rescue.world != world)) continue;
                if (GameProgress.FoundNpcs.Contains(rescue.npcId)) continue;
                activeRescue = rescue;
                rescueRoomNumber = Random.Range(2, TotalRooms); // 2 .. son odadan bir önceki
                Debug.Log($"[Broken Dice] {Dungeon.displayName}: {rescue.displayName} {rescueRoomNumber}. odada (kilitli güvenli oda).");
                return;
            }
        }

        /// <summary>Kurtarma odasındaki NPC ile konuşma bitti: NPC kaydedilir, bildirim çıkar, kapılar açılır.</summary>
        public void CompleteRescue()
        {
            if (activeRescue == null || rescueTalked) return;
            rescueTalked = true;
            // Geliştirici koşusunda da yazılır (test kolaylığı); F1 > BÖLÜM > NPC kilitlerini sıfırla ile geri alınır
            if (GameProgress.MarkNpcFound(activeRescue.npcId)) SaveSystem.Save();
            NewDieBanner.Show(activeRescue.joinedMessage);
            BrokenDice.Audio.SoundManager.Play(BrokenDice.Audio.SoundId.NpcKatildi);
            if (CurrentRoom != null) OpenExits(CurrentRoom);
        }

        private bool InRescueRoom => activeRescue != null && RoomNumber == rescueRoomNumber;

        /// <summary>Kurtarma odasına NPC'yi koyar (odanın NpcPoint'i, yoksa ortası).</summary>
        private void SpawnRescueNpc(Room room)
        {
            Transform point = room.transform.Find("NpcPoint");
            Vector3 pos = point != null ? point.position : room.transform.position;
            GameObject npc = new GameObject("RescueNpc_" + activeRescue.npcId);
            npc.transform.SetParent(room.transform, true);
            npc.transform.SetPositionAndRotation(pos, point != null ? point.rotation : Quaternion.Euler(0f, 180f, 0f));
            npc.AddComponent<RescueNpc>().Setup(activeRescue, this);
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

        /// <summary>Oda temizlenince: +1 zar (maksimumdaysa biraz Kırıntı). Savaşsız odalar zar vermez.</summary>
        public void OnRoomCleared(Room room)
        {
            PlayerRoot player = PlayerRoot.Instance;
            RoomAssets assets = RoomAssets.Instance;
            if (player == null) return;
            if (room != null && !RoomKindUtility.IsCombat(room.Kind)) return;

            // 1-9: Peygamber geri çekildiyse arena ödülü yerine kaçış sekansı başlar (bölüm sekansın sonunda biter)
            if (escapePending && room != null && room.Kind == RoomKind.Boss)
            {
                escapePending = false;
                StartCoroutine(EscapeFlow());
                return;
            }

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

            // Kurtarma odası: NPC ile konuşulana kadar kapı kilitli kalır
            if (InRescueRoom && room == CurrentRoom && !rescueTalked) return;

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

            // Sıradaki oda kurtarma odasıysa bütün kapılar oraya gider (ödül yok)
            if (activeRescue != null && RoomNumber + 1 == rescueRoomNumber)
            {
                exitTargets.Clear();
                Room safe = PickFromPool(Dungeon.realm.npcRooms);
                foreach (RoomExit e in exits)
                {
                    if (e == null) continue;
                    exitTargets[e] = new RoomPick(safe);
                    e.Open(ExitKind.Normal, RoomReward.None, OnExitPassed);
                }
                return;
            }

            List<RoomReward> rewards = ChooseRewards(Mathf.Min(2, exits.Length));
            exitTargets.Clear();
            bool nonCombatChosen = false;
            for (int i = 0; i < exits.Length; i++)
            {
                if (i >= rewards.Count || exits[i] == null) continue;
                // Kapının ardındaki oda şimdi seçilir: savaşsız odaya giden kapıda ödül yoksa işaret gri yanar
                RoomPick target = nonCombatChosen ? PickNormalRoom() : PickNextRoom();
                if (target.room != null && !RoomKindUtility.IsCombat(target.room.Kind)) nonCombatChosen = true;
                RoomReward reward = target.room != null && !RoomKindUtility.GivesReward(target.room.Kind) ? RoomReward.None : rewards[i];
                exitTargets[exits[i]] = target;
                exits[i].Open(ExitKind.Normal, reward, OnExitPassed);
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
            RoomPick next;
            if (toFinal && finalRoom != null) next = new RoomPick(finalRoom);
            else if (!exitTargets.TryGetValue(exit, out next) || next.room == null) next = PickNormalRoom();
            if (next.room != null && !RoomKindUtility.IsCombat(next.room.Kind)) nonCombatRooms++;
            exitTargets.Clear();
            StartCoroutine(LoadRoom(next, exit.Reward, true));
        }

        // ---------------------------------------------------------------- Geçiş

        private IEnumerator LoadRoom(Room prefab, RoomReward reward, bool fade) => LoadRoom(new RoomPick(prefab), reward, fade);

        private IEnumerator LoadRoom(RoomPick pick, RoomReward reward, bool fade)
        {
            Room prefab = pick.room;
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
            // Aynalı varyant: NavMesh pişmeden (Start'tan önce) bütün parçalar X ekseninde yansıtılır
            if (pick.mirrored) MirrorX(CurrentRoom.transform);
            usedRooms.Add(prefab);
            RoomNumber++;
            if (InRescueRoom) SpawnRescueNpc(CurrentRoom);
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
                bool givesShard = Dungeon.isBossDungeon && (Dungeon.realm == null || Dungeon.realm.bossGivesShard);
                grantedFirstDie = GameProgress.CompleteDungeon(Dungeon.number, givesShard, realmIndex, devRun);
            }

            if (grantedFirstDie)
            {
                // Kalıcı hikâye zarı (1-1 ya da 1-9) gerçekten verildiyse ekranda "YENİ ZAR" vurgusunu göster
                yield return new WaitForSeconds(newDieBannerDelay);
                float bannerDuration = NewDieBanner.Show();
                yield return new WaitForSeconds(bannerDuration);
            }

            if (Dungeon.isBossDungeon && !devRun && (Dungeon.realm == null || Dungeon.realm.bossGivesShard))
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

        /// <summary>
        /// Sıradaki ara odayı seçer: düşük ihtimalle savaşsız oda (boş, NPC, tuzak, ödül), değilse savaş odası.
        /// Oranlar WorldCatalog'dan; boss bölümünde, ilk odalarda ve son odadan hemen önce savaşsız oda gelmez.
        /// </summary>
        private RoomPick PickNextRoom()
        {
            WorldCatalog c = WorldCatalog.Instance;
            RealmDefinition realm = Dungeon.realm;
            int nextNumber = RoomNumber + 1;
            bool allowed = c != null && realm != null && !Dungeon.isBossDungeon
                           && nextNumber > c.nonCombatMinRoomIndex
                           && nextNumber < TotalRooms
                           && nonCombatRooms < c.maxNonCombatRoomsPerDungeon;
            if (allowed)
            {
                float roll = Random.value;
                RoomKind[] kinds = { RoomKind.Empty, RoomKind.Trap, RoomKind.Treasure, RoomKind.Npc };
                float[] chances = { c.emptyRoomChance, c.trapRoomChance, c.treasureRoomChance, c.npcRoomChance };
                for (int i = 0; i < kinds.Length; i++)
                {
                    if (roll < chances[i])
                    {
                        Room r = PickFromPool(realm.PoolFor(kinds[i]));
                        if (r != null) return new RoomPick(r);
                        break;
                    }
                    roll -= chances[i];
                }
            }
            return PickNormalRoom();
        }

        /// <summary>Havuzdan bu koşuda gelmemiş bir oda (hepsi geldiyse herhangi biri). Boşsa null.</summary>
        private Room PickFromPool(Room[] pool)
        {
            if (pool == null || pool.Length == 0) return null;
            List<Room> fresh = new List<Room>();
            List<Room> any = new List<Room>();
            foreach (Room r in pool)
            {
                if (r == null) continue;
                any.Add(r);
                if (!usedRooms.Contains(r)) fresh.Add(r);
            }
            List<Room> list = fresh.Count > 0 ? fresh : any;
            return list.Count > 0 ? list[Random.Range(0, list.Count)] : null;
        }

        /// <summary>
        /// Savaş odası seçer: önce bu koşuda gelmemiş elle yapılmış odalar (aynalı varyantlarıyla),
        /// sonra üretilmiş havuzdan hiç gelmemişler; hepsi geldiyse arka arkaya aynısı gelmesin.
        /// </summary>
        private RoomPick PickNormalRoom()
        {
            RealmDefinition realm = Dungeon.realm;
            if (realm.handmadeRooms != null && realm.handmadeRooms.Length > 0)
            {
                List<(Room, bool)> handmade = new List<(Room, bool)>();
                foreach (Room r in realm.handmadeRooms)
                {
                    if (r == null) continue;
                    if (!usedHandmade.Contains((r, false))) handmade.Add((r, false));
                    if (realm.mirrorHandmadeRooms && !usedHandmade.Contains((r, true))) handmade.Add((r, true));
                }
                if (handmade.Count > 0)
                {
                    (Room room, bool mirrored) chosen = handmade[Random.Range(0, handmade.Count)];
                    usedHandmade.Add(chosen);
                    return new RoomPick(chosen.room, chosen.mirrored);
                }
            }
            return new RoomPick(PickGeneratedRoom());
        }

        /// <summary>Üretilmiş havuzdan oda: önce bu koşuda hiç gelmemiş odalar, hepsi geldiyse arka arkaya aynısı gelmesin.</summary>
        private Room PickGeneratedRoom()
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

        /// <summary>
        /// Odayı X ekseninde aynalar (elle odaların ikinci varyantı). Negatif ölçek yerine her parçanın yerel konumu ve
        /// dönüşü yansıtılır: çarpıştırıcılar negatif ölçek uyarısı vermez, NavMesh doğru pişer.
        /// </summary>
        private static void MirrorX(Transform root)
        {
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
            {
                if (t == root) continue;
                Vector3 p = t.localPosition;
                t.localPosition = new Vector3(-p.x, p.y, p.z);
                Quaternion q = t.localRotation;
                t.localRotation = new Quaternion(q.x, -q.y, -q.z, q.w);
            }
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
