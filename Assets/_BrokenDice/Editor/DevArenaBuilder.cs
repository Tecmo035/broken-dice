using System.Linq;
using BrokenDice.CameraSystem;
using BrokenDice.Combat;
using BrokenDice.Core;
using BrokenDice.Dice;
using BrokenDice.Enemies;
using BrokenDice.Player;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;

namespace BrokenDice.EditorTools
{
    /// <summary>
    /// Geliştirme için gri kutu (greybox) test arenasını ve oynanış prefablarını tek tıkla kurar.
    /// Menü: Broken Dice > Geliştirici > Test Arenası Oluştur
    ///
    /// Not: Oynanış prefabları (Player, Die, Enemy...) her çalıştırmada yeniden oluşturulur çünkü şimdilik gri kutudur.
    /// UI prefabları ve UI teması ise korunur (görseller kaybolmasın diye).
    /// </summary>
    public static class DevArenaBuilder
    {
        private const string Root = "Assets/_BrokenDice";
        private const string MaterialDir = Root + "/Materials/Greybox";
        private const string PrefabDir = Root + "/Prefabs";
        private const string SceneDir = Root + "/Scenes/Dev";
        private const string ScenePath = SceneDir + "/TestArena.unity";

        private const string PlayerPrefabPath = PrefabDir + "/Player.prefab";
        private const string DiePrefabPath = PrefabDir + "/Dice/Die.prefab";
        private const string CrackedDiePrefabPath = PrefabDir + "/Dice/CrackedDie.prefab";
        private const string CurrencyPrefabPath = PrefabDir + "/Pickups/Currency.prefab";
        private const string ChaserPrefabPath = PrefabDir + "/Enemies/Enemy_Chaser.prefab";

        private const float ArenaSize = 30f;
        private const float WallHeight = 3f;
        private const float WallThickness = 1f;

        [MenuItem("Broken Dice/Geliştirici/Test Arenası Oluştur", priority = 0)]
        public static void BuildTestArena()
        {
            if (!UIBuilder.CheckTextMeshPro()) return;
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            EnsureFolder(MaterialDir);
            EnsureFolder(PrefabDir + "/Dice");
            EnsureFolder(PrefabDir + "/Pickups");
            EnsureFolder(PrefabDir + "/Enemies");
            EnsureFolder(SceneDir);

            // Gri kutu paleti: nötr griler, oyuncuya ait şeyler altın (okunabilirlik kuralı)
            Material floor = GetOrCreateMaterial("GB_Zemin", new Color(0.62f, 0.62f, 0.64f));
            Material wall = GetOrCreateMaterial("GB_Duvar", new Color(0.46f, 0.46f, 0.50f));
            Material cover = GetOrCreateMaterial("GB_Siper", new Color(0.36f, 0.36f, 0.40f));
            Material playerMat = GetOrCreateMaterial("GB_Oyuncu", new Color(0.24f, 0.55f, 0.85f));
            Material accent = GetOrCreateMaterial("GB_Vurgu", new Color(0.95f, 0.76f, 0.31f));
            Material enemyMat = GetOrCreateMaterial("GB_Dusman", new Color(0.62f, 0.22f, 0.20f));
            Material crackedMat = GetOrCreateMaterial("GB_ZarCatlak", new Color(0.55f, 0.20f, 0.15f));
            Material currencyMat = GetOrCreateMaterial("GB_Kirinti", new Color(1f, 0.82f, 0.35f), new Color(1f, 0.7f, 0.2f) * 1.5f);

            // Prefablar (bağımlılık sırasıyla)
            ThrownDie diePrefab = BuildDiePrefab(accent);
            CrackedDiePickup crackedPrefab = BuildCrackedDiePrefab(crackedMat);
            CurrencyPickup currencyPrefab = BuildCurrencyPrefab(currencyMat);
            GameObject chaserPrefab = BuildChaserPrefab(enemyMat, accent, currencyPrefab);
            GameObject playerPrefab = BuildPlayerPrefab(playerMat, accent, diePrefab, crackedPrefab);
            GameObject hudPrefab = UIBuilder.BuildPrefabs(false);

            // Sahne
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);

