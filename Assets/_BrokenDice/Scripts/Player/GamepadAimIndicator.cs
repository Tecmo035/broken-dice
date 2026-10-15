using BrokenDice.Dice;
using UnityEngine;

namespace BrokenDice.Player
{
    /// <summary>
    /// Sadece kol kullanılırken görünen iki yer göstergesi:
    /// - Nişan oku: karakterin önünde, zarın gideceği yönü gösterir.
    /// - Hedef halkası: nişan yardımının seçtiği düşmanın altında atar.
    /// Çizgiler kodla oluşturulur (prefab gerekmez). Görünüş ileride tema ile değiştirilebilir.
    /// </summary>
    [RequireComponent(typeof(PlayerAim))]
    public class GamepadAimIndicator : MonoBehaviour
    {
        [Header("Nişan oku")]
        [SerializeField] private Color arrowColor = new Color(1f, 0.92f, 0.7f, 0.75f);
        [SerializeField, Tooltip("Elde zar yokken okun rengi.")] private Color arrowEmptyColor = new Color(1f, 1f, 1f, 0.2f);
        [SerializeField, Tooltip("Okun karakterden başladığı mesafe.")] private float arrowStart = 0.9f;
        [SerializeField, Tooltip("Okun uzunluğu.")] private float arrowLength = 1.6f;
        [SerializeField, Tooltip("Ok başının genişliği.")] private float arrowHeadSize = 0.45f;
        [SerializeField] private float arrowWidth = 0.08f;

        [Header("Hedef halkası")]
        [SerializeField] private Color ringColor = new Color(0.88f, 0.7f, 0.29f, 0.9f);
        [SerializeField] private float ringRadius = 0.85f;
        [SerializeField] private float ringWidth = 0.07f;
        [SerializeField, Tooltip("Atma hızı.")] private float ringPulseSpeed = 6f;
        [SerializeField, Tooltip("Atma miktarı (yarıçapa oranla).")] private float ringPulseAmount = 0.08f;

        [SerializeField, Tooltip("Zeminden yükseklik (z-fighting önlemek için).")] private float groundOffset = 0.06f;

        private const int RingSegments = 40;

        private PlayerAim aim;
        private PlayerInputReader input;
        private DiceHand hand;
        private LineRenderer shaft;
        private LineRenderer head;
        private LineRenderer ring;
        private Transform root;

        private void Awake()
        {
            aim = GetComponent<PlayerAim>();
            input = GetComponent<PlayerInputReader>();
            hand = GetComponent<DiceHand>();

            // Oyuncunun dönüşünden etkilenmesin diye ayrı bir kök
            root = new GameObject("Kol Nişan Göstergeleri").transform;
            Material material = CreateMaterial();
            shaft = CreateLine("Ok Gövdesi", material, 2, false, arrowWidth);
            head = CreateLine("Ok Başı", material, 3, false, arrowWidth);
            ring = CreateLine("Hedef Halkası", material, RingSegments, true, ringWidth);
        }

        private void OnDestroy()
        {
            if (root != null) Destroy(root.gameObject);
        }

        private void LateUpdate()
        {
            bool show = input.UsingGamepad && !input.Locked && Time.timeScale > 0f && (hand == null || hand.IsAlive);
            UpdateArrow(show);
            UpdateRing(show);
        }

        private void UpdateArrow(bool show)
        {
            shaft.enabled = head.enabled = show;
            if (!show) return;

            Vector3 dir = aim.AimDirection;
            dir.y = 0f;
            if (dir.sqrMagnitude < 0.0001f) dir = transform.forward;
            dir.Normalize();
            Vector3 side = Vector3.Cross(Vector3.up, dir);

            Vector3 basePos = transform.position + Vector3.up * groundOffset;
            Vector3 a = basePos + dir * arrowStart;
            Vector3 b = basePos + dir * (arrowStart + arrowLength);

            shaft.SetPosition(0, a);
            shaft.SetPosition(1, b);
            head.SetPosition(0, b - dir * arrowHeadSize + side * arrowHeadSize);
            head.SetPosition(1, b);
            head.SetPosition(2, b - dir * arrowHeadSize - side * arrowHeadSize);

            // Elde zar yoksa ok soluklaşır: oyuncu atamayacağını anlasın
            bool hasDie = hand == null || hand.InHandCount > 0;
            Color c = hasDie ? arrowColor : arrowEmptyColor;
            shaft.startColor = shaft.endColor = head.startColor = head.endColor = c;
        }

        private void UpdateRing(bool show)
        {
            Transform target = aim.TargetTransform;
            ring.enabled = show && target != null;
            if (!ring.enabled) return;

            float radius = ringRadius * (1f + Mathf.Sin(Time.time * ringPulseSpeed) * ringPulseAmount);
            Vector3 center = new Vector3(target.position.x, transform.position.y + groundOffset, target.position.z);
            for (int i = 0; i < RingSegments; i++)
            {
                float t = i / (float)RingSegments * Mathf.PI * 2f;
                ring.SetPosition(i, center + new Vector3(Mathf.Cos(t), 0f, Mathf.Sin(t)) * radius);
            }
            ring.startColor = ring.endColor = ringColor;
        }

        private LineRenderer CreateLine(string name, Material material, int points, bool loop, float width)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(root, false);
            LineRenderer line = go.AddComponent<LineRenderer>();
            line.sharedMaterial = material;
            line.positionCount = points;
            line.loop = loop;
            line.useWorldSpace = true;
            line.widthMultiplier = width;
            line.numCapVertices = 2;
            line.numCornerVertices = 2;
            line.alignment = LineAlignment.TransformZ;
            line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            line.receiveShadows = false;
            // Zemine yatık çizgi: TransformZ hizası için nesne aşağı bakar
            go.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            line.enabled = false;
            return line;
        }

        private static Material CreateMaterial()
        {
            Shader shader = Shader.Find("Sprites/Default");
            if (shader == null) shader = Shader.Find("Universal Render Pipeline/Unlit");
            Material m = new Material(shader) { name = "Kol Nişan Çizgisi" };
            return m;
        }
    }
}
