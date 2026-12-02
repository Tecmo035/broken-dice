using System.Collections.Generic;
using System.Text;
using BrokenDice.Dungeons;
using BrokenDice.Enemies;
using BrokenDice.Rooms;
using UnityEditor;
using UnityEngine;

namespace BrokenDice.EditorTools
{
    /// <summary>
    /// RoomBuilder ekleri:
    /// - Savaşsız odalar (boş, NPC, tuzak, ödül) her diyar için kurulur ve diyar havuzlarına eklenir.
    /// - "Broken Dice/Boş Oda Oluştur": elle tasarım için kurallara uygun boş oda şablonu (Prefabs/Rooms/Handmade).
    /// - "Broken Dice/Oda Doğrula": seçili oda prefablarında ölçü, kapı ve doğma noktası kurallarını denetler.
    /// Kurallar (Harita Çizimleri belgesi): 1 kare = 1 birim, ölçüler çift sayı, giriş güney ortada,
    /// kapılar kuzeyde ve 4 kare geniş, doğma noktaları girişe en az 8 kare uzak.
    /// </summary>
    public static partial class RoomBuilder
    {
        private const string HandmadeDir = RoomPrefabDir + "/Handmade";
        /// <summary>Doğma noktalarının girişe en az uzaklığı (kare).</summary>
        private const float MinSpawnDistance = 8f;

        // ------------------------------------------------------------------ Sahte Peygamber (1-9)

        /// <summary>
        /// Sahte Peygamber prefabını kurar, Mahzen boss arenasının karşılaşmasını ona bağlar (eski elit dalgalar kalkar)
        /// ve Mahzen'in boss bölümünü parça vermez yapar. Odalara ve sahnelere dokunmaz.
        /// </summary>
        [MenuItem("Broken Dice/Geliştirici/Sahte Peygamber'i Kur", priority = 5)]
        public static void BuildFalseProphetMenu()
        {
            Material eye = DevArenaBuilder.GetOrCreateMaterial("GB_Vurgu", new Color(0.95f, 0.76f, 0.31f));
            GameObject prophet = EnemyBuilder.BuildFalseProphet(eye);
            EncounterDefinition enc = AssetDatabase.LoadAssetAtPath<EncounterDefinition>(EncounterDir + "/Encounter_Mahzen_Boss.asset");
            if (enc != null) EnsureProphetEncounter(enc, prophet);
            else Debug.LogWarning("[Broken Dice] Encounter_Mahzen_Boss bulunamadı; önce Test Zindanı Oluştur'u çalıştır.");

            RealmDefinition realm = AssetDatabase.LoadAssetAtPath<RealmDefinition>(RealmDir + "/Realm_Mahzen.asset");
            if (realm != null && realm.bossGivesShard)
            {
                realm.bossGivesShard = false;
                EditorUtility.SetDirty(realm);
            }
            AssetDatabase.SaveAssets();
            Debug.Log("[Broken Dice] Sahte Peygamber kuruldu: Boss_SahtePeygamber, Encounter_Mahzen_Boss güncellendi, Mahzen bossu parça vermiyor.");
        }

        /// <summary>Boss arenası karşılaşması tek dalga, tek Sahte Peygamber olur (başka girdi varsa değiştirilir).</summary>
        private static void EnsureProphetEncounter(EncounterDefinition enc, GameObject prophet)
        {
            bool ok = enc.waves != null && enc.waves.Length == 1 && enc.waves[0].entries != null && enc.waves[0].entries.Length == 1
                      && enc.waves[0].entries[0].enemyPrefab == prophet && enc.waves[0].entries[0].count == 1;
            if (ok) return;
            enc.waves = new[] { Wave(0f, 0, E(prophet, 1)) };
            enc.waves[0].delayBefore = 0.2f;
            EditorUtility.SetDirty(enc);
        }

        // ------------------------------------------------------------------ Savaşsız odalar

        [MenuItem("Broken Dice/Geliştirici/Savaşsız Odaları Oluştur", priority = 4)]
        public static void BuildNonCombatRoomsMenu()
        {
            BuildNonCombatRooms();
            AssetDatabase.SaveAssets();
            Debug.Log("[Broken Dice] Savaşsız odalar (boş, NPC, tuzak, ödül) kuruldu ve diyar havuzlarına eklendi. Oranlar: Resources/Dungeons/WorldCatalog.");
        }

