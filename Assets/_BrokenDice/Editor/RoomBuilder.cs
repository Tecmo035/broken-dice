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
    public static class RoomBuilder
    {
        private const string Root = "Assets/_BrokenDice";
        private const string RoomPrefabDir = Root + "/Prefabs/Rooms";
        private const string EncounterDir = Root + "/Data/Encounters";
        private const string RoomAssetsPath = Root + "/Resources/Rooms/RoomAssets.asset";
        private const string ScenePath = Root + "/Scenes/Dev/TestDungeon.unity";
        private const string RealmDir = Root + "/Data/Realms";
        private const string DungeonDir = Root + "/Data/Dungeons";

        private const float WallHeight = 3f;
        private const float GapWidth = 3.2f;

        private struct Mats { public Material floor, wall, cover, door, sign; }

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
            };

            BuildRoomAssets();

            // Oda karşılaşmaları (sadece yoksa oluşturulur; denge ayarların korunur)
            GameObject guard = core.enemies[0], prisoner = core.enemies[1], corpse = core.enemies[2];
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
            EncounterDefinition encElite = Encounter("Encounter_Mahzen_Elit", pool,
                Wave(0.5f, 1, E(guard, 3), E(prisoner, 1)),
                Wave(0.5f, 1, E(corpse, 2), E(prisoner, 2)),
                Wave(0.7f, 0, E(guard, 3), E(prisoner, 2)));
            // GEÇİCİ: Asıl boss (Zindan Bekçisi) Aşama 10'da gelecek; şimdilik arena güçlü elit dalgalarla doludur
            EncounterDefinition encBoss = Encounter("Encounter_Mahzen_Boss_YerTutucu", pool,
                Wave(1f, 1, E(guard, 2)),
                Wave(0.6f, 1, E(corpse, 2), E(prisoner, 2)),
                Wave(1f, 0, E(guard, 1), E(prisoner, 2)));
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

            // Diyar ve zindan verileri
            BuildMahzenData(new[] { roomA, roomB, roomC }, roomElite, roomBoss);

            // Sahne
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);

            GameObject player = (GameObject)PrefabUtility.InstantiatePrefab(core.player);
            player.transform.position = new Vector3(0f, 0.05f, 0f);
            DevArenaBuilder.AddCameraAndUI(player.transform, core.hud);

            GameObject runObject = new GameObject("DungeonRun");
            DungeonRun run = runObject.AddComponent<DungeonRun>();
            SerializedObject so = new SerializedObject(run);
            // Yeni sahne açılınca bellekteki referanslar boşalabildiği için dosyadan yüklenir
            so.FindProperty("defaultDungeon").objectReferenceValue = AssetDatabase.LoadAssetAtPath<DungeonDefinition>(DungeonDir + "/Dungeon_Mahzen_1.asset");
            so.ApplyModifiedPropertiesWithoutUndo();

            EditorSceneManager.SaveScene(scene, ScenePath);
            DevArenaBuilder.AddSceneToBuildSettings(ScenePath);
            Selection.activeGameObject = runObject;
            Debug.Log("[Broken Dice] Test zindanı kuruldu: " + ScenePath + "  |  Mahzen 1 (5-9 oda). Zindanı değiştirmek için DungeonRun > Default Dungeon");
        }

        private static Room Reload(Room current, string name)
        {
            if (current != null) return current;
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(RoomPrefabDir + "/" + name + ".prefab");
            return prefab != null ? prefab.GetComponent<Room>() : null;
        }

        // ------------------------------------------------------------------ Oda

        private static Room BuildRoom(string name, RoomKind kind, float width, float depth, float[] exitXs, EncounterDefinition encounter,
            Mats m, Vector3 chestPosition, Vector3[] spawnPoints, System.Action<Transform> buildObstacles)
        {
            GameObject root = new GameObject(name);
            float halfW = width / 2f, halfD = depth / 2f, wallY = WallHeight / 2f;

            // Geometri
            Transform geo = new GameObject("Geometry").transform;
            geo.SetParent(root.transform, false);
            Box("Floor", geo, new Vector3(0f, -0.5f, 0f), new Vector3(width, 1f, depth), m.floor);
            Box("Wall_South", geo, new Vector3(0f, wallY, -halfD - 0.5f), new Vector3(width + 2f, WallHeight, 1f), m.wall);
            Box("Wall_East", geo, new Vector3(halfW + 0.5f, wallY, 0f), new Vector3(1f, WallHeight, depth), m.wall);
            Box("Wall_West", geo, new Vector3(-halfW - 0.5f, wallY, 0f), new Vector3(1f, WallHeight, depth), m.wall);
            BuildNorthWall(geo, halfW, halfD, exitXs, m.wall);
            buildObstacles(geo);
            foreach (Transform child in geo) GameObjectUtility.SetStaticEditorFlags(child.gameObject, StaticEditorFlags.BatchingStatic);

            // Giriş ve sandık noktası
            Transform entry = new GameObject("EntryPoint").transform;
            entry.SetParent(root.transform, false);
            entry.localPosition = new Vector3(0f, 0.05f, -halfD + 2f);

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
            so.FindProperty("passRadius").floatValue = 1.2f;
            so.ApplyModifiedPropertiesWithoutUndo();
            return component;
        }

        // ------------------------------------------------------------------ Diyar ve zindanlar

        /// <summary>Mahzen diyarını ve 5 zindanını kurar (sadece yoksa; ayarların korunur).</summary>
        private static void BuildMahzenData(Room[] normalRooms, Room eliteRoom, Room bossArena)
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
            if (realm.normalRooms == null || realm.normalRooms.Length == 0 || System.Array.Exists(realm.normalRooms, r => r == null)) realm.normalRooms = normalRooms;
            if (realm.eliteRooms == null || realm.eliteRooms.Length == 0 || System.Array.Exists(realm.eliteRooms, r => r == null)) realm.eliteRooms = new[] { eliteRoom };
            if (realm.bossArena == null) realm.bossArena = bossArena;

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
            AssetDatabase.SaveAssets();
        }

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

        private static EncounterDefinition.Wave Wave(float eliteChance, int nextAt, params EncounterDefinition.WaveEntry[] entries)
        {
            return new EncounterDefinition.Wave { delayBefore = 0.6f, eliteChance = eliteChance, nextWaveWhenAliveAtMost = nextAt, entries = entries };
        }

        private static EncounterDefinition.WaveEntry E(GameObject prefab, int count)
        {
            return new EncounterDefinition.WaveEntry { enemyPrefab = prefab, count = count };
        }

        private static Vector3 V(float x, float z) => new Vector3(x, 0f, z);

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
