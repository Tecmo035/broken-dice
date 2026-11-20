using System;
using BrokenDice.Combat;
using BrokenDice.Core;
using BrokenDice.DevTools;
using BrokenDice.Enemies;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace BrokenDice.EditorTools
{
    /// <summary>
    /// Geliştirici Oyun Alanı test sahnesini tek tıkla kurar: 40x40 zemin, çevre duvarları,
    /// oyuncu, kamera/HUD, DPS sayacı ve ölmeyen hedef mankenleri (sabit, kalkanlı, hareketli, grup).
    /// Menü: Broken Dice > Geliştirici > Oyun Alanı Oluştur
    /// </summary>
    public static class PlaygroundBuilder
    {
        private const string Root = "Assets/_BrokenDice";
        private const string SceneDir = Root + "/Scenes/Dev";
        private const string ScenePath = SceneDir + "/OyunAlani.unity";
        private const string DevDataDir = Root + "/Data/Dev";
        private const string DummyDefinitionPath = DevDataDir + "/Enemy_EgitimMankeni.asset";

        private const float ArenaSize = 40f;
        private const float WallHeight = 3f;
        private const float WallThickness = 1f;
        /// <summary>Görünmeyen Güney/Batı duvarlarının yerine zemine konan kenar şeridinin yüksekliği ve genişliği.</summary>
        private const float EdgeStripHeight = 0.1f;
        private const float EdgeStripWidth = 0.3f;

        /// <summary>Elçi (oyuncu) boyutları: çap 1 (yarıçap 0,5), boy 2.</summary>
        private const float DummyRadius = 0.5f;
        private const float DummyHeight = 2f;

        /// <summary>Sabit mankenler arası mesafe (kare/birim).</summary>
        private const float StaticSpacing = 6f;

        /// <summary>Grup mankenleri arası mesafe (kombo ve Seken Zar testi).</summary>
        private const float GroupSpacing = 1.5f;

        /// <summary>Hareketli mankenin gidip geleceği toplam mesafe.</summary>
        private const float MovingPatrolDistance = 6f;
        private const float MovingPatrolSpeed = 3f;

        private static readonly Vector3 PlayerSpawnPosition = new Vector3(0f, 0.05f, -10f);

        [MenuItem("Broken Dice/Geliştirici/Oyun Alanı Oluştur", priority = 4)]
        public static void BuildPlayground()
        {
            if (!UIBuilder.CheckTextMeshPro()) return;
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            EnsureFolder(SceneDir);
            EnsureFolder(DevDataDir);
            DevArenaBuilder.CoreAssets core = DevArenaBuilder.BuildCoreAssets();

            // Manken türlerine göre gri kutu materyalleri
            Material staticMatAsset = DevArenaBuilder.GetOrCreateMaterial("GB_Manken_Sabit", new Color(0.76f, 0.58f, 0.34f));
            Material shieldedMatAsset = DevArenaBuilder.GetOrCreateMaterial("GB_Manken_Kalkanli", new Color(0.38f, 0.50f, 0.64f));
            Material movingMatAsset = DevArenaBuilder.GetOrCreateMaterial("GB_Manken_Hareketli", new Color(0.32f, 0.68f, 0.52f));
            Material groupMatAsset = DevArenaBuilder.GetOrCreateMaterial("GB_Manken_Grup", new Color(0.78f, 0.42f, 0.34f));
            Material shieldMatAsset = DevArenaBuilder.GetOrCreateMaterial("GB_Kalkan", new Color(0.6f, 0.55f, 0.45f));

            EnsureDummyDefinition();
            AssetDatabase.SaveAssets();

            // Yeni sahne (Single) bellekteki kullanılmayan varlıkları boşaltabildiği için tüm yollar saklanıp sahne sonrası yeniden yüklenir
            string playerPath = AssetDatabase.GetAssetPath(core.player);
            string hudPath = AssetDatabase.GetAssetPath(core.hud);
            string floorPath = AssetDatabase.GetAssetPath(core.floor);
            string wallPath = AssetDatabase.GetAssetPath(core.wall);
            string eyePath = AssetDatabase.GetAssetPath(core.accent);
            string staticMatPath = AssetDatabase.GetAssetPath(staticMatAsset);
            string shieldedMatPath = AssetDatabase.GetAssetPath(shieldedMatAsset);
            string movingMatPath = AssetDatabase.GetAssetPath(movingMatAsset);
            string groupMatPath = AssetDatabase.GetAssetPath(groupMatAsset);
            string shieldMatPath = AssetDatabase.GetAssetPath(shieldMatAsset);

            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);

            GameObject playerPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(playerPath);
            GameObject hudPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(hudPath);
            Material floorMat = AssetDatabase.LoadAssetAtPath<Material>(floorPath);
            Material wallMat = AssetDatabase.LoadAssetAtPath<Material>(wallPath);
            Material eyeMat = AssetDatabase.LoadAssetAtPath<Material>(eyePath);
            Material staticMat = AssetDatabase.LoadAssetAtPath<Material>(staticMatPath);
            Material shieldedMat = AssetDatabase.LoadAssetAtPath<Material>(shieldedMatPath);
            Material movingMat = AssetDatabase.LoadAssetAtPath<Material>(movingMatPath);
            Material groupMat = AssetDatabase.LoadAssetAtPath<Material>(groupMatPath);
            Material shieldMat = AssetDatabase.LoadAssetAtPath<Material>(shieldMatPath);
            EnemyDefinition dummyDef = AssetDatabase.LoadAssetAtPath<EnemyDefinition>(DummyDefinitionPath);

            BuildArena(floorMat, wallMat);

            GameObject player = (GameObject)PrefabUtility.InstantiatePrefab(playerPrefab);
            player.transform.position = PlayerSpawnPosition;

            DevArenaBuilder.AddCameraAndUI(player.transform, hudPrefab);
            BuildDummies(dummyDef, eyeMat, staticMat, shieldedMat, movingMat, groupMat, shieldMat);

            new GameObject("DpsMeter").AddComponent<DpsMeter>();

            EditorSceneManager.SaveScene(scene, ScenePath);
            DevArenaBuilder.AddSceneToBuildSettings(ScenePath);

            Selection.activeGameObject = player;
            Debug.Log("[Broken Dice] Oyun Alanı kuruldu: " + ScenePath + "  |  R: DPS sıfırla  ·  F1: Geliştirici Paneli");
        }

        // ------------------------------------------------------------------ Arena (40x40)

        private static void BuildArena(Material floorMat, Material wallMat)
        {
            GameObject arenaObject = new GameObject("Arena");
            Transform arena = arenaObject.transform;

            float half = ArenaSize / 2f;
            float wallY = WallHeight / 2f;
            float wallLength = ArenaSize + WallThickness * 2f;

            // Zemin: üst yüzeyi y = 0, 40 x 40 kare
            Box("Floor", arena, new Vector3(0f, -0.5f, 0f), new Vector3(ArenaSize, 1f, ArenaSize), floorMat);

            // Çevre duvarları
            Box("Wall_North", arena, new Vector3(0f, wallY, half + WallThickness / 2f), new Vector3(wallLength, WallHeight, WallThickness), wallMat);
            GameObject wallSouth = Box("Wall_South", arena, new Vector3(0f, wallY, -half - WallThickness / 2f), new Vector3(wallLength, WallHeight, WallThickness), wallMat);
            Box("Wall_East", arena, new Vector3(half + WallThickness / 2f, wallY, 0f), new Vector3(WallThickness, WallHeight, ArenaSize), wallMat);
            GameObject wallWest = Box("Wall_West", arena, new Vector3(-half - WallThickness / 2f, wallY, 0f), new Vector3(WallThickness, WallHeight, ArenaSize), wallMat);

            // İzometrik kameraya bakan Güney ve Batı duvarları görünmez; yerde kenar şeridi bırakılır
            float edge = EdgeStripWidth;
            HideCameraFacingWall(wallSouth, "Edge_South", arena, new Vector3(-edge / 2f, EdgeStripHeight / 2f, -half - edge / 2f), new Vector3(ArenaSize + edge, EdgeStripHeight, edge), wallMat);
            HideCameraFacingWall(wallWest, "Edge_West", arena, new Vector3(-half - edge / 2f, EdgeStripHeight / 2f, 0f), new Vector3(edge, EdgeStripHeight, ArenaSize), wallMat);

            foreach (Transform child in arena)
            {
                GameObjectUtility.SetStaticEditorFlags(child.gameObject, StaticEditorFlags.BatchingStatic | StaticEditorFlags.ContributeGI);
            }

            // Geliştirici panelinden gerçek düşman doğurulursa yürüyebilsin diye NavMesh hazırlanır
            NavMeshSurface surface = arenaObject.AddComponent<NavMeshSurface>();
            surface.collectObjects = CollectObjects.Children;
            surface.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
            arenaObject.AddComponent<RuntimeNavMeshBaker>();
        }

        // ------------------------------------------------------------------ Hedef mankenleri

        private static void BuildDummies(
            EnemyDefinition dummyDef,
            Material eyeMat,
            Material staticMat,
            Material shieldedMat,
            Material movingMat,
            Material groupMat,
            Material shieldMat)
        {
            Transform parent = new GameObject("HedefMankenleri").transform;

            // 1) Sabit manken x3: yan yana, aralarında 6 kare
            for (int i = -1; i <= 1; i++)
            {
                Vector3 pos = new Vector3(i * StaticSpacing, 0f, -2f);
                CreateDummy($"Manken_Sabit_{i + 2}", parent, pos, Quaternion.Euler(0f, 180f, 0f),
                    TrainingDummyType.Static, dummyDef, staticMat, eyeMat, null);
            }

            // 2) Kalkanlı manken x1: kalkan oyuncunun başlangıç yönüne bakar (mevcut ShieldBearer kullanılır)
            Vector3 shieldedPos = new Vector3(-10f, 0f, -6f);
            Vector3 toPlayer = PlayerSpawnPosition - shieldedPos;
            toPlayer.y = 0f;
            Quaternion facePlayer = toPlayer.sqrMagnitude > 0.0001f
                ? Quaternion.LookRotation(toPlayer.normalized, Vector3.up)
                : Quaternion.Euler(0f, 180f, 0f);
            CreateDummy("Manken_Kalkanli", parent, shieldedPos, facePlayer,
                TrainingDummyType.Shielded, dummyDef, shieldedMat, eyeMat, shieldMat);

            // 3) Hareketli manken x1: sağa sola 6 kare gidip gelir
            CreateDummy("Manken_Hareketli", parent, new Vector3(0f, 0f, 6f), Quaternion.identity,
                TrainingDummyType.Moving, dummyDef, movingMat, eyeMat, null);

            // 4) Grup: 3 manken birbirine 1,5 kare yakın (eşkenar üçgen, kombo ve Seken Zar testi)
            Vector3 groupCenter = new Vector3(10f, 0f, -6f);
            float triHeight = GroupSpacing * Mathf.Sqrt(3f) * 0.5f;
            Vector3[] groupOffsets =
            {
                new Vector3(0f, 0f, triHeight * (2f / 3f)),
                new Vector3(-GroupSpacing * 0.5f, 0f, -triHeight / 3f),
                new Vector3(GroupSpacing * 0.5f, 0f, -triHeight / 3f),
            };
            for (int i = 0; i < groupOffsets.Length; i++)
            {
                CreateDummy($"Manken_Grup_{i + 1}", parent, groupCenter + groupOffsets[i], Quaternion.Euler(0f, 180f, 0f),
                    TrainingDummyType.Group, dummyDef, groupMat, eyeMat, null);
            }
        }

        private static GameObject CreateDummy(
            string name,
            Transform parent,
            Vector3 position,
            Quaternion rotation,
            TrainingDummyType type,
            EnemyDefinition dummyDef,
            Material bodyMat,
            Material eyeMat,
            Material shieldMat)
        {
            GameObject root = new GameObject(name);
            root.transform.SetParent(parent, false);
            root.transform.position = position;
            root.transform.rotation = rotation;

            // NavMeshAgent EnemyController gereksinimi için eklenir ama mankende kapalı tutulur
            NavMeshAgent agent = root.AddComponent<NavMeshAgent>();
            agent.radius = DummyRadius;
            agent.height = DummyHeight;
            agent.baseOffset = 0f;
            agent.enabled = false;

            // Çarpışma kapsülü: Elçi boyutunda (çap 1, boy 2)
            CapsuleCollider col = root.AddComponent<CapsuleCollider>();
            col.center = new Vector3(0f, DummyHeight * 0.5f, 0f);
            col.radius = DummyRadius;
            col.height = DummyHeight;

            // Health, TrainingDummy'den önce eklenir: GetComponentInParent<IDamageable>() ile Seken Zar aynı referansı kullanır
            Health health = root.AddComponent<Health>();
            SerializedObject hso = new SerializedObject(health);
            hso.FindProperty("maxHealth").intValue = dummyDef.maxHealth;
            hso.FindProperty("invulnerabilityAfterHit").floatValue = 0f;
            hso.ApplyModifiedPropertiesWithoutUndo();

            // Görsel: Elçi boyutunda kapsül + bakış yönünü gösteren göz şeridi
            GameObject body = Primitive(PrimitiveType.Capsule, "Body", root.transform, new Vector3(0f, DummyHeight * 0.5f, 0f), Vector3.one, bodyMat);
            Primitive(PrimitiveType.Cube, "Eyes", root.transform, new Vector3(0f, 1.55f, DummyRadius * 0.85f), new Vector3(DummyRadius, 0.12f, 0.12f), eyeMat);

            // Mevcut düşman hedefleme / Seken Zar / kalkan sistemleri EnemyController üzerinden hedef bulur
            EnemyController controller = root.AddComponent<EnemyController>();
            SerializedObject cso = new SerializedObject(controller);
            cso.FindProperty("definition").objectReferenceValue = dummyDef;
            SerializedProperty renderers = cso.FindProperty("bodyRenderers");
            renderers.arraySize = 1;
            renderers.GetArrayElementAtIndex(0).objectReferenceValue = body.GetComponent<Renderer>();
            cso.FindProperty("visualRoot").objectReferenceValue = body.transform;
            cso.ApplyModifiedPropertiesWithoutUndo();

            TrainingDummy dummy = root.AddComponent<TrainingDummy>();
            SerializedObject dso = new SerializedObject(dummy);
            dso.FindProperty("dummyType").enumValueIndex = (int)type;
            dso.FindProperty("patrolDistance").floatValue = MovingPatrolDistance;
            dso.FindProperty("patrolSpeed").floatValue = MovingPatrolSpeed;
            dso.ApplyModifiedPropertiesWithoutUndo();

            // Kalkanlı manken: Kalkanlı Gardiyan ile aynı ShieldBearer bileşenini ve ölçüsünü kullanır
            if (type == TrainingDummyType.Shielded)
            {
                GameObject shield = Primitive(PrimitiveType.Cube, "Shield", root.transform, new Vector3(0f, 1.05f, 0.7f), new Vector3(1.5f, 1.7f, 0.18f), shieldMat);
                ShieldBearer bearer = root.AddComponent<ShieldBearer>();
                SerializedObject bso = new SerializedObject(bearer);
                bso.FindProperty("shield").objectReferenceValue = shield.transform;
                bso.FindProperty("lowerWhileRecovering").boolValue = false;
                bso.ApplyModifiedPropertiesWithoutUndo();
            }

            return root;
        }

        private static void EnsureDummyDefinition()
        {
            EnemyDefinition def = AssetDatabase.LoadAssetAtPath<EnemyDefinition>(DummyDefinitionPath);
            if (def == null)
            {
                def = ScriptableObject.CreateInstance<EnemyDefinition>();
                AssetDatabase.CreateAsset(def, DummyDefinitionPath);
            }

            def.displayName = "Hedef Mankeni";
            def.isBoss = false;
            def.maxHealth = 1000;
            def.movement = EnemyMovementType.Stationary;
            def.moveSpeed = 0f;
            def.turnSpeed = 0f;
            def.staggerResistance = 1f;
            def.attacks = Array.Empty<EnemyAttack>();
            def.deathEffects = Array.Empty<EnemyDeathEffect>();
            def.minCurrency = 0;
            def.maxCurrency = 0;
            def.healthBarHeight = 2.4f;
            EditorUtility.SetDirty(def);
        }

        // ------------------------------------------------------------------ Yardımcılar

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

        private static void HideCameraFacingWall(GameObject wall, string edgeName, Transform parent, Vector3 edgePosition, Vector3 edgeScale, Material material)
        {
            wall.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.ShadowsOnly;
            GameObject edge = Box(edgeName, parent, edgePosition, edgeScale, material);
            Object.DestroyImmediate(edge.GetComponent<Collider>());
            edge.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
        }

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            System.IO.Directory.CreateDirectory(path);
            AssetDatabase.Refresh();
        }
    }
}
