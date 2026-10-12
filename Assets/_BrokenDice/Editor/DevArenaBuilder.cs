using BrokenDice.CameraSystem;
using BrokenDice.Combat;
using BrokenDice.Player;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace BrokenDice.EditorTools
{
    /// <summary>
    /// Geliştirme için gri kutu (greybox) test arenasını ve temel prefabları tek tıkla kurar.
    /// Menü: Broken Dice > Geliştirici > Test Arenası Oluştur
    /// Bu sahne sadece mekanik testi içindir; asıl seviyeler ProBuilder ile elle tasarlanacak.
    /// </summary>
    public static class DevArenaBuilder
    {
        private const string Root = "Assets/_BrokenDice";
        private const string MaterialDir = Root + "/Materials/Greybox";
        private const string PrefabDir = Root + "/Prefabs";
        private const string SceneDir = Root + "/Scenes/Dev";
        private const string ScenePath = SceneDir + "/TestArena.unity";
        private const string PlayerPrefabPath = PrefabDir + "/Player.prefab";

        private const float ArenaSize = 30f;
        private const float WallHeight = 3f;
        private const float WallThickness = 1f;

        [MenuItem("Broken Dice/Geliştirici/Test Arenası Oluştur", priority = 0)]
        public static void BuildTestArena()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            EnsureFolder(MaterialDir);
            EnsureFolder(PrefabDir);
            EnsureFolder(SceneDir);

            // Gri kutu paleti: nötr griler ve tek bir vurgu rengi
            Material floor = GetOrCreateMaterial("GB_Zemin", new Color(0.62f, 0.62f, 0.64f));
            Material wall = GetOrCreateMaterial("GB_Duvar", new Color(0.46f, 0.46f, 0.50f));
            Material cover = GetOrCreateMaterial("GB_Siper", new Color(0.36f, 0.36f, 0.40f));
            Material playerMat = GetOrCreateMaterial("GB_Oyuncu", new Color(0.24f, 0.55f, 0.85f));
            Material accent = GetOrCreateMaterial("GB_Vurgu", new Color(0.95f, 0.76f, 0.31f));

            GameObject playerPrefab = BuildPlayerPrefab(playerMat, accent);

            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);

            BuildArena(floor, wall, cover);

            GameObject player = (GameObject)PrefabUtility.InstantiatePrefab(playerPrefab);
            player.transform.position = new Vector3(0f, 0.05f, -8f);

            SetupCamera(player.transform);

            EditorSceneManager.SaveScene(scene, ScenePath);
            Selection.activeGameObject = player;
            Debug.Log("[Broken Dice] Test arenası kuruldu: " + ScenePath);
        }

        // ------------------------------------------------------------------
        // Oyuncu prefabı
        // ------------------------------------------------------------------

        private static GameObject BuildPlayerPrefab(Material bodyMat, Material accentMat)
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
            Health health = root.AddComponent<Health>();
            PlayerRoot playerRoot = root.AddComponent<PlayerRoot>();

            // Oyuncu canı kalp sayısıdır; vuruştan sonra kısa dokunulmazlık
            SerializedObject hs = new SerializedObject(health);
            hs.FindProperty("maxHealth").intValue = 5;
            hs.FindProperty("invulnerabilityAfterHit").floatValue = 0.6f;
            hs.ApplyModifiedPropertiesWithoutUndo();

            // Gövde (çarpışmayı CharacterController yaptığı için kendi collider'ı silinir)
            GameObject body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            body.name = "Body";
            Object.DestroyImmediate(body.GetComponent<Collider>());
            body.transform.SetParent(root.transform, false);
            body.transform.localPosition = new Vector3(0f, 1f, 0f);
            body.GetComponent<MeshRenderer>().sharedMaterial = bodyMat;

            // Baktığı yönü gösteren küçük kutu
            GameObject facing = GameObject.CreatePrimitive(PrimitiveType.Cube);
            facing.name = "FacingIndicator";
            Object.DestroyImmediate(facing.GetComponent<Collider>());
            facing.transform.SetParent(root.transform, false);
            facing.transform.localPosition = new Vector3(0f, 1.4f, 0.5f);
            facing.transform.localScale = new Vector3(0.25f, 0.25f, 0.5f);
            facing.GetComponent<MeshRenderer>().sharedMaterial = accentMat;

            // Zarın elden çıkacağı nokta
            GameObject throwPoint = new GameObject("ThrowPoint");
            throwPoint.transform.SetParent(root.transform, false);
            throwPoint.transform.localPosition = new Vector3(0f, 1.3f, 0.6f);

            SerializedObject rs = new SerializedObject(playerRoot);
            rs.FindProperty("throwPoint").objectReferenceValue = throwPoint.transform;
            rs.ApplyModifiedPropertiesWithoutUndo();

            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, PlayerPrefabPath);
            Object.DestroyImmediate(root);
            return prefab;
        }

        // ------------------------------------------------------------------
        // Arena
        // ------------------------------------------------------------------

        private static void BuildArena(Material floorMat, Material wallMat, Material coverMat)
        {
            Transform arena = new GameObject("Arena").transform;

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

            // Siperler: zarın sekmesi ve düşmanların dolaşması için
            Vector3 pillar = new Vector3(2f, WallHeight, 2f);
            Box("Pillar_1", arena, new Vector3(-6f, wallY, 4f), pillar, coverMat);
            Box("Pillar_2", arena, new Vector3(6f, wallY, 4f), pillar, coverMat);
            Box("Pillar_3", arena, new Vector3(-6f, wallY, -3f), pillar, coverMat);
            Box("Pillar_4", arena, new Vector3(6f, wallY, -3f), pillar, coverMat);
            Box("LowCover_1", arena, new Vector3(0f, 0.5f, 8f), new Vector3(5f, 1f, 1f), coverMat);
            Box("LowCover_2", arena, new Vector3(-10f, 0.5f, -9f), new Vector3(1f, 1f, 4f), coverMat);
            Box("LowCover_3", arena, new Vector3(10f, 0.5f, -9f), new Vector3(1f, 1f, 4f), coverMat);

            // Statik işaretle (ışık ve ileride NavMesh için)
            foreach (Transform child in arena)
            {
                GameObjectUtility.SetStaticEditorFlags(child.gameObject, StaticEditorFlags.BatchingStatic | StaticEditorFlags.ContributeGI);
            }
        }

        // ------------------------------------------------------------------
        // Kamera
        // ------------------------------------------------------------------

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

        // ------------------------------------------------------------------
        // Yardımcılar
        // ------------------------------------------------------------------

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

        private static Material GetOrCreateMaterial(string name, Color color)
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

            EditorUtility.SetDirty(material);
            return material;
        }

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            System.IO.Directory.CreateDirectory(path);
            AssetDatabase.Refresh();
        }
    }
}