        /// <summary>Her diyar için savaşsız oda prefablarını kurar ve diyarın boş havuzlarına ekler (doluysa korunur).</summary>
        private static void BuildNonCombatRooms()
        {
            EnsureFolder(RoomPrefabDir);
            BuildNonCombatFor(RealmDir + "/Realm_Mahzen.asset", "Mahzen", MatsFor(false));
            BuildNonCombatFor(RealmDir + "/Realm_CurukOrman.asset", "Orman", MatsFor(true));
        }

        private static Mats MatsFor(bool forest)
        {
            Mats m = new Mats
            {
                floor = DevArenaBuilder.GetOrCreateMaterial("GB_Zemin", new Color(0.62f, 0.62f, 0.64f)),
                wall = DevArenaBuilder.GetOrCreateMaterial("GB_Duvar", new Color(0.46f, 0.46f, 0.50f)),
                cover = DevArenaBuilder.GetOrCreateMaterial("GB_Siper", new Color(0.36f, 0.36f, 0.40f)),
                door = DevArenaBuilder.GetOrCreateMaterial("GB_Kapi", new Color(0.36f, 0.26f, 0.18f)),
                sign = DevArenaBuilder.GetOrCreateMaterial("GB_Isaret", Color.white, Color.white),
                trapPlate = DevArenaBuilder.GetOrCreateMaterial("GB_TuzakPlaka", new Color(0.3f, 0.28f, 0.27f)),
                spike = DevArenaBuilder.GetOrCreateMaterial("GB_Diken", new Color(0.78f, 0.76f, 0.72f)),
                barrel = DevArenaBuilder.GetOrCreateMaterial("GB_Fici", new Color(0.62f, 0.2f, 0.12f)),
            };
            if (forest)
            {
                m.floor = DevArenaBuilder.GetOrCreateMaterial("GB_Orman_Zemin", new Color(0.33f, 0.36f, 0.25f));
                m.wall = DevArenaBuilder.GetOrCreateMaterial("GB_Orman_Duvar", new Color(0.22f, 0.27f, 0.18f));
                m.cover = DevArenaBuilder.GetOrCreateMaterial("GB_Orman_Agac", new Color(0.3f, 0.24f, 0.18f));
            }
            return m;
        }

