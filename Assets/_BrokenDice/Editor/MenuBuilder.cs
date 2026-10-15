using System.Collections.Generic;
using System.Linq;
using BrokenDice.Sanctuary;
using BrokenDice.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;

namespace BrokenDice.EditorTools
{
    /// <summary>
    /// Ana menü sahnesini kurar ve Build Settings sırasını düzenler: MainMenu → Sanctuary → diğerleri.
    /// Menü: Broken Dice > Geliştirici > Ana Menü Oluştur
    /// </summary>
    public static class MenuBuilder
    {
        private const string Root = "Assets/_BrokenDice";
        public const string MainMenuPath = Root + "/Scenes/MainMenu.unity";
        public const string SanctuaryPath = Root + "/Scenes/Sanctuary.unity";

        [MenuItem("Broken Dice/Geliştirici/Ana Menü Oluştur", priority = 3)]
        public static void BuildMainMenu()
        {
            if (!UIBuilder.CheckTextMeshPro()) return;
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            UIBuilder.EnsureTheme();

            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);

            Camera cam = Camera.main;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.03f, 0.03f, 0.06f);
            cam.transform.position = new Vector3(0f, 1.5f, -7f);
            cam.transform.rotation = Quaternion.Euler(8f, 0f, 0f);

            // Arka planda yavaşça dönen tanrının zarı
            Material accent = DevArenaBuilder.GetOrCreateMaterial("GB_Vurgu", new Color(0.95f, 0.76f, 0.31f));
            GameObject die = GameObject.CreatePrimitive(PrimitiveType.Cube);
            die.name = "GodsDie";
            Object.DestroyImmediate(die.GetComponent<Collider>());
            die.transform.position = new Vector3(3.2f, 1.2f, 0f);
            die.transform.localScale = Vector3.one * 1.6f;
            die.transform.rotation = Quaternion.Euler(30f, 45f, 15f);
            die.GetComponent<MeshRenderer>().sharedMaterial = accent;
            Billboard spin = die.AddComponent<Billboard>();
            SerializedObject so = new SerializedObject(spin);
            so.FindProperty("faceCamera").boolValue = false;
            so.FindProperty("spin").vector3Value = new Vector3(8f, 18f, 5f);
            so.FindProperty("bobAmount").floatValue = 0.15f;
            so.ApplyModifiedPropertiesWithoutUndo();

            new GameObject("MainMenu").AddComponent<MainMenu>();
            new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));

            EditorSceneManager.SaveScene(scene, MainMenuPath);
            ArrangeBuildOrder();
            Debug.Log("[Broken Dice] Ana menü kuruldu: " + MainMenuPath + "  |  Build Settings sırası: MainMenu → Sanctuary → TestDungeon");
        }

        /// <summary>Build Settings: MainMenu ilk, Sanctuary ikinci; diğer sahneler sırasını korur.</summary>
        public static void ArrangeBuildOrder()
        {
            List<EditorBuildSettingsScene> scenes = EditorBuildSettings.scenes.ToList();
            List<EditorBuildSettingsScene> ordered = new List<EditorBuildSettingsScene>();

            void Take(string path)
            {
                if (!System.IO.File.Exists(path)) return;
                scenes.RemoveAll(s => s.path == path);
                ordered.Add(new EditorBuildSettingsScene(path, true));
            }

            Take(MainMenuPath);
            Take(SanctuaryPath);
            ordered.AddRange(scenes);
            EditorBuildSettings.scenes = ordered.ToArray();
        }
    }
}
