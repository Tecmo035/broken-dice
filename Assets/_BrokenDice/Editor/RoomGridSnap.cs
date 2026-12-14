using System.Collections.Generic;
using BrokenDice.Rooms;
using UnityEditor;
using UnityEngine;

namespace BrokenDice.EditorTools
{
    /// <summary>
    /// Elle oda tasarımı için modüler parçaları 1 birimlik ızgaraya oturtur.
    /// - Broken Dice > Oda > Seçimi Izgaraya Oturt (Ctrl+Alt+G): seçili parçalar oturtulur.
    /// - Broken Dice > Oda > Otomatik Izgara: açıkken bir odanın (Room) içindeki parça sürüklenip bırakılınca kendiliğinden oturur.
    /// Oturtma: Y dönüşü 90°'nin katına yuvarlanır, sonra parçanın görünen sınırlarının sol-alt köşesi (X ve Z) tam sayıya kaydırılır.
    /// Böylece 1, 2, 3... birimlik parçalar hücre çizgilerine tam oturur. Yükseklik (Y) değişmez.
    /// </summary>
    public static class RoomGridSnap
    {
        private const string AutoPrefKey = "BrokenDice.RoomGridSnap.Auto";
        private const string AutoMenu = "Broken Dice/Oda/Otomatik Izgara";
        private const float Cell = 1f;

        private static bool Auto
        {
            get => EditorPrefs.GetBool(AutoPrefKey, false);
            set => EditorPrefs.SetBool(AutoPrefKey, value);
        }

        [InitializeOnLoadMethod]
        private static void Init()
        {
            SceneView.duringSceneGui -= OnSceneGui;
            SceneView.duringSceneGui += OnSceneGui;
        }

        [MenuItem("Broken Dice/Oda/Seçimi Izgaraya Oturt %&g", priority = 52)]
        public static void SnapSelection()
        {
            int n = SnapAll(Selection.transforms, false);
            Debug.Log($"[Broken Dice] Izgaraya oturtuldu: {n} parça.");
        }

        [MenuItem("Broken Dice/Oda/Seçimi Izgaraya Oturt %&g", true)]
        private static bool SnapSelectionEnabled() => Selection.transforms.Length > 0;

        [MenuItem(AutoMenu, priority = 53)]
        private static void ToggleAuto()
        {
            Auto = !Auto;
            Debug.Log("[Broken Dice] Otomatik ızgara " + (Auto ? "açık: odadaki parçalar bırakılınca 1 birime oturur." : "kapalı."));
        }

        [MenuItem(AutoMenu, true)]
        private static bool ToggleAutoValidate()
        {
            Menu.SetChecked(AutoMenu, Auto);
            return true;
        }

        // Sürükleme bitince (fare bırakılınca) seçili oda parçaları oturtulur
        private static void OnSceneGui(SceneView view)
        {
            if (!Auto) return;
            Event e = Event.current;
            if (e == null || e.rawType != EventType.MouseUp || e.button != 0) return;
            if (Selection.transforms.Length == 0) return;
            SnapAll(Selection.transforms, true);
        }

        /// <summary>Verilen parçaları oturtur. onlyInsideRoom: sadece bir Room'un altındaki (oda kökü hariç) parçalar. Oturan sayısını döndürür.</summary>
        public static int SnapAll(IEnumerable<Transform> targets, bool onlyInsideRoom)
        {
            int count = 0;
            foreach (Transform t in targets)
            {
                if (t == null) continue;
                if (onlyInsideRoom)
                {
                    Room room = t.GetComponentInParent<Room>(true);
                    if (room == null || room.transform == t) continue;
                }
                if (Snap(t)) count++;
            }
            return count;
        }

        /// <summary>Tek parçayı oturtur. Değiştiyse true.</summary>
        public static bool Snap(Transform t)
        {
            Vector3 euler = t.eulerAngles;
            float snappedY = Mathf.Round(euler.y / 90f) * 90f;
            Quaternion rotation = Quaternion.Euler(euler.x, snappedY, euler.z);
            bool rotate = Quaternion.Angle(rotation, t.rotation) > 0.01f;

            Undo.RecordObject(t, "Izgaraya oturt");
            if (rotate) t.rotation = rotation;

            Vector3 delta;
            if (TryGetBounds(t, out Bounds b))
            {
                delta = new Vector3(SnapOffset(b.min.x), 0f, SnapOffset(b.min.z));
            }
            else
            {
                // Görünen parça yoksa (boş nesne, doğma noktası) merkez hücre ortasına değil köşeye oturur
                Vector3 p = t.position;
                delta = new Vector3(SnapOffset(p.x), 0f, SnapOffset(p.z));
            }

            bool move = delta.sqrMagnitude > 1e-8f;
            if (move) t.position += delta;
            return rotate || move;
        }

        private static float SnapOffset(float v) => Mathf.Round(v / Cell) * Cell - v;

        private static bool TryGetBounds(Transform t, out Bounds bounds)
        {
            bounds = default;
            bool found = false;
            foreach (Renderer r in t.GetComponentsInChildren<Renderer>(true))
            {
                // Parçacık ve yazı gibi boyutu anlamsız olanlar sayılmaz
                if (!(r is MeshRenderer) && !(r is SkinnedMeshRenderer)) continue;
                if (!found) { bounds = r.bounds; found = true; }
                else bounds.Encapsulate(r.bounds);
            }
            return found;
        }
    }
}
