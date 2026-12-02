using System.Collections.Generic;
using BrokenDice.Core;
using BrokenDice.Dungeons;
using BrokenDice.Enemies;
using BrokenDice.Rooms;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace BrokenDice.EditorTools
{
    /// <summary>
    /// Oda sistemi için test zindanını kurar: 3 normal oda + 1 elit oda, sandık prefabı, oda karşılaşmaları.
    /// Menü: Broken Dice > Geliştirici > Test Zindanı Oluştur
    ///
    /// Yeni oda yapmak için: Prefabs/Rooms altındaki bir odayı kopyala (Ctrl+D), geometrisini değiştir,
    /// Room bileşenindeki karşılaşma dosyasını (WaveSpawner > Encounter) ayarla ve DungeonRun'ın havuzuna ekle.
    /// Not: Bu menü oda prefablarını yeniden oluşturur; elle düzenlediğin odalara farklı isim ver.
    /// </summary>
    public static partial class RoomBuilder
    {
        private const string Root = "Assets/_BrokenDice";
        private const string RoomPrefabDir = Root + "/Prefabs/Rooms";
        private const string EncounterDir = Root + "/Data/Encounters";
        private const string RoomAssetsPath = Root + "/Resources/Rooms/RoomAssets.asset";
        private const string ScenePath = Root + "/Scenes/Dev/TestDungeon.unity";
        private const string RealmDir = Root + "/Data/Realms";
        private const string DungeonDir = Root + "/Data/Dungeons";

        private const float WallHeight = 3f;
        /// <summary>Görünmeyen Güney/Batı duvarlarının yerine zemine konan kenar şeridinin yüksekliği ve genişliği.</summary>
        private const float EdgeStripHeight = 0.1f;
        private const float EdgeStripWidth = 0.3f;
        private const int RandomRoomCount = 8;
        private const float GapWidth = 4f; // Çift sayı: kapı kenarları ızgara çizgisine denk gelir
        /// <summary>Bütün odaların büyüklük çarpanı (saldırı alanları büyüdüğü için odalar da büyüdü).</summary>
        private const float RoomScale = 1.3f;

        private struct Mats { public Material floor, wall, cover, door, sign, trapPlate, spike, barrel; }

        [MenuItem("Broken Dice/Geliştirici/Test Zindanı Oluştur", priority = 1)]
        public static void BuildTestDungeon()
        {
            if (!UIBuilder.CheckTextMeshPro()) return;
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            DevArenaBuilder.CoreAssets core = DevArenaBuilder.BuildCoreAssets();
            EncounterDefinition testEncounter = EnemyBuilder.BuildTestEncounter(core.enemies);

            EnsureFolder(RoomPrefabDir);
            EnsureFolder(EncounterDir);
            EnsureFolder(Root + "/Resources/Rooms");

            Mats m = new Mats
            {
                floor = core.floor,
                wall = core.wall,
                cover = core.cover,
                door = DevArenaBuilder.GetOrCreateMaterial("GB_Kapi", new Color(0.36f, 0.26f, 0.18f)),
                sign = DevArenaBuilder.GetOrCreateMaterial("GB_Isaret", Color.white, Color.white),
                trapPlate = DevArenaBuilder.GetOrCreateMaterial("GB_TuzakPlaka", new Color(0.3f, 0.28f, 0.27f)),
                spike = DevArenaBuilder.GetOrCreateMaterial("GB_Diken", new Color(0.78f, 0.76f, 0.72f)),
                barrel = DevArenaBuilder.GetOrCreateMaterial("GB_Fici", new Color(0.62f, 0.2f, 0.12f)),
            };

            BuildRoomAssets();

            // Oda karşılaşmaları (sadece yoksa oluşturulur; denge ayarların korunur)
            GameObject guard = core.enemies[0], prisoner = core.enemies[1], corpse = core.enemies[2];
            GameObject shielded = core.enemies[3], rat = core.enemies[4];
            EliteAffix[] pool = testEncounter.elitePool;

            EncounterDefinition encA = Encounter("Encounter_Mahzen_A", pool,
                Wave(0.15f, 1, E(guard, 3)),
                Wave(0.2f, 0, E(guard, 2), E(prisoner, 1)));
            EncounterDefinition encB = Encounter("Encounter_Mahzen_B", pool,
                Wave(0.15f, 1, E(prisoner, 2), E(guard, 1)),
                Wave(0.25f, 0, E(guard, 2), E(corpse, 2)));
            EncounterDefinition encC = Encounter("Encounter_Mahzen_C", pool,
                Wave(0.15f, 1, E(corpse, 2), E(guard, 2)),
                Wave(0.25f, 0, E(prisoner, 2), E(guard, 2)));
            // Yeni düşmanlarla karşılaşmalar: fare sürüsü + kalkanlı, kalkanlı + atıcı
            EncounterDefinition encD = Encounter("Encounter_Mahzen_D_FareSurusu", pool,
                Wave(0.1f, 2, E(rat, 5), E(guard, 1)),
                Wave(0.2f, 0, E(rat, 4), E(shielded, 1)));
            EncounterDefinition encE = Encounter("Encounter_Mahzen_E_Kalkan", pool,
                Wave(0.15f, 1, E(shielded, 2), E(prisoner, 1)),
                Wave(0.25f, 0, E(shielded, 1), E(prisoner, 1), E(rat, 3)));
            EncounterDefinition encF = Encounter("Encounter_Mahzen_F_Karisik", pool,
                Wave(0.15f, 2, E(guard, 2), E(rat, 3)),
                Wave(0.25f, 0, E(shielded, 1), E(prisoner, 1), E(corpse, 1)));
            EncounterDefinition encElite = Encounter("Encounter_Mahzen_Elit", pool,
                Wave(0.5f, 1, E(guard, 3), E(prisoner, 1)),
                Wave(0.5f, 1, E(corpse, 2), E(prisoner, 2)),
                Wave(0.7f, 0, E(guard, 3), E(prisoner, 2)));
            // GEÇİCİ: Sahte Peygamber gelene kadar boss arenasında zor bir elit karşılaşma var (3 dalga, Mahzen düşmanları).
            // Elit oranları düşük tutuldu: oyuncu tek D4 zarla başlıyor. Arena temizlenince zindan normal biter.
            EncounterDefinition.Wave[] tempBossWaves =
            {
                Wave(0.4f, 1, E(guard, 3), E(shielded, 2), E(prisoner, 1)),
                Wave(0.25f, 1, E(rat, 5), E(corpse, 3), E(prisoner, 2)),
                Wave(0.5f, 0, E(shielded, 2), E(guard, 3), E(prisoner, 2), E(corpse, 2)),
            };
            EncounterDefinition encBoss = Encounter("Encounter_Mahzen_Boss", pool, tempBossWaves);
            // GEÇİCİ: Sahte Peygamber gelene kadar — dosyada eski boss dalgası (boş ya da boss girdili) kaldıysa yenilenir
            if (HasMissingOrBossEntry(encBoss))
            {
                encBoss.waves = tempBossWaves;
                EditorUtility.SetDirty(encBoss);
            }

            // 1-8 mini boss: Zar Ustası (yardımcı düşman yok, tek dalga)
            GameObject diceMaster = EnemyBuilder.BuildDiceMaster(core.accent);
            EncounterDefinition encDiceMaster = Encounter("Encounter_Mahzen_ZarUstasi", pool,
                Wave(0f, 0, E(diceMaster, 1)));
            if (encDiceMaster.waves == null || encDiceMaster.waves.Length == 0 || encDiceMaster.waves[0].entries == null
                || encDiceMaster.waves[0].entries.Length == 0 || encDiceMaster.waves[0].entries[0].enemyPrefab == null)
            {
                encDiceMaster.waves = new[] { Wave(0f, 0, E(diceMaster, 1)) };
                EditorUtility.SetDirty(encDiceMaster);
            }
            AssetDatabase.SaveAssets();

            // Oda prefabları
            Room roomA = BuildRoom("Room_Mahzen_A", RoomKind.Normal, 24f, 20f, new[] { -6f, 6f }, encA, m, new Vector3(0f, 0f, 1f),
                new[] { V(-9, 6), V(9, 6), V(-9, -2), V(9, -2), V(0, 7), V(-4, 7), V(4, 7) },
                g =>
                {
                    Box("Pillar_1", g, new Vector3(-5f, WallHeight / 2f, 2f), new Vector3(2f, WallHeight, 2f), m.cover);
                    Box("Pillar_2", g, new Vector3(5f, WallHeight / 2f, 2f), new Vector3(2f, WallHeight, 2f), m.cover);
                    Box("LowCover", g, new Vector3(0f, 0.5f, -3f), new Vector3(4f, 1f, 1f), m.cover);
                });

            Room roomB = BuildRoom("Room_Mahzen_B", RoomKind.Normal, 28f, 22f, new[] { -7f, 7f }, encB, m, new Vector3(0f, 0f, -3f),
                new[] { V(-11, 8), V(11, 8), V(-11, 0), V(11, 0), V(0, 8), V(-6, -6), V(6, -6) },
                g =>
                {
                    Box("CenterBlock", g, new Vector3(0f, WallHeight / 2f, 2.5f), new Vector3(4f, WallHeight, 4f), m.cover);
                    Box("LowCover_L", g, new Vector3(-8f, 0.5f, -2f), new Vector3(1f, 1f, 4f), m.cover);
                    Box("LowCover_R", g, new Vector3(8f, 0.5f, -2f), new Vector3(1f, 1f, 4f), m.cover);
                });

            Room roomC = BuildRoom("Room_Mahzen_C", RoomKind.Normal, 22f, 22f, new[] { -5f, 5f }, encC, m, new Vector3(0f, 0f, 2f),
                new[] { V(-8, 8), V(8, 8), V(-8, 0), V(8, 0), V(0, 8), V(-8, -5), V(8, -5) },
                g =>
                {
                    Box("Pillar_1", g, new Vector3(-6f, WallHeight / 2f, 5f), new Vector3(2f, WallHeight, 2f), m.cover);
                    Box("Pillar_2", g, new Vector3(5f, WallHeight / 2f, -1f), new Vector3(2f, WallHeight, 2f), m.cover);
                    Box("Pillar_3", g, new Vector3(-3f, WallHeight / 2f, -4f), new Vector3(2f, WallHeight, 2f), m.cover);
                    Box("LowCover", g, new Vector3(4f, 0.5f, 6f), new Vector3(4f, 1f, 1f), m.cover);
                });

            Room roomElite = BuildRoom("Room_Mahzen_Elit", RoomKind.Elite, 28f, 24f, new[] { 0f }, encElite, m, Vector3.zero,
                new[] { V(-11, 9), V(11, 9), V(-11, 0), V(11, 0), V(0, 9), V(-6, 9), V(6, 9), V(-11, -6), V(11, -6) },
                g =>
                {
                    Vector3 p = new Vector3(2f, WallHeight, 2f);
                    Box("Pillar_1", g, new Vector3(-8f, WallHeight / 2f, 5f), p, m.cover);
                    Box("Pillar_2", g, new Vector3(8f, WallHeight / 2f, 5f), p, m.cover);
                    Box("Pillar_3", g, new Vector3(-8f, WallHeight / 2f, -4f), p, m.cover);
                    Box("Pillar_4", g, new Vector3(8f, WallHeight / 2f, -4f), p, m.cover);
                });

            Room roomBoss = BuildRoom("Room_Mahzen_BossArena", RoomKind.Boss, 30f, 26f, new[] { 0f }, encBoss, m, new Vector3(0f, 0f, 2f),
                new[] { V(-12, 10), V(12, 10), V(-12, 2), V(12, 2), V(0, 10), V(-6, 10), V(6, 10), V(-12, -6), V(12, -6) },
                g =>
                {
                    Vector3 p = new Vector3(3f, WallHeight, 3f);
                    Box("Pillar_L", g, new Vector3(-7f, WallHeight / 2f, 1f), p, m.cover);
                    Box("Pillar_R", g, new Vector3(7f, WallHeight / 2f, 1f), p, m.cover);
                });

            // 1-8 mini boss arenası: RoomScale (1.3) ile 28x24 → 36x32 kare, 1 kapı, 4 adet 2x2 sütun
            Room roomDiceMaster = BuildRoom("Room_Mahzen_ZarUstasi", RoomKind.Elite, 28f, 24f, new[] { 0f }, encDiceMaster, m, Vector3.zero,
                new[] { V(0, 7) },
                g =>
                {
                    Vector3 p = new Vector3(2f, WallHeight, 2f);
                    Box("Pillar_1", g, new Vector3(-7f, WallHeight / 2f, 5f), p, m.cover);
                    Box("Pillar_2", g, new Vector3(7f, WallHeight / 2f, 5f), p, m.cover);
                    Box("Pillar_3", g, new Vector3(-7f, WallHeight / 2f, -4f), p, m.cover);
                    Box("Pillar_4", g, new Vector3(7f, WallHeight / 2f, -4f), p, m.cover);
                });

            // Rastgele oda havuzu: elle tasarlanan odalar gelene kadar her seferinde farklı yerleşimli odalar
            // Rastgele odalar yeni düşmanları içeren karşılaşmaları kullanır (elle yapılmış A/B/C odaları eski düşmanlarla kalır)
            EncounterDefinition[] encounters = { encD, encE, encF };
            List<Room> roomPool = new List<Room> { roomA, roomB, roomC };
            for (int i = 0; i < RandomRoomCount; i++)
            {
                roomPool.Add(BuildRandomRoom($"Room_Mahzen_R{i + 1:00}", 1000 + i * 7919, encounters[i % encounters.Length], m));
            }

            // Diyar ve zindan verileri
            BuildMahzenData(roomPool.ToArray(), roomElite, roomBoss, roomDiceMaster);

            // İkinci dünya: Çürük Orman (odaları, düşmanları, Çürük Cadı ve Çürüme gücü)
            BuildForest(core, pool, m);

            // Savaşsız odalar (boş, NPC, tuzak, ödül) her iki diyar için
            BuildNonCombatRooms();

            // Sahne
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);

            GameObject player = (GameObject)PrefabUtility.InstantiatePrefab(core.player);
            player.transform.position = new Vector3(0f, 0.05f, 0f);
            DevArenaBuilder.AddCameraAndUI(player.transform, core.hud);

            GameObject runObject = new GameObject("DungeonRun");
            DungeonRun run = runObject.AddComponent<DungeonRun>();
            SerializedObject so = new SerializedObject(run);
            // Yeni sahne açılınca bellekteki referanslar boşalabildiği için dosyadan yüklenir
            // Zindanlar sonsuz üreticiden gelir: 1 = Dünya 1'in ilk zindanı (5 = ilk boss, 6 = Dünya 2)
            so.FindProperty("testDungeonNumber").intValue = 1;
            so.FindProperty("defaultDungeon").objectReferenceValue = null;
            so.ApplyModifiedPropertiesWithoutUndo();

            EditorSceneManager.SaveScene(scene, ScenePath);
            DevArenaBuilder.AddSceneToBuildSettings(ScenePath);
            Selection.activeGameObject = runObject;
            Debug.Log("[Broken Dice] Test zindanı kuruldu: " + ScenePath + "  |  Mahzen 1 (5-9 oda). Zindanı değiştirmek için DungeonRun > Test Dungeon Number");
        }

        private static Room Reload(Room current, string name)
        {
            if (current != null) return current;
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(RoomPrefabDir + "/" + name + ".prefab");
            return prefab != null ? prefab.GetComponent<Room>() : null;
        }

        // ------------------------------------------------------------------ Oda

        /// <summary>Ölçüyü en yakın çift tam sayıya yuvarlar (oda ortası bir ızgara çizgisine denk gelir).</summary>
        private static float EvenCells(float value) => Mathf.Max(2f, Mathf.Round(value / 2f) * 2f);

        /// <summary>Verilen genişlikteki bir nesnenin merkezini, kenarları ızgara çizgilerine oturacak şekilde ayarlar.</summary>
        private static float SnapCenter(float center, float size)
        {
            float cells = Mathf.Max(1f, Mathf.Round(size));
            float minEdge = Mathf.Round(center - cells / 2f);
            return minEdge + cells / 2f;
        }

        /// <summary>Nesnenin zeminde kapladığı kare sayısı (x, z). Tuzaklar kendi boyutlarına göre.</summary>
        private static Vector2 Footprint(Transform t)
        {
            if (t.GetComponent<BrokenDice.Rooms.SpikeTrap>() != null) return new Vector2(3f, 3f);
            if (t.GetComponent<BrokenDice.Rooms.ExplosiveBarrel>() != null) return new Vector2(1f, 1f);
            Vector3 sc = t.localScale;
            return new Vector2(Mathf.Abs(sc.x), Mathf.Abs(sc.z));
        }

        private static Room BuildRoom(string name, RoomKind kind, float width, float depth, float[] exitXs, EncounterDefinition encounter,
            Mats m, Vector3 chestPosition, Vector3[] spawnPoints, System.Action<Transform> buildObstacles)
        {
            GameObject root = new GameObject(name);

            // Oda ölçeği: bütün odalar (elle tanımlanan ve rastgele) bu oranla büyür; engellerin, doğma noktalarının,
            // sandığın ve kapıların yerleri de aynı oranla açılır (engellerin boyu değişmez, aralarındaki boşluk büyür)
            // Izgara: 1 birim = 1 kare = karakterin kapladığı alan. Oda ölçüleri çift sayıya, noktalar karelere oturtulur
            float s = RoomScale;
            width = EvenCells(width * s);
            depth = EvenCells(depth * s);
            chestPosition = new Vector3(Mathf.Round(chestPosition.x * s), chestPosition.y, Mathf.Round(chestPosition.z * s));
            float[] scaledExits = new float[exitXs.Length];
            for (int i = 0; i < exitXs.Length; i++) scaledExits[i] = Mathf.Round(exitXs[i] * s);
            exitXs = scaledExits;
            Vector3[] scaledSpawns = new Vector3[spawnPoints.Length];
            for (int i = 0; i < spawnPoints.Length; i++) scaledSpawns[i] = new Vector3(Mathf.Round(spawnPoints[i].x * s) + 0.5f, spawnPoints[i].y, Mathf.Round(spawnPoints[i].z * s) + 0.5f);
            spawnPoints = scaledSpawns;

            float halfW = width / 2f, halfD = depth / 2f, wallY = WallHeight / 2f;

            // Geometri
            Transform geo = new GameObject("Geometry").transform;
            geo.SetParent(root.transform, false);
            Box("Floor", geo, new Vector3(0f, -0.5f, 0f), new Vector3(width, 1f, depth), m.floor);
            GameObject wallSouth = Box("Wall_South", geo, new Vector3(0f, wallY, -halfD - 0.5f), new Vector3(width + 2f, WallHeight, 1f), m.wall);
            Box("Wall_East", geo, new Vector3(halfW + 0.5f, wallY, 0f), new Vector3(1f, WallHeight, depth), m.wall);
            GameObject wallWest = Box("Wall_West", geo, new Vector3(-halfW - 0.5f, wallY, 0f), new Vector3(1f, WallHeight, depth), m.wall);
            // Kameraya bakan iki duvar: görünmez, yerine zeminde kenar şeridi (güney şeridi güneybatı köşesini de kapatır)
            float edge = EdgeStripWidth;
            HideCameraFacingWall(wallSouth, "Edge_South", geo, new Vector3(-edge / 2f, EdgeStripHeight / 2f, -halfD - edge / 2f), new Vector3(width + edge, EdgeStripHeight, edge), m.wall);
            HideCameraFacingWall(wallWest, "Edge_West", geo, new Vector3(-halfW - edge / 2f, EdgeStripHeight / 2f, 0f), new Vector3(edge, EdgeStripHeight, depth), m.wall);
            BuildNorthWall(geo, halfW, halfD, exitXs, m.wall);
            int fixedParts = geo.childCount;
            buildObstacles(geo);
            // Engellerin (ve tuzakların) yerleri oda ölçeğiyle açılır ve kenarları ızgara çizgilerine oturtulur
            for (int i = fixedParts; i < geo.childCount; i++)
            {
                Transform t = geo.GetChild(i);
                Vector3 p = t.localPosition;
                Vector2 footprint = Footprint(t);
                t.localPosition = new Vector3(SnapCenter(p.x * s, footprint.x), p.y, SnapCenter(p.z * s, footprint.y));
            }
            foreach (Transform child in geo)
            {
                // Tuzaklar hareket eder/yok olur: statik işaretlenmez
                if (child.GetComponent<BrokenDice.Rooms.SpikeTrap>() != null || child.GetComponent<BrokenDice.Rooms.ExplosiveBarrel>() != null) continue;
                GameObjectUtility.SetStaticEditorFlags(child.gameObject, StaticEditorFlags.BatchingStatic);
            }

            // Giriş ve sandık noktası
            Transform entry = new GameObject("EntryPoint").transform;
            entry.SetParent(root.transform, false);
            entry.localPosition = new Vector3(0.5f, 0.05f, -halfD + 2.5f); // Bir karenin tam ortası: karakter 1x1 kareye oturur

            Transform chest = new GameObject("ChestPoint").transform;
            chest.SetParent(root.transform, false);
            chest.localPosition = chestPosition;

            // Dalgalar ve doğma noktaları
            GameObject wavesObject = new GameObject("Waves");
            wavesObject.transform.SetParent(root.transform, false);
            for (int i = 0; i < spawnPoints.Length; i++)
            {
                Transform p = new GameObject("SpawnPoint_" + (i + 1)).transform;
                p.SetParent(wavesObject.transform, false);
                p.localPosition = spawnPoints[i];
            }
            WaveSpawner waves = wavesObject.AddComponent<WaveSpawner>();
            SerializedObject ws = new SerializedObject(waves);
            ws.FindProperty("encounter").objectReferenceValue = encounter;
            ws.FindProperty("autoStart").boolValue = false;
            ws.FindProperty("loopForTesting").boolValue = false;
            ws.ApplyModifiedPropertiesWithoutUndo();

            // Çıkış kapıları
            List<RoomExit> exits = new List<RoomExit>();
            for (int i = 0; i < exitXs.Length; i++) exits.Add(BuildExit("Exit_" + (i + 1), root.transform, new Vector3(exitXs[i], 0f, halfD), m));

            // NavMesh oda yüklenince pişer
            NavMeshSurface surface = root.AddComponent<NavMeshSurface>();
            surface.collectObjects = CollectObjects.Children;
            surface.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
            root.AddComponent<RuntimeNavMeshBaker>();

            Room room = root.AddComponent<Room>();
            SerializedObject rs = new SerializedObject(room);
            rs.FindProperty("kind").enumValueIndex = (int)kind;
            rs.FindProperty("entryPoint").objectReferenceValue = entry;
            rs.FindProperty("chestPoint").objectReferenceValue = chest;
            rs.FindProperty("waves").objectReferenceValue = waves;
            SerializedProperty exitProp = rs.FindProperty("exits");
            exitProp.arraySize = exits.Count;
            for (int i = 0; i < exits.Count; i++) exitProp.GetArrayElementAtIndex(i).objectReferenceValue = exits[i];
            rs.ApplyModifiedPropertiesWithoutUndo();

            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, RoomPrefabDir + "/" + name + ".prefab");
            Object.DestroyImmediate(root);
            return prefab.GetComponent<Room>();
        }

        /// <summary>Kuzey duvarını kapı boşluklarıyla parça parça kurar.</summary>
        private static void BuildNorthWall(Transform parent, float halfW, float halfD, float[] gaps, Material mat)
        {
            List<float> sorted = new List<float>(gaps);
            sorted.Sort();

            float x = -halfW - 1f;
            int index = 0;
            foreach (float gx in sorted)
            {
                float gapStart = gx - GapWidth / 2f;
                float len = gapStart - x;
                if (len > 0.01f) Box("Wall_North_" + index++, parent, new Vector3(x + len / 2f, WallHeight / 2f, halfD + 0.5f), new Vector3(len, WallHeight, 1f), mat);
                x = gx + GapWidth / 2f;
            }

            float end = halfW + 1f;
            if (end - x > 0.01f) Box("Wall_North_" + index, parent, new Vector3(x + (end - x) / 2f, WallHeight / 2f, halfD + 0.5f), new Vector3(end - x, WallHeight, 1f), mat);
        }

        private static RoomExit BuildExit(string name, Transform parent, Vector3 position, Mats m)
        {
            GameObject exit = new GameObject(name);
            exit.transform.SetParent(parent, false);
            exit.transform.localPosition = position;

            // Kilitliyken boşluğu kapatan kapı
            GameObject blocker = Box("Blocker", exit.transform, new Vector3(0f, WallHeight / 2f, 0.5f), new Vector3(GapWidth, WallHeight, 1f), m.door);

            // Kapının ardında küçük zemin (oyuncu boşluğa düşmesin)
            Box("Threshold", exit.transform, new Vector3(0f, -0.5f, 1.5f), new Vector3(GapWidth, 1f, 3f), m.floor);

            // Kader işareti
            GameObject sign = GameObject.CreatePrimitive(PrimitiveType.Cube);
            sign.name = "Sign";
            Object.DestroyImmediate(sign.GetComponent<Collider>());
            sign.transform.SetParent(exit.transform, false);
            sign.transform.localPosition = new Vector3(0f, WallHeight + 0.9f, 0.5f);
            sign.transform.localRotation = Quaternion.Euler(45f, 0f, 45f);
            sign.transform.localScale = Vector3.one * 0.6f;
            Renderer signRenderer = sign.GetComponent<Renderer>();
            signRenderer.sharedMaterial = m.sign;
            signRenderer.shadowCastingMode = ShadowCastingMode.Off;
            sign.SetActive(false); // Kapı açılınca görünür

            Transform pass = new GameObject("PassPoint").transform;
            pass.SetParent(exit.transform, false);
            pass.localPosition = new Vector3(0f, 0f, 0.9f);

            RoomExit component = exit.AddComponent<RoomExit>();
            SerializedObject so = new SerializedObject(component);
            so.FindProperty("blocker").objectReferenceValue = blocker;
            so.FindProperty("sign").objectReferenceValue = signRenderer;
            so.FindProperty("passPoint").objectReferenceValue = pass;
            so.FindProperty("passHalfWidth").floatValue = GapWidth / 2f; // Geçiş çizgisi kapının bütün genişliğini kapsar
            so.ApplyModifiedPropertiesWithoutUndo();
            return component;
        }

        // ------------------------------------------------------------------ Diyar ve zindanlar

        /// <summary>Mahzen diyarını ve 5 zindanını kurar (sadece yoksa; ayarların korunur).</summary>
        private static void BuildMahzenData(Room[] normalRooms, Room eliteRoom, Room bossArena, Room miniBossRoom)
        {
            EnsureFolder(RealmDir);
            EnsureFolder(DungeonDir);

            string realmPath = RealmDir + "/Realm_Mahzen.asset";
            RealmDefinition realm = AssetDatabase.LoadAssetAtPath<RealmDefinition>(realmPath);
            if (realm == null)
            {
                realm = ScriptableObject.CreateInstance<RealmDefinition>();
                realm.displayName = "Mahzen";
                realm.realmIndex = 1;
                realm.minRooms = 5;
                realm.maxRooms = 9;
                AssetDatabase.CreateAsset(realm, realmPath);
            }

            // Oda listeleri boşsa ya da kaybolmuşsa doldurulur
            // Oda havuzu: elle eklenenler korunur, üretilen odalar eksikse eklenir
            List<Room> poolList = new List<Room>();
            if (realm.normalRooms != null) foreach (Room r in realm.normalRooms) if (r != null && !poolList.Contains(r)) poolList.Add(r);
            foreach (Room r in normalRooms) if (r != null && !poolList.Contains(r)) poolList.Add(r);
            realm.normalRooms = poolList.ToArray();

            // Mahzen'in Yüz Gücü yok: 1. dünyanın bossu (Sahte Peygamber) ölmeyip kaçar.
            // FacePower_Zincir asset'i ileride başka bir bossa verilmek üzere Data/Boons altında duruyor.
            realm.facePower = null;
            if (realm.eliteRooms == null || realm.eliteRooms.Length == 0 || System.Array.Exists(realm.eliteRooms, r => r == null)) realm.eliteRooms = new[] { eliteRoom };
            if (realm.bossArena == null) realm.bossArena = bossArena;
            if (realm.miniBossDungeonIndex <= 0) realm.miniBossDungeonIndex = 8;
            if (realm.miniBossRoom == null) realm.miniBossRoom = miniBossRoom;

            // Zorluk her zindanda artar: can +%15, sayı +%10, hız +%3, elit ihtimali +5 puan
            DungeonDefinition[] dungeons = new DungeonDefinition[5];
            for (int i = 0; i < 5; i++)
            {
                int k = i;
                dungeons[i] = LoadOrCreateDungeon($"Dungeon_Mahzen_{k + 1}", d =>
                {
                    d.displayName = $"Mahzen {k + 1}";
                    d.number = k + 1;
                    d.isBossDungeon = k == 4;
                    d.enemyHealthMultiplier = 1f + 0.15f * k;
                    d.enemyCountMultiplier = 1f + 0.1f * k;
                    d.enemySpeedMultiplier = 1f + 0.03f * k;
                    d.eliteChanceBonus = 0.05f * k;
                    d.completionCurrency = k == 4 ? 60 : 20 + 10 * k;
                });
            }

            for (int i = 0; i < 5; i++)
            {
                if (dungeons[i].realm == null) dungeons[i].realm = realm;
                if (dungeons[i].next == null && i < 4) dungeons[i].next = dungeons[i + 1];
                EditorUtility.SetDirty(dungeons[i]);
            }

            if (realm.dungeons == null || realm.dungeons.Length == 0) realm.dungeons = dungeons;
            EditorUtility.SetDirty(realm);

            // Sonsuz dünya kataloğu: şimdilik tek tema (Mahzen); Orman ve Katedral hazır olunca listeye eklenecek
            EnsureFolder(Root + "/Resources/Dungeons");
            string catalogPath = Root + "/Resources/Dungeons/WorldCatalog.asset";
            WorldCatalog catalog = AssetDatabase.LoadAssetAtPath<WorldCatalog>(catalogPath);
            if (catalog == null)
            {
                catalog = ScriptableObject.CreateInstance<WorldCatalog>();
                AssetDatabase.CreateAsset(catalog, catalogPath);
            }
            if (catalog.themes == null || catalog.themes.Length == 0 || System.Array.Exists(catalog.themes, t => t == null))
            {
                catalog.themes = new[] { realm };
            }
            // Eski 5 bölümlü katalog 9 bölüme güncellenir
            if (catalog.dungeonsPerWorld == 5)
            {
                catalog.dungeonsPerWorld = 9;
                catalog.healthPerDungeon = 0.1f;
                catalog.countPerDungeon = 0.06f;
                catalog.elitePerDungeon = 0.03f;
                catalog.speedPerDungeon = 0.02f;
                catalog.rewardPerDungeon = 8;
            }
            EditorUtility.SetDirty(catalog);
            AssetDatabase.SaveAssets();
        }

        // ------------------------------------------------------------------ Çürük Orman

        /// <summary>
        /// Çürük Orman temasını kurar: 4 düşman (+ küçük balçık), Çürük Cadı, 8 rastgele oda, elit oda, boss arenası,
        /// Çürüme Yüz Gücü ve tema verisi. Dünya kataloğuna 2. tema olarak eklenir (2. dünya = Orman).
        /// </summary>
        private static void BuildForest(DevArenaBuilder.CoreAssets core, EliteAffix[] pool, Mats mahzen)
        {
            GameObject[] forest = EnemyBuilder.BuildForest(core.accent, out EnemyProjectile spore);
            GameObject mushroom = forest[0], bird = forest[1], slime = forest[2], vine = forest[4];
            GameObject witch = EnemyBuilder.BuildWitch(slime, spore, core.accent);

            Mats m = mahzen;
            m.floor = DevArenaBuilder.GetOrCreateMaterial("GB_Orman_Zemin", new Color(0.33f, 0.36f, 0.25f));
            m.wall = DevArenaBuilder.GetOrCreateMaterial("GB_Orman_Duvar", new Color(0.22f, 0.27f, 0.18f));
            m.cover = DevArenaBuilder.GetOrCreateMaterial("GB_Orman_Agac", new Color(0.3f, 0.24f, 0.18f));

            EncounterDefinition encA = Encounter("Encounter_Orman_A", pool,
                Wave(0.15f, 1, E(slime, 2), E(mushroom, 1)),
                Wave(0.2f, 0, E(bird, 2), E(vine, 1)));
            EncounterDefinition encB = Encounter("Encounter_Orman_B", pool,
                Wave(0.15f, 1, E(bird, 2), E(slime, 1)),
                Wave(0.25f, 0, E(mushroom, 2), E(slime, 2)));
            EncounterDefinition encC = Encounter("Encounter_Orman_C", pool,
                Wave(0.15f, 1, E(vine, 2), E(slime, 2)),
                Wave(0.25f, 0, E(bird, 2), E(mushroom, 1), E(slime, 1)));
            EncounterDefinition encElite = Encounter("Encounter_Orman_Elit", pool,
                Wave(0.5f, 1, E(slime, 3), E(bird, 1)),
                Wave(0.5f, 1, E(mushroom, 2), E(vine, 2)),
                Wave(0.7f, 0, E(bird, 2), E(slime, 2), E(mushroom, 1)));
            EncounterDefinition encBoss = Encounter("Encounter_Orman_Boss", pool,
                Wave(0f, 0, E(witch, 1)));
            AssetDatabase.SaveAssets();

            EncounterDefinition[] encounters = { encA, encB, encC };
            List<Room> rooms = new List<Room>();
            for (int i = 0; i < RandomRoomCount; i++)
            {
                rooms.Add(BuildRandomRoom($"Room_Orman_R{i + 1:00}", 5000 + i * 7919, encounters[i % encounters.Length], m));
            }

            Room elite = BuildRoom("Room_Orman_Elit", RoomKind.Elite, 30f, 24f, new[] { 0f }, encElite, m, Vector3.zero,
                new[] { V(-12, 9), V(12, 9), V(-12, 0), V(12, 0), V(0, 9), V(-6, 9), V(6, 9), V(-12, -6), V(12, -6) },
                g =>
                {
                    Vector3 tree = new Vector3(1.6f, WallHeight, 1.6f);
                    Box("Tree_1", g, new Vector3(-7f, WallHeight / 2f, 4f), tree, m.cover);
                    Box("Tree_2", g, new Vector3(7f, WallHeight / 2f, 4f), tree, m.cover);
                    Box("Tree_3", g, new Vector3(0f, WallHeight / 2f, -3f), tree, m.cover);
                    Box("Log_L", g, new Vector3(-9f, 0.5f, -4f), new Vector3(1f, 1f, 4f), m.cover);
                    Box("Log_R", g, new Vector3(9f, 0.5f, -4f), new Vector3(1f, 1f, 4f), m.cover);
                });

            Room arena = BuildRoom("Room_Orman_BossArena", RoomKind.Boss, 32f, 28f, new[] { 0f }, encBoss, m, new Vector3(0f, 0f, 2f),
                new[] { V(0, 10), V(-8, 10), V(8, 10), V(-12, 4), V(12, 4) },
                g =>
                {
                    // Cadı ışınlandığı için arena açık; birkaç ağaç siper olur
                    Vector3 tree = new Vector3(1.6f, WallHeight, 1.6f);
                    Box("Tree_1", g, new Vector3(-9f, WallHeight / 2f, 6f), tree, m.cover);
                    Box("Tree_2", g, new Vector3(9f, WallHeight / 2f, 6f), tree, m.cover);
                    Box("Tree_3", g, new Vector3(-6f, WallHeight / 2f, -5f), tree, m.cover);
                    Box("Tree_4", g, new Vector3(6f, WallHeight / 2f, -5f), tree, m.cover);
                });

            // Tema verisi
            string realmPath = RealmDir + "/Realm_CurukOrman.asset";
            RealmDefinition realm = AssetDatabase.LoadAssetAtPath<RealmDefinition>(realmPath);
            if (realm == null)
            {
                realm = ScriptableObject.CreateInstance<RealmDefinition>();
                realm.displayName = "Çürük Orman";
                realm.realmIndex = 2;
                realm.themeColor = new Color(0.5f, 0.35f, 0.6f);
                realm.minRooms = 7;
                realm.maxRooms = 11;
                AssetDatabase.CreateAsset(realm, realmPath);
            }
            List<Room> poolList = new List<Room>();
            if (realm.normalRooms != null) foreach (Room r in realm.normalRooms) if (r != null && !poolList.Contains(r)) poolList.Add(r);
            foreach (Room r in rooms) if (r != null && !poolList.Contains(r)) poolList.Add(r);
            realm.normalRooms = poolList.ToArray();
            if (realm.eliteRooms == null || realm.eliteRooms.Length == 0 || System.Array.Exists(realm.eliteRooms, r => r == null)) realm.eliteRooms = new[] { elite };
            if (realm.bossArena == null) realm.bossArena = arena;
            if (realm.facePower == null) realm.facePower = BuildRotPower();
            EditorUtility.SetDirty(realm);

            // Dünya kataloğu: Mahzen'den sonra Orman (2. dünya)
            WorldCatalog catalog = AssetDatabase.LoadAssetAtPath<WorldCatalog>(Root + "/Resources/Dungeons/WorldCatalog.asset");
            if (catalog != null && (catalog.themes == null || !System.Array.Exists(catalog.themes, t => t == realm)))
            {
                List<RealmDefinition> themes = new List<RealmDefinition>();
                if (catalog.themes != null) foreach (RealmDefinition t in catalog.themes) if (t != null) themes.Add(t);
                themes.Add(realm);
                catalog.themes = themes.ToArray();
                EditorUtility.SetDirty(catalog);
            }
            AssetDatabase.SaveAssets();
        }

        private static BrokenDice.Boons.BoonDefinition BuildRotPower()
        {
            string path = Root + "/Data/Boons/FacePower_Curume.asset";
            BrokenDice.Boons.BoonDefinition power = AssetDatabase.LoadAssetAtPath<BrokenDice.Boons.BoonDefinition>(path);
            if (power != null) return power;

            power = ScriptableObject.CreateInstance<BrokenDice.Boons.BoonDefinition>();
            power.displayName = "Çürüme";
            power.description = "Zarın değdiği yerde 3 sn çürüme alanı kalır; içindeki düşmanlar saniyede 4 zehir hasarı alır.";
            power.flavor = "Cadının ormanı artık seninle yürüyor.";
            power.isFacePower = true;
            power.effects = new[] { new BrokenDice.Boons.BoonEffect { type = BrokenDice.Boons.BoonEffectType.RotPool, value = 4f } };
            AssetDatabase.CreateAsset(power, path);
            return power;
        }

        // ------------------------------------------------------------------ Rastgele oda

        /// <summary>
        /// Rastgele yerleşimli gri kutu oda üretir (aynı tohum = aynı oda). Elle tasarlanan odalar havuza eklendikçe
        /// bunlar silinebilir ya da havuzdan çıkarılabilir.
        /// Kurallar: giriş, çıkışlar ve sandık noktası boş kalır; engeller birbirine yapışmaz (düşmanlar dolaşabilsin);
        /// yarı ihtimalle yerleşim sağ-sol simetrik olur.
        /// </summary>
        private static Room BuildRandomRoom(string name, int seed, EncounterDefinition encounter, Mats m)
        {
            System.Random rng = new System.Random(seed);
            float width = 22f + 2f * rng.Next(0, 5);   // 22-30
            float depth = 18f + 2f * rng.Next(0, 5);   // 18-26
            float halfW = width / 2f, halfD = depth / 2f;
            float exitX = Mathf.Round(halfW * 0.45f);
            bool mirror = rng.NextDouble() < 0.5;

            Vector3 entry = new Vector3(0f, 0f, -halfD + 2f);
            Vector3 chest = Vector3.zero;
            Vector3[] exits = { new Vector3(-exitX, 0f, halfD), new Vector3(exitX, 0f, halfD) };

            List<Bounds> placed = new List<Bounds>();
            List<System.Action<Transform>> builders = new List<System.Action<Transform>>();
            int target = rng.Next(4, 9);

            for (int attempt = 0; attempt < 80 && placed.Count < target; attempt++)
            {
                // Engel türü: sütun, alçak siper ya da büyük blok
                double roll = rng.NextDouble();
                Vector3 size;
                float height;
                if (roll < 0.55) { size = new Vector3(2f, 0f, 2f); height = WallHeight; }
                else if (roll < 0.85) { size = rng.NextDouble() < 0.5 ? new Vector3(4f, 0f, 1f) : new Vector3(1f, 0f, 4f); height = 1f; }
                else { float b = 3f + rng.Next(0, 2); size = new Vector3(b, 0f, b); height = WallHeight; }

                float x = Mathf.Round(Lerp(rng, -halfW + 3f, halfW - 3f));
                float z = Mathf.Round(Lerp(rng, -halfD + 5f, halfD - 3f));
                if (mirror && Mathf.Abs(x) < size.x) continue; // Simetride ortadaki engel ikiye bölünmesin

                if (!Fits(new Vector3(x, 0f, z), size, placed, entry, chest, exits)) continue;
                if (mirror && !Fits(new Vector3(-x, 0f, z), size, placed, entry, chest, exits)) continue;

                AddObstacle(x, z, size, height, placed, builders, m);
                if (mirror) AddObstacle(-x, z, size, height, placed, builders, m);
            }

            // Tuzaklar: 0-2 diken plakası ve 1-3 patlayan fıçı (engellerle aynı boşluk kuralı)
            int spikeTarget = rng.Next(0, 3);
            int barrelTarget = rng.Next(1, 4);
            int spikeCount = 0, barrelCount = 0;
            for (int attempt = 0; attempt < 120 && (spikeCount < spikeTarget || barrelCount < barrelTarget); attempt++)
            {
                bool spike = spikeCount < spikeTarget && (barrelCount >= barrelTarget || rng.NextDouble() < 0.5);
                Vector3 size = spike ? new Vector3(3f, 0f, 3f) : new Vector3(1f, 0f, 1f); // diken plakası 1,5 kat ölçekli (3x3)
                float x = Mathf.Round(Lerp(rng, -halfW + 3f, halfW - 3f));
                float z = Mathf.Round(Lerp(rng, -halfD + 5f, halfD - 3f));
                Vector3 pos = new Vector3(x, 0f, z);
                if (!Fits(pos, size, placed, entry, chest, exits)) continue;

                placed.Add(new Bounds(new Vector3(x, 0.5f, z), new Vector3(size.x, 1f, size.z)));
                float offset = (float)rng.NextDouble() * 2f;
                if (spike) { builders.Add(g => BuildSpikeTrap(g, pos, offset, m)); spikeCount++; }
                else { builders.Add(g => BuildBarrel(g, pos, m)); barrelCount++; }
            }

            // Doğma noktaları: odanın üst kısmında, engellerden ve girişten uzak boş yerler
            List<Vector3> spawns = new List<Vector3>();
            for (int attempt = 0; attempt < 200 && spawns.Count < 8; attempt++)
            {
                Vector3 p = new Vector3(Mathf.Round(Lerp(rng, -halfW + 2f, halfW - 2f)), 0f, Mathf.Round(Lerp(rng, -halfD * 0.2f, halfD - 2f)));
                if (Vector3.Distance(p, entry) < 7f) continue;
                bool blocked = false;
                foreach (Bounds b in placed)
                {
                    Bounds e = b;
                    e.Expand(new Vector3(1.5f, 0f, 1.5f));
                    if (e.Contains(new Vector3(p.x, b.center.y, p.z))) { blocked = true; break; }
                }
                foreach (Vector3 s in spawns) if (Vector3.Distance(s, p) < 3f) { blocked = true; break; }
                if (!blocked) spawns.Add(p);
            }

            return BuildRoom(name, RoomKind.Normal, width, depth, new[] { -exitX, exitX }, encounter, m, chest, spawns.ToArray(),
                g => { foreach (System.Action<Transform> build in builders) build(g); });
        }

        // ------------------------------------------------------------------ Tuzaklar

        /// <summary>Diken tuzağı: yerde 2x2 plaka; dikenler aralıklarla uyarıdan sonra çıkar.</summary>
        private static void BuildSpikeTrap(Transform parent, Vector3 position, float offset, Mats m)
        {
            GameObject root = new GameObject("SpikeTrap");
            root.transform.SetParent(parent, false);
            root.transform.localPosition = position;

            GameObject plate = Box("Plate", root.transform, new Vector3(0f, 0.03f, 0f), new Vector3(2f, 0.06f, 2f), m.trapPlate);
            Object.DestroyImmediate(plate.GetComponent<Collider>()); // Zemin zaten yürünebilir; plaka NavMesh'i bozmasın

            Transform spikes = new GameObject("Spikes").transform;
            spikes.SetParent(root.transform, false);
            for (int ix = -1; ix <= 1; ix++)
            {
                for (int iz = -1; iz <= 1; iz++)
                {
                    GameObject s = Primitive(PrimitiveType.Cube, $"Spike_{ix}_{iz}", spikes, new Vector3(ix * 0.6f, 0.35f, iz * 0.6f), new Vector3(0.14f, 0.7f, 0.14f), m.spike);
                    s.transform.localRotation = Quaternion.Euler(0f, 45f, 0f);
                }
            }

            BrokenDice.Rooms.SpikeTrap trap = root.AddComponent<BrokenDice.Rooms.SpikeTrap>();
            SerializedObject so = new SerializedObject(trap);
            so.FindProperty("plate").objectReferenceValue = plate.GetComponent<Renderer>();
            so.FindProperty("spikes").objectReferenceValue = spikes;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>Patlayan fıçı: zarla vurulunca fitili yanar ve patlar. NavMesh'e delik açmaz, düşmanlar etrafından dolaşır.</summary>
        private static void BuildBarrel(Transform parent, Vector3 position, Mats m)
        {
            GameObject root = new GameObject("ExplosiveBarrel");
            root.transform.SetParent(parent, false);
            root.transform.localPosition = position;

            CapsuleCollider col = root.AddComponent<CapsuleCollider>();
            col.center = new Vector3(0f, 0.6f, 0f);
            col.height = 1.2f;
            col.radius = 0.45f;

            GameObject body = Primitive(PrimitiveType.Cylinder, "Body", root.transform, new Vector3(0f, 0.6f, 0f), new Vector3(0.85f, 0.6f, 0.85f), m.barrel);
            Primitive(PrimitiveType.Cylinder, "Band", root.transform, new Vector3(0f, 0.85f, 0f), new Vector3(0.9f, 0.05f, 0.9f), m.cover);

            // Pişirilen NavMesh'e katılmaz; onun yerine çalışırken delik açar (patlayınca delik kalkar)
            NavMeshModifier modifier = root.AddComponent<NavMeshModifier>();
            modifier.ignoreFromBuild = true;
            NavMeshObstacle obstacle = root.AddComponent<NavMeshObstacle>();
            obstacle.shape = NavMeshObstacleShape.Capsule;
            obstacle.center = col.center;
            obstacle.height = col.height;
            obstacle.radius = col.radius;
            obstacle.carving = true;

            BrokenDice.Rooms.ExplosiveBarrel barrel = root.AddComponent<BrokenDice.Rooms.ExplosiveBarrel>();
            SerializedObject so = new SerializedObject(barrel);
            so.FindProperty("body").objectReferenceValue = body.GetComponent<Renderer>();
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void AddObstacle(float x, float z, Vector3 size, float height, List<Bounds> placed, List<System.Action<Transform>> builders, Mats m)
        {
            Vector3 center = new Vector3(x, height / 2f, z);
            Vector3 scale = new Vector3(size.x, height, size.z);
            placed.Add(new Bounds(center, scale));
            int index = placed.Count;
            builders.Add(g => Box("Obstacle_" + index, g, center, scale, m.cover));
        }

        /// <summary>Engel giriş, sandık ve çıkışlardan uzak mı ve diğer engellere yapışmıyor mu?</summary>
        private static bool Fits(Vector3 pos, Vector3 size, List<Bounds> placed, Vector3 entry, Vector3 chest, Vector3[] exits)
        {
            float reach = Mathf.Max(size.x, size.z) * 0.5f;
            if (Vector3.Distance(pos, entry) < 4f + reach) return false;
            if (Vector3.Distance(pos, chest) < 2.5f + reach) return false;
            foreach (Vector3 e in exits) if (Vector3.Distance(pos, e) < 4f + reach) return false;

            // Engeller arasında en az 2 birim geçit kalır
            Bounds candidate = new Bounds(new Vector3(pos.x, 0f, pos.z), new Vector3(size.x + 2f, 10f, size.z + 2f));
            foreach (Bounds b in placed)
            {
                Bounds flat = new Bounds(new Vector3(b.center.x, 0f, b.center.z), new Vector3(b.size.x, 10f, b.size.z));
                if (candidate.Intersects(flat)) return false;
            }
            return true;
        }

        private static float Lerp(System.Random rng, float a, float b) => a + (float)rng.NextDouble() * (b - a);

        private static DungeonDefinition LoadOrCreateDungeon(string file, System.Action<DungeonDefinition> setup)
        {
            string path = DungeonDir + "/" + file + ".asset";
            DungeonDefinition d = AssetDatabase.LoadAssetAtPath<DungeonDefinition>(path);
            if (d != null) return d;

            d = ScriptableObject.CreateInstance<DungeonDefinition>();
            setup(d);
            AssetDatabase.CreateAsset(d, path);
            return d;
        }

        // ------------------------------------------------------------------ Sandık ve oda varlıkları

        private static void BuildRoomAssets()
        {
            Material chestMat = DevArenaBuilder.GetOrCreateMaterial("GB_Sandik", Color.white, Color.white * 0.5f);

            GameObject root = new GameObject("RewardChest");
            GameObject body = Primitive(PrimitiveType.Cube, "Body", root.transform, new Vector3(0f, 0.35f, 0f), new Vector3(1.2f, 0.7f, 0.8f), chestMat);
            Transform pivot = new GameObject("LidPivot").transform;
            pivot.SetParent(root.transform, false);
            pivot.localPosition = new Vector3(0f, 0.7f, -0.4f);
            GameObject lid = Primitive(PrimitiveType.Cube, "Lid", pivot, new Vector3(0f, 0.125f, 0.4f), new Vector3(1.25f, 0.25f, 0.85f), chestMat);

            RewardChest chest = root.AddComponent<RewardChest>();
            SerializedObject so = new SerializedObject(chest);
            SerializedProperty tints = so.FindProperty("tintRenderers");
            tints.arraySize = 2;
            tints.GetArrayElementAtIndex(0).objectReferenceValue = body.GetComponent<Renderer>();
            tints.GetArrayElementAtIndex(1).objectReferenceValue = lid.GetComponent<Renderer>();
            so.FindProperty("lidPivot").objectReferenceValue = pivot;
            so.ApplyModifiedPropertiesWithoutUndo();

            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, RoomPrefabDir + "/RewardChest.prefab");
            Object.DestroyImmediate(root);

            RoomAssets assets = AssetDatabase.LoadAssetAtPath<RoomAssets>(RoomAssetsPath);
            if (assets == null)
            {
                assets = ScriptableObject.CreateInstance<RoomAssets>();
                AssetDatabase.CreateAsset(assets, RoomAssetsPath);
            }
            assets.chestPrefab = prefab.GetComponent<RewardChest>();
            EditorUtility.SetDirty(assets);
            AssetDatabase.SaveAssets();
        }

        // ------------------------------------------------------------------ Yardımcılar

        private static EncounterDefinition Encounter(string file, EliteAffix[] pool, params EncounterDefinition.Wave[] waves)
        {
            string path = EncounterDir + "/" + file + ".asset";
            EncounterDefinition e = AssetDatabase.LoadAssetAtPath<EncounterDefinition>(path);
            if (e != null) return e;

            e = ScriptableObject.CreateInstance<EncounterDefinition>();
            e.waves = waves;
            e.elitePool = pool;
            e.maxAffixesPerElite = 2;
            AssetDatabase.CreateAsset(e, path);
            return e;
        }

        /// <summary>Karşılaşmada boş (silinmiş prefab) ya da boss düşmanı girdisi var mı? Dalga yoksa da true.</summary>
        private static bool HasMissingOrBossEntry(EncounterDefinition e)
        {
            if (e.waves == null || e.waves.Length == 0) return true;
            foreach (EncounterDefinition.Wave w in e.waves)
            {
                if (w.entries == null) continue;
                foreach (EncounterDefinition.WaveEntry entry in w.entries)
                {
                    if (entry.enemyPrefab == null) return true;
                    EnemyController c = entry.enemyPrefab.GetComponent<EnemyController>();
                    if (c != null && c.Definition != null && c.Definition.isBoss) return true;
                }
            }
            return false;
        }

        private static EncounterDefinition.Wave Wave(float eliteChance, int nextAt, params EncounterDefinition.WaveEntry[] entries)
        {
            return new EncounterDefinition.Wave { delayBefore = 0.6f, eliteChance = eliteChance, nextWaveWhenAliveAtMost = nextAt, entries = entries };
        }

        private static EncounterDefinition.WaveEntry E(GameObject prefab, int count)
        {
            return new EncounterDefinition.WaveEntry { enemyPrefab = prefab, count = count };
        }

        private static Vector3 V(float x, float z) => new Vector3(x, 0f, z);

        /// <summary>
        /// Kameraya bakan duvar (izometrik kamera güneybatıdan bakar: Güney ve Batı duvarları önü kapatır).
        /// Görüntüsü kapanır ama collider'ı ve gölgesi kalır; oda sınırı okunsun diye zemine alçak bir kenar şeridi konur.
        /// Şeridin collider'ı yoktur: alçak siper sayılmaz, NavMesh'i ve zarı etkilemez.
        /// </summary>
        private static void HideCameraFacingWall(GameObject wall, string edgeName, Transform parent, Vector3 edgePosition, Vector3 edgeScale, Material material)
        {
            wall.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.ShadowsOnly;
            GameObject edge = Box(edgeName, parent, edgePosition, edgeScale, material);
            Object.DestroyImmediate(edge.GetComponent<Collider>());
            edge.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
        }

        private static GameObject Box(string name, Transform parent, Vector3 position, Vector3 scale, Material material)
        {
            GameObject box = GameObject.CreatePrimitive(PrimitiveType.Cube);
            box.name = name;
            box.transform.SetParent(parent, false);
            box.transform.localPosition = position;
            box.transform.localScale = scale;
            box.GetComponent<MeshRenderer>().sharedMaterial = material;
            return box;
        }

        private static GameObject Primitive(PrimitiveType type, string name, Transform parent, Vector3 localPosition, Vector3 scale, Material material)
        {
            GameObject go = GameObject.CreatePrimitive(type);
            go.name = name;
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPosition;
            go.transform.localScale = scale;
            go.GetComponent<MeshRenderer>().sharedMaterial = material;
            return go;
        }

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            System.IO.Directory.CreateDirectory(path);
            AssetDatabase.Refresh();
        }
    }
}
