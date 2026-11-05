#if UNITY_EDITOR || DEVELOPMENT_BUILD
using BrokenDice.Player;
using UnityEngine;
using UnityEngine.InputSystem;

namespace BrokenDice.DevTools
{
    /// <summary>
    /// DÜŞMAN sekmesi açıkken düşmanların doğacağı noktayı gösterir.
    /// Fare: imleç panelin dışındayken yerde imleci izler (panelin üstüne gelince son nokta kalır).
    /// Kol: oyuncunun önünde sabit mesafe.
    /// </summary>
    public class DevSpawnCursor : MonoBehaviour
    {
        [SerializeField, Tooltip("Kolda doğma noktasının oyuncudan uzaklığı.")] private float gamepadDistance = 4f;
        [SerializeField, Tooltip("İşaretin çapı.")] private float markerSize = 1.4f;
        [SerializeField] private Color markerColor = new Color(0.95f, 0.76f, 0.31f, 0.7f);

        private Transform marker;
        private Camera cachedCamera;
        private bool hasPoint;

        /// <summary>Düşmanların doğacağı nokta (geçerli değilse oyuncunun önü).</summary>
        public Vector3 Point { get; private set; }

        /// <summary>Panelin üstündeki fare noktayı değiştirmesin diye panel sorgusu.</summary>
        public System.Func<Vector2, bool> IsOverPanel { get; set; }

        /// <summary>İşaret görünsün mü? (DÜŞMAN sekmesi açıkken.)</summary>
        public bool Shown { get; set; }

        private void Awake()
        {
            // Yerde yassı bir silindir: çarpışmasız, gölgesiz
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            go.name = "DevSpawnMarker";
            Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(transform, false);
            go.transform.localScale = new Vector3(markerSize, 0.02f, markerSize);
            Renderer r = go.GetComponent<Renderer>();
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.material.color = markerColor;
            marker = go.transform;
            marker.gameObject.SetActive(false);
        }

        private void Update()
        {
            PlayerRoot player = PlayerRoot.Instance;
            if (!Shown || player == null)
            {
                if (marker.gameObject.activeSelf) marker.gameObject.SetActive(false);
                hasPoint = false;
                return;
            }

            if (BrokenDice.UI.UIInput.UsingGamepad)
            {
                Vector3 forward = player.transform.forward;
                forward.y = 0f;
                Point = player.transform.position + (forward.sqrMagnitude > 0.01f ? forward.normalized : Vector3.forward) * gamepadDistance;
                hasPoint = true;
            }
            else
            {
                UpdateMousePoint(player);
            }

            if (!hasPoint) Point = player.transform.position + player.transform.forward * gamepadDistance;
            if (!marker.gameObject.activeSelf) marker.gameObject.SetActive(true);
            marker.position = Point + Vector3.up * 0.05f;
        }

        private void UpdateMousePoint(PlayerRoot player)
        {
            Mouse mouse = Mouse.current;
            if (mouse == null) return;
            Vector2 screen = mouse.position.ReadValue();
            if (IsOverPanel != null && IsOverPanel(screen)) return; // Panelin üstünde: son nokta kalır

            if (cachedCamera == null || !cachedCamera.isActiveAndEnabled) cachedCamera = Camera.main;
            if (cachedCamera == null) return;

            // Oyuncunun ayak hizasındaki yatay düzlem (PlayerAim ile aynı yöntem)
            Ray ray = cachedCamera.ScreenPointToRay(screen);
            Plane ground = new Plane(Vector3.up, new Vector3(0f, player.transform.position.y, 0f));
            if (!ground.Raycast(ray, out float distance)) return;
            Point = ray.GetPoint(distance);
            hasPoint = true;
        }
    }
}
#endif
