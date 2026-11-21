using System.Linq;
using BrokenDice.CameraSystem;
using BrokenDice.Combat;
using BrokenDice.Core;
using BrokenDice.Dice;
using BrokenDice.Enemies;
using BrokenDice.Player;
using BrokenDice.VFX;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.EventSystems;
using UnityEngine.Rendering;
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

        private const float ArenaSize = 30f;
        private const float WallHeight = 3f;
        private const float WallThickness = 1f;
        /// <summary>Görünmeyen Güney/Batı duvarlarının yerine zemine konan kenar şeridinin yüksekliği ve genişliği.</summary>
        private const float EdgeStripHeight = 0.1f;
        private const float EdgeStripWidth = 0.3f;

        /// <summary>Test sahnelerinin ortak kullandığı prefab ve materyaller.</summary>
        internal struct CoreAssets
        {
            public GameObject player;
            public GameObject hud;
            public GameObject[] enemies;
            public Material floor, wall, cover, accent;
        }

        /// <summary>Oyuncu, zar, düşman ve UI prefablarını kurar (her iki test sahnesi de kullanır).</summary>
        internal static CoreAssets BuildCoreAssets()
        {
            EnsureFolder(MaterialDir);
            EnsureFolder(PrefabDir + "/Dice");
            EnsureFolder(PrefabDir + "/Pickups");
            EnsureFolder(PrefabDir + "/Enemies");
            EnsureFolder(SceneDir);

            // Gri kutu paleti: nötr griler, oyuncuya ait şeyler altın (okunabilirlik kuralı)
            CoreAssets core = new CoreAssets
            {
                floor = GetOrCreateMaterial("GB_Zemin", new Color(0.62f, 0.62f, 0.64f)),
                wall = GetOrCreateMaterial("GB_Duvar", new Color(0.46f, 0.46f, 0.50f)),
                cover = GetOrCreateMaterial("GB_Siper", new Color(0.36f, 0.36f, 0.40f)),
                accent = GetOrCreateMaterial("GB_Vurgu", new Color(0.95f, 0.76f, 0.31f)),
            };
            Material playerMat = GetOrCreateMaterial("GB_Oyuncu", new Color(0.24f, 0.55f, 0.85f));
            Material crackedMat = GetOrCreateMaterial("GB_ZarCatlak", new Color(0.55f, 0.20f, 0.15f));
            Material currencyMat = GetOrCreateMaterial("GB_Kirinti", new Color(1f, 0.82f, 0.35f), new Color(1f, 0.7f, 0.2f) * 1.5f);

            // Zar görsel ve efekt kütüphaneleri: prefablar yeniden üretilse de bağlantılar korunur
            DiceVisualLibrary diceLibrary = DiceVisualBuilder.EnsureLibrary();
            VfxLibrary vfxLibrary = VfxBuilder.EnsureLibrary();
            Material trailMaterial = VfxBuilder.EnsureTrailMaterial();

            // Prefablar (bağımlılık sırasıyla)
            ThrownDie diePrefab = BuildDiePrefab(core.accent, diceLibrary, vfxLibrary, trailMaterial);
            CrackedDiePickup crackedPrefab = BuildCrackedDiePrefab(crackedMat, diceLibrary, vfxLibrary);
            CurrencyPickup currencyPrefab = BuildCurrencyPrefab(currencyMat);
            core.enemies = EnemyBuilder.BuildAll(currencyPrefab, core.accent);
            core.player = BuildPlayerPrefab(playerMat, core.accent, diePrefab, crackedPrefab, vfxLibrary);
            core.hud = UIBuilder.BuildPrefabs(false);
            BoonBuilder.EnsureBoons();
            return core;
        }

        /// <summary>Kamera, HUD ve EventSystem'i açık sahneye ekler.</summary>
        internal static void AddCameraAndUI(Transform target, GameObject hudPrefab)
        {
            SetupCamera(target);
            PrefabUtility.InstantiatePrefab(hudPrefab);
            GameObject eventSystem = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
            eventSystem.transform.SetAsLastSibling();
        }

        [MenuItem("Broken Dice/Geliştirici/Test Arenası Oluştur", priority = 0)]
        public static void BuildTestArena()
        {
            if (!UIBuilder.CheckTextMeshPro()) return;
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            CoreAssets core = BuildCoreAssets();

            // Sahne
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);

            BuildArena(core.floor, core.wall, core.cover);

            GameObject player = (GameObject)PrefabUtility.InstantiatePrefab(core.player);
            player.transform.position = new Vector3(0f, 0.05f, -8f);

            AddCameraAndUI(player.transform, core.hud);
            BuildWaveSpawner(EnemyBuilder.BuildTestEncounter(core.enemies));

            EditorSceneManager.SaveScene(scene, ScenePath);
            AddSceneToBuildSettings(ScenePath);

            Selection.activeGameObject = player;
            Debug.Log("[Broken Dice] Test arenası kuruldu: " + ScenePath + "  |  Sol tık: zar at, Space: dash");
        }

        // ------------------------------------------------------------------ Zar prefabları

        private static ThrownDie BuildDiePrefab(Material mat, DiceVisualLibrary diceLibrary, VfxLibrary vfxLibrary, Material trailMaterial)
        {
            GameObject root = new GameObject("Die");
            GameObject visual = new GameObject("Visual");
            visual.transform.SetParent(root.transform, false);
            GameObject fallback = Primitive(PrimitiveType.Cube, "FallbackCube", visual.transform, Vector3.zero, Vector3.one * 0.45f, mat);

            ThrownDie die = root.AddComponent<ThrownDie>();
            Wire(die, "visual", visual.transform);
            Wire(die, "fallbackVisual", fallback);
            Wire(die, "visualLibrary", diceLibrary);

            TrailRenderer trail = root.AddComponent<TrailRenderer>();
            VfxBuilder.ConfigureFlightTrail(trail, trailMaterial);

            DieVfx dieVfx = root.AddComponent<DieVfx>();
            Wire(dieVfx, "die", die);
            Wire(dieVfx, "vfxLibrary", vfxLibrary);
            Wire(dieVfx, "flightTrail", trail);

            return Save(root, DiePrefabPath).GetComponent<ThrownDie>();
        }

        private static CrackedDiePickup BuildCrackedDiePrefab(Material mat, DiceVisualLibrary diceLibrary, VfxLibrary vfxLibrary)
        {
            GameObject root = new GameObject("CrackedDie");
            GameObject visual = new GameObject("Visual");
            visual.transform.SetParent(root.transform, false);
            visual.transform.localRotation = Quaternion.Euler(18f, 35f, 12f);
            GameObject fallback = Primitive(PrimitiveType.Cube, "FallbackCube", visual.transform, Vector3.zero, Vector3.one * 0.38f, mat);

            CrackedDiePickup pickup = root.AddComponent<CrackedDiePickup>();
            Wire(pickup, "visual", visual.transform);
            Wire(pickup, "fallbackVisual", fallback);
            Wire(pickup, "visualLibrary", diceLibrary);

            CrackedDieVfx crackedVfx = root.AddComponent<CrackedDieVfx>();
            Wire(crackedVfx, "pickup", pickup);
            Wire(crackedVfx, "vfxLibrary", vfxLibrary);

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

        // ------------------------------------------------------------------ Oyuncu

        private static GameObject BuildPlayerPrefab(Material bodyMat, Material accentMat, ThrownDie diePrefab, CrackedDiePickup crackedPrefab, VfxLibrary vfxLibrary)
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
            DiceHandVfx handVfx = root.AddComponent<DiceHandVfx>();
            root.AddComponent<BrokenDice.Boons.BoonInventory>();
            PlayerRoot playerRoot = root.AddComponent<PlayerRoot>();
            root.AddComponent<PlayerDiceAttack>();

            Wire(hand, "diePrefab", diePrefab);
            Wire(hand, "crackedDiePrefab", crackedPrefab);
            Wire(handVfx, "diceHand", hand);
            Wire(handVfx, "vfxLibrary", vfxLibrary);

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
            GameObject wallSouth = Box("Wall_South", arena, new Vector3(0f, wallY, -half - WallThickness / 2f), new Vector3(wallLength, WallHeight, WallThickness), wallMat);
            Box("Wall_East", arena, new Vector3(half + WallThickness / 2f, wallY, 0f), new Vector3(WallThickness, WallHeight, ArenaSize), wallMat);
            GameObject wallWest = Box("Wall_West", arena, new Vector3(-half - WallThickness / 2f, wallY, 0f), new Vector3(WallThickness, WallHeight, ArenaSize), wallMat);

            // Kameraya bakan iki duvar: görünmez, yerine zeminde kenar şeridi (güney şeridi güneybatı köşesini de kapatır)
            float edge = EdgeStripWidth;
            HideCameraFacingWall(wallSouth, "Edge_South", arena, new Vector3(-edge / 2f, EdgeStripHeight / 2f, -half - edge / 2f), new Vector3(ArenaSize + edge, EdgeStripHeight, edge), wallMat);
            HideCameraFacingWall(wallWest, "Edge_West", arena, new Vector3(-half - edge / 2f, EdgeStripHeight / 2f, 0f), new Vector3(edge, EdgeStripHeight, ArenaSize), wallMat);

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

        private static void BuildWaveSpawner(EncounterDefinition encounter)
        {
            GameObject spawner = new GameObject("WaveSpawner");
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

            // Test arenasında dalgalar bitince baştan başlar
            WaveSpawner component = spawner.AddComponent<WaveSpawner>();
            SerializedObject so = new SerializedObject(component);
            so.FindProperty("encounter").objectReferenceValue = encounter;
            so.FindProperty("loopForTesting").boolValue = true;
            so.ApplyModifiedPropertiesWithoutUndo();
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

        internal static Material GetOrCreateMaterial(string name, Color color, Color? emission = null)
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

        internal static void AddSceneToBuildSettings(string path)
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