            BuildArena(floor, wall, cover);

            GameObject player = (GameObject)PrefabUtility.InstantiatePrefab(playerPrefab);
            player.transform.position = new Vector3(0f, 0.05f, -8f);

            SetupCamera(player.transform);
            BuildSpawner(chaserPrefab);

            PrefabUtility.InstantiatePrefab(hudPrefab);
            GameObject eventSystem = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
            eventSystem.transform.SetAsLastSibling();

            EditorSceneManager.SaveScene(scene, ScenePath);
            AddSceneToBuildSettings(ScenePath);

            Selection.activeGameObject = player;
            Debug.Log("[Broken Dice] Test arenası kuruldu: " + ScenePath + "  |  Sol tık: zar at, Space: dash");
        }

        // ------------------------------------------------------------------ Zar prefabları

        private static ThrownDie BuildDiePrefab(Material mat)
        {
            GameObject root = new GameObject("Die");
            GameObject visual = Primitive(PrimitiveType.Cube, "Visual", root.transform, Vector3.zero, Vector3.one * 0.45f, mat);

            ThrownDie die = root.AddComponent<ThrownDie>();
            Wire(die, "visual", visual.transform);

            return Save(root, DiePrefabPath).GetComponent<ThrownDie>();
        }

        private static CrackedDiePickup BuildCrackedDiePrefab(Material mat)
        {
            GameObject root = new GameObject("CrackedDie");
            GameObject visual = Primitive(PrimitiveType.Cube, "Visual", root.transform, Vector3.zero, Vector3.one * 0.38f, mat);
            visual.transform.localRotation = Quaternion.Euler(18f, 35f, 12f);

            CrackedDiePickup pickup = root.AddComponent<CrackedDiePickup>();
            Wire(pickup, "visual", visual.transform);

            return Save(root, CrackedDiePrefabPath).GetComponent<CrackedDiePickup>();
        }

        private static CurrencyPickup BuildCurrencyPrefab(Material mat)
        {
            GameObject root = new GameObject("Currency");
            GameObject visual = Primitive(PrimitiveType.Cube, "Visual", root.transform, Vector3.zero, Vector3.one * 0.2f, mat);
            visual.transform.localRotation = Quaternion.Euler(45f, 0f, 45f);

            CurrencyPickup pickup = root.AddComponent<CurrencyPickup>();
            Wire(pickup, "visual", visual.transform);

            return Save(root, CurrencyPrefabPath).GetComponent<CurrencyPickup>();
        }

        // ------------------------------------------------------------------ Düşman

        private static GameObject BuildChaserPrefab(Material bodyMat, Material eyeMat, CurrencyPickup currency)
        {
            GameObject root = new GameObject("Enemy_Chaser");

            NavMeshAgent agent = root.AddComponent<NavMeshAgent>();
            agent.radius = 0.45f;
            agent.height = 2f;
            agent.stoppingDistance = 1.2f;
            agent.acceleration = 40f;
            agent.angularSpeed = 720f;

            CapsuleCollider col = root.AddComponent<CapsuleCollider>();
            col.center = new Vector3(0f, 1f, 0f);
            col.height = 2f;
            col.radius = 0.45f;

            Health health = root.AddComponent<Health>();
            SetInt(health, "maxHealth", 40);

            GameObject body = Primitive(PrimitiveType.Capsule, "Body", root.transform, new Vector3(0f, 1f, 0f), new Vector3(0.9f, 1f, 0.9f), bodyMat);
            Primitive(PrimitiveType.Cube, "Eyes", root.transform, new Vector3(0f, 1.55f, 0.4f), new Vector3(0.5f, 0.12f, 0.12f), eyeMat);

            EnemyChaser chaser = root.AddComponent<EnemyChaser>();
            Wire(chaser, "currencyPrefab", currency);
            SerializedObject so = new SerializedObject(chaser);
            SerializedProperty renderers = so.FindProperty("bodyRenderers");
            renderers.arraySize = 1;
            renderers.GetArrayElementAtIndex(0).objectReferenceValue = body.GetComponent<Renderer>();
            so.ApplyModifiedPropertiesWithoutUndo();

            return Save(root, ChaserPrefabPath);
        }