        private static void BuildNonCombatFor(string realmPath, string id, Mats m)
        {
            RealmDefinition realm = AssetDatabase.LoadAssetAtPath<RealmDefinition>(realmPath);
            if (realm == null)
            {
                Debug.LogWarning($"[Broken Dice] {realmPath} yok; önce Test Zindanı Oluştur. {id} savaşsız odaları atlandı.");
                return;
            }

            // Boş oda: sadece geçiş (birkaç sütun, sandık yok, kapılar hemen açılır)
            Room empty = BuildRoom($"Room_{id}_Bos", RoomKind.Empty, 18f, 16f, new[] { -5f, 5f }, null, m, Vector3.zero, new Vector3[0],
                g =>
                {
                    Box("Pillar_1", g, new Vector3(-4f, WallHeight / 2f, 1f), new Vector3(2f, WallHeight, 2f), m.cover);
                    Box("Pillar_2", g, new Vector3(4f, WallHeight / 2f, 1f), new Vector3(2f, WallHeight, 2f), m.cover);
                });

            // Ödül odası: küçük oda, ortada sandık
            Room treasure = BuildRoom($"Room_{id}_Odul", RoomKind.Treasure, 16f, 14f, new[] { -4f, 4f }, null, m, new Vector3(0f, 0f, 1f), new Vector3[0],
                g =>
                {
                    Box("Dais", g, new Vector3(0f, 0.1f, 1f), new Vector3(4f, 0.2f, 4f), m.cover);
                });

            // Tuzak odası: uzun koridor, dikenli plakalar sıra sıra (zamanlamalar kaydırılmış), fıçılar; sandık en sonda
            Room trap = BuildRoom($"Room_{id}_Tuzak", RoomKind.Trap, 20f, 28f, new[] { -5f, 5f }, null, m, new Vector3(0f, 0f, 10f), new Vector3[0],
                g =>
                {
                    float[] rows = { -6f, -1f, 4f };
                    for (int r = 0; r < rows.Length; r++)
                    {
                        // Her sırada bir geçit boşluğu, sıradan sıraya yer değiştirir
                        int gap = r % 2 == 0 ? 1 : -1;
                        for (int c = -2; c <= 2; c++)
                        {
                            if (c == gap) continue;
                            BuildSpikeTrap(g, new Vector3(c * 3f, 0f, rows[r]), (r * 0.7f + c * 0.25f) % 2f, m);
                        }
                    }
                    BuildBarrel(g, new Vector3(-7f, 0f, 7f), m);
                    BuildBarrel(g, new Vector3(7f, 0f, -3f), m);
                    Box("LowCover", g, new Vector3(0f, 0.5f, 7f), new Vector3(4f, 1f, 1f), m.cover);
                });

            // NPC odası: güvenli oda; karakter NpcPoint'te durur (NPC kilidi sonraki iş paketinde)
            Room npc = BuildRoom($"Room_{id}_Npc", RoomKind.Npc, 18f, 18f, new[] { 0f }, null, m, Vector3.zero, new Vector3[0],
                g =>
                {
                    Box("Rug", g, new Vector3(0f, 0.05f, 2f), new Vector3(6f, 0.1f, 4f), m.cover);
                });
            AddMarker(npc, "NpcPoint", new Vector3(0f, 0.05f, 4f));

            if (id == "Mahzen") EnsureMahzenRescues(realm);

            if (IsEmptyPool(realm.emptyRooms)) realm.emptyRooms = new[] { empty };
            if (IsEmptyPool(realm.treasureRooms)) realm.treasureRooms = new[] { treasure };
            if (IsEmptyPool(realm.trapRooms)) realm.trapRooms = new[] { trap };
            if (IsEmptyPool(realm.npcRooms)) realm.npcRooms = new[] { npc };
            EditorUtility.SetDirty(realm);
        }

        /// <summary>
        /// 1-3 Eğitmen ve 1-5 Tüccar kurtarma verisi ve ilk karşılaşma diyalogları (Data/Dialogues).
        /// Sadece yoksa oluşturulur; metinlerde yaptığın değişiklikler korunur.
        /// </summary>
        private static void EnsureMahzenRescues(RealmDefinition realm)
        {
            const string dir = Root + "/Data/Dialogues";
            EnsureFolder(dir);
            NpcDialogue trainer = EnsureDialogue(dir + "/Diyalog_Egitmen_Ilk.asset", "EĞİTMEN",
                "Bir ziyaretçi! Kapıyı ben kilitledim, kusura bakma. Sohbet etmeyeli 200 yıl oldu.");
            NpcDialogue merchant = EnsureDialogue(dir + "/Diyalog_Tuccar_Ilk.asset", "TÜCCAR",
                "Müşteri! Gerçek bir müşteri! Kapıyı ben kilitledim, hırsızlar yüzünden. Sen hırsız değilsin, değil mi?");

            if (realm.npcRescues != null && realm.npcRescues.Length > 0) return;
            realm.npcRescues = new[]
            {
                new NpcRescue
                {
                    dungeonIndex = 3, world = 1, npcId = "Trainer", displayName = "EĞİTMEN",
                    joinedMessage = "EĞİTMEN SIĞINAĞA KATILDI", dialogue = trainer,
                    bodyMaterial = DevArenaBuilder.GetOrCreateMaterial("GB_NPC_Egitmen", new Color(0.8f, 0.3f, 0.25f)),
                },
                new NpcRescue
                {
                    dungeonIndex = 5, world = 1, npcId = "Merchant", displayName = "TÜCCAR",
                    joinedMessage = "TÜCCAR SIĞINAĞA KATILDI", dialogue = merchant,
                    bodyMaterial = DevArenaBuilder.GetOrCreateMaterial("GB_NPC_Tuccar", new Color(0.55f, 0.35f, 0.75f)),
                },
            };
        }

        private static NpcDialogue EnsureDialogue(string path, string speaker, params string[] lines)
        {
            NpcDialogue d = AssetDatabase.LoadAssetAtPath<NpcDialogue>(path);
            if (d != null) return d;
            d = ScriptableObject.CreateInstance<NpcDialogue>();
            d.speakerName = speaker;
            d.lines = lines;
            AssetDatabase.CreateAsset(d, path);
            return d;
        }