        // ------------------------------------------------------------------ Oyuncu

        private static GameObject BuildPlayerPrefab(Material bodyMat, Material accentMat, ThrownDie diePrefab, CrackedDiePickup crackedPrefab)
        {
            // Kök nesnenin pivotu ayak hizasında
            GameObject root = new GameObject("Player");
            root.tag = "Player";

            CharacterController cc = root.AddComponent<CharacterController>();
            cc.height = 2f;
            cc.radius = 0.5f;
            cc.center = new Vector3(0f, 1f, 0f);

            root.AddComponent<PlayerInputReader>();
            root.AddComponent<PlayerAim>();
            root.AddComponent<PlayerMotor>();
            root.AddComponent<CombatModifiers>();
            DiceHand hand = root.AddComponent<DiceHand>();
            PlayerRoot playerRoot = root.AddComponent<PlayerRoot>();
            root.AddComponent<PlayerDiceAttack>();

            Wire(hand, "diePrefab", diePrefab);
            Wire(hand, "crackedDiePrefab", crackedPrefab);

            // Gövde (çarpışmayı CharacterController yaptığı için kendi collider'ı silinir)
            Primitive(PrimitiveType.Capsule, "Body", root.transform, new Vector3(0f, 1f, 0f), Vector3.one, bodyMat);
            Primitive(PrimitiveType.Cube, "FacingIndicator", root.transform, new Vector3(0f, 1.4f, 0.5f), new Vector3(0.25f, 0.25f, 0.5f), accentMat);

            // Zarın elden çıkacağı nokta
            GameObject throwPoint = new GameObject("ThrowPoint");
            throwPoint.transform.SetParent(root.transform, false);
            throwPoint.transform.localPosition = new Vector3(0f, 1.3f, 0.6f);
            Wire(playerRoot, "throwPoint", throwPoint.transform);

            return Save(root, PlayerPrefabPath);
        }

        // ------------------------------------------------------------------ Arena

        private static void BuildArena(Material floorMat, Material wallMat, Material coverMat)
        {
            GameObject arenaObject = new GameObject("Arena");
            Transform arena = arenaObject.transform;

            float half = ArenaSize / 2f;
            float wallY = WallHeight / 2f;
            float wallLength = ArenaSize + WallThickness * 2f;

            // Zemin: üst yüzeyi y = 0
            Box("Floor", arena, new Vector3(0f, -0.5f, 0f), new Vector3(ArenaSize, 1f, ArenaSize), floorMat);

            // Dört duvar
            Box("Wall_North", arena, new Vector3(0f, wallY, half + WallThickness / 2f), new Vector3(wallLength, WallHeight, WallThickness), wallMat);
            Box("Wall_South", arena, new Vector3(0f, wallY, -half - WallThickness / 2f), new Vector3(wallLength, WallHeight, WallThickness), wallMat);
            Box("Wall_East", arena, new Vector3(half + WallThickness / 2f, wallY, 0f), new Vector3(WallThickness, WallHeight, ArenaSize), wallMat);
            Box("Wall_West", arena, new Vector3(-half - WallThickness / 2f, wallY, 0f), new Vector3(WallThickness, WallHeight, ArenaSize), wallMat);

            // Sütunlar zarı durdurur; alçak siperlerin üstünden zar geçer ama düşman geçemez
            Vector3 pillar = new Vector3(2f, WallHeight, 2f);
            Box("Pillar_1", arena, new Vector3(-6f, wallY, 4f), pillar, coverMat);
            Box("Pillar_2", arena, new Vector3(6f, wallY, 4f), pillar, coverMat);
            Box("Pillar_3", arena, new Vector3(-6f, wallY, -3f), pillar, coverMat);
            Box("Pillar_4", arena, new Vector3(6f, wallY, -3f), pillar, coverMat);
            Box("LowCover_1", arena, new Vector3(0f, 0.5f, 8f), new Vector3(5f, 1f, 1f), coverMat);
            Box("LowCover_2", arena, new Vector3(-10f, 0.5f, -9f), new Vector3(1f, 1f, 4f), coverMat);
            Box("LowCover_3", arena, new Vector3(10f, 0.5f, -9f), new Vector3(1f, 1f, 4f), coverMat);

            foreach (Transform child in arena)
            {
                GameObjectUtility.SetStaticEditorFlags(child.gameObject, StaticEditorFlags.BatchingStatic | StaticEditorFlags.ContributeGI);
            }

            // NavMesh oyun başlarken arenanın collider'larından pişirilir
            NavMeshSurface surface = arenaObject.AddComponent<NavMeshSurface>();
            surface.collectObjects = CollectObjects.Children;
            surface.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
            arenaObject.AddComponent<RuntimeNavMeshBaker>();
        }