        private static bool IsEmptyPool(Room[] pool) => pool == null || pool.Length == 0 || System.Array.Exists(pool, r => r == null);

        /// <summary>Oda prefabına boş bir işaret noktası ekler (ör. NPC'nin duracağı yer).</summary>
        private static void AddMarker(Room room, string name, Vector3 localPosition)
        {
            string path = AssetDatabase.GetAssetPath(room);
            GameObject root = PrefabUtility.LoadPrefabContents(path);
            Transform marker = root.transform.Find(name);
            if (marker == null)
            {
                marker = new GameObject(name).transform;
                marker.SetParent(root.transform, false);
            }
            marker.localPosition = localPosition;
            marker.localRotation = Quaternion.Euler(0f, 180f, 0f); // Girişe (güneye) baksın
            PrefabUtility.SaveAsPrefabAsset(root, path);
            PrefabUtility.UnloadPrefabContents(root);
        }

        // ------------------------------------------------------------------ Elle oda şablonu

        /// <summary>
        /// Elle tasarım için boş oda şablonu: 24x20 kare, giriş güney ortada, kuzeyde 4 kare genişliğinde iki kapı,
        /// doğma noktaları girişten en az 8 kare uzakta, sandık yeri ortada. Prefabs/Rooms/Handmade altına yeni isimle kaydedilir.
        /// Sonra: geometriyi düzenle, WaveSpawner > Encounter'ı ayarla ve diyarın "Handmade Rooms" listesine ekle.
        /// </summary>
        [MenuItem("Broken Dice/Boş Oda Oluştur", priority = 50)]
        public static void CreateEmptyRoomTemplate()
        {
            EnsureFolder(HandmadeDir);
            int n = 1;
            while (AssetDatabase.LoadAssetAtPath<GameObject>($"{HandmadeDir}/Oda_Elle_{n:00}.prefab") != null) n++;
            string name = $"Oda_Elle_{n:00}";

            // BuildRoom ölçüleri RoomScale ile büyütür; şablon tam 24x20 olsun diye ölçek geri alınır
            float s = RoomScale;
            const float width = 24f, depth = 20f;
            Vector3[] spawns =
            {
                new Vector3(-8f, 0f, 6f), new Vector3(8f, 0f, 6f), new Vector3(-4f, 0f, 7f), new Vector3(4f, 0f, 7f),
                new Vector3(0f, 0f, 3f), new Vector3(-9f, 0f, 1f), new Vector3(9f, 0f, 1f),
            };
            for (int i = 0; i < spawns.Length; i++) spawns[i] /= s;

            EncounterDefinition encounter = AssetDatabase.LoadAssetAtPath<EncounterDefinition>(EncounterDir + "/Encounter_Mahzen_A.asset");
            Room room = BuildRoom("Handmade/" + name, RoomKind.Normal, width / s, depth / s, new[] { -6f / s, 6f / s }, encounter, MatsFor(false),
                Vector3.zero, spawns, g => { });

            Selection.activeObject = room.gameObject;
            EditorGUIUtility.PingObject(room.gameObject);
            Debug.Log($"[Broken Dice] Boş oda şablonu oluşturuldu: {HandmadeDir}/{name}.prefab (24x20 kare). " +
                      "Düzenledikten sonra Broken Dice > Oda Doğrula ile kontrol et ve diyarın Handmade Rooms listesine ekle.", room);
        }

        // ------------------------------------------------------------------ Oda doğrulama

        [MenuItem("Broken Dice/Oda Doğrula", priority = 51)]
        public static void ValidateSelectedRooms()
        {
            List<Room> rooms = new List<Room>();
            foreach (Object o in Selection.objects)
            {
                if (o is GameObject go && go.GetComponent<Room>() != null) rooms.Add(go.GetComponent<Room>());
            }
            if (rooms.Count == 0)
            {
                Debug.LogWarning("[Broken Dice] Oda Doğrula: Project penceresinde bir ya da daha fazla oda prefabı (Room bileşenli) seç.");
                return;
            }
            foreach (Room r in rooms) ValidateRoom(r);
        }