        private static void BuildSpawner(GameObject enemyPrefab)
        {
            GameObject spawner = new GameObject("DevEnemySpawner");
            Vector3[] points =
            {
                new Vector3(-11f, 0f, 11f), new Vector3(11f, 0f, 11f),
                new Vector3(-11f, 0f, 0f), new Vector3(11f, 0f, 0f),
                new Vector3(0f, 0f, 12f),
            };
            for (int i = 0; i < points.Length; i++)
            {
                GameObject p = new GameObject("SpawnPoint_" + (i + 1));
                p.transform.SetParent(spawner.transform, false);
                p.transform.position = points[i];
            }

            DevEnemySpawner component = spawner.AddComponent<DevEnemySpawner>();
            Wire(component, "enemyPrefab", enemyPrefab);
        }

        // ------------------------------------------------------------------ Kamera

        private static void SetupCamera(Transform target)
        {
            Camera cam = Camera.main;
            if (cam == null)
            {
                GameObject go = new GameObject("Main Camera");
                go.tag = "MainCamera";
                cam = go.AddComponent<Camera>();
                go.AddComponent<AudioListener>();
            }

            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.12f, 0.12f, 0.14f);
            cam.nearClipPlane = 0.3f;
            cam.farClipPlane = 200f;

            IsometricCameraRig rig = cam.GetComponent<IsometricCameraRig>();
            if (rig == null) rig = cam.gameObject.AddComponent<IsometricCameraRig>();

            rig.SetTarget(target);
            rig.SnapToTarget();
            EditorUtility.SetDirty(rig);
            EditorUtility.SetDirty(cam);
        }

        // ------------------------------------------------------------------ Yardımcılar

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

        private static GameObject Save(GameObject root, string path)
        {
            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
            Object.DestroyImmediate(root);
            return prefab;
        }

        private static void Wire(Object target, string property, Object value)
        {
            SerializedObject so = new SerializedObject(target);
            so.FindProperty(property).objectReferenceValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void SetInt(Object target, string property, int value)
        {
            SerializedObject so = new SerializedObject(target);
            so.FindProperty(property).intValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static Material GetOrCreateMaterial(string name, Color color, Color? emission = null)
        {
            string path = MaterialDir + "/" + name + ".mat";
            Material material = AssetDatabase.LoadAssetAtPath<Material>(path);

            if (material == null)
            {
                Shader shader = Shader.Find("Universal Render Pipeline/Lit");
                if (shader == null) shader = Shader.Find("Standard");
                material = new Material(shader);
                AssetDatabase.CreateAsset(material, path);
            }

            if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", color);
            if (material.HasProperty("_Color")) material.SetColor("_Color", color);
            if (material.HasProperty("_Smoothness")) material.SetFloat("_Smoothness", 0.15f);

            if (emission.HasValue && material.HasProperty("_EmissionColor"))
            {
                material.EnableKeyword("_EMISSION");
                material.SetColor("_EmissionColor", emission.Value);
                material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            }

            EditorUtility.SetDirty(material);
            return material;
        }

        private static void AddSceneToBuildSettings(string path)
        {
            var scenes = EditorBuildSettings.scenes.ToList();
            if (scenes.Any(s => s.path == path)) return;
            scenes.Add(new EditorBuildSettingsScene(path, true));
            EditorBuildSettings.scenes = scenes.ToArray();
        }

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            System.IO.Directory.CreateDirectory(path);
            AssetDatabase.Refresh();
        }
    }
}