        [MenuItem("Broken Dice/Oda Doğrula", true)]
        private static bool ValidateSelectedRoomsEnabled() => Selection.activeGameObject != null;

        /// <summary>Tek bir odayı denetler; sorunları ve sonucu Console'a yazar. Sorun yoksa true.</summary>
        public static bool ValidateRoom(Room room)
        {
            List<string> issues = new List<string>();
            Transform root = room.transform;

            // 1) Zemin ölçüleri çift sayı ve tam kare
            Transform floor = root.Find("Geometry/Floor");
            float halfD = 0f;
            if (floor == null)
            {
                issues.Add("Geometry/Floor bulunamadı (zemin ölçüsü denetlenemedi).");
            }
            else
            {
                Vector3 size = Vector3.Scale(floor.localScale, Vector3.one);
                halfD = size.z / 2f;
                if (!IsEvenInteger(size.x)) issues.Add($"Zemin genişliği çift tam sayı değil: {size.x:0.##}");
                if (!IsEvenInteger(size.z)) issues.Add($"Zemin derinliği çift tam sayı değil: {size.z:0.##}");
            }

            // 2) Giriş güney ortada
            Transform entry = room.EntryPoint;
            if (entry == null || entry == root) issues.Add("Giriş noktası (EntryPoint) atanmamış.");
            else
            {
                Vector3 e = root.InverseTransformPoint(entry.position);
                if (Mathf.Abs(e.x) > 1f) issues.Add($"Giriş güney ortada değil (x = {e.x:0.##}).");
                if (floor != null && e.z > -halfD + 4f) issues.Add($"Giriş güney kenarına yakın değil (z = {e.z:0.##}, kenar {-halfD:0.##}).");
            }

            // 3) Kapılar kuzeyde ve 4 kare
            RoomExit[] exits = room.Exits;
            if (exits == null || exits.Length == 0) issues.Add("Çıkış kapısı yok.");
            else
            {
                foreach (RoomExit exit in exits)
                {
                    if (exit == null) { issues.Add("Kapı listesinde boş eleman var."); continue; }
                    Vector3 p = root.InverseTransformPoint(exit.transform.position);
                    if (floor != null && Mathf.Abs(p.z - halfD) > 0.6f) issues.Add($"{exit.name} kuzey duvarında değil (z = {p.z:0.##}, kuzey {halfD:0.##}).");
                    Transform blocker = exit.transform.Find("Blocker");
                    float w = blocker != null ? Mathf.Abs(blocker.localScale.x) : -1f;
                    if (blocker == null) issues.Add($"{exit.name}: Blocker yok (kapı genişliği denetlenemedi).");
                    else if (Mathf.Abs(w - GapWidth) > 0.01f) issues.Add($"{exit.name} {GapWidth:0} kare değil ({w:0.##}).");
                }
            }

            // 4) Doğma noktaları girişe en az 8 kare uzak (savaş odalarında)
            WaveSpawner waves = root.GetComponentInChildren<WaveSpawner>(true);
            if (RoomKindUtility.IsCombat(room.Kind))
            {
                if (waves == null || waves.transform.childCount == 0) issues.Add("Savaş odasında doğma noktası yok (Waves altına SpawnPoint ekle).");
                else if (entry != null)
                {
                    foreach (Transform sp in waves.transform)
                    {
                        Vector3 a = sp.position, b = entry.position;
                        a.y = b.y = 0f;
                        float d = Vector3.Distance(a, b);
                        if (d < MinSpawnDistance) issues.Add($"{sp.name} girişe çok yakın: {d:0.#} kare (en az {MinSpawnDistance:0}).");
                    }
                }
            }

            if (issues.Count == 0)
            {
                Debug.Log($"[Broken Dice] Oda Doğrula · {room.name}: kurallara uygun ✓", room);
                return true;
            }
            StringBuilder sb = new StringBuilder($"[Broken Dice] Oda Doğrula · {room.name}: {issues.Count} sorun\n");
            foreach (string i in issues) sb.AppendLine("  • " + i);
            Debug.LogWarning(sb.ToString(), room);
            return false;
        }

        private static bool IsEvenInteger(float v) => Mathf.Abs(v - Mathf.Round(v)) < 0.01f && Mathf.RoundToInt(v) % 2 == 0;
    }
}
