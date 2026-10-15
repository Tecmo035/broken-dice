using BrokenDice.Player;
using UnityEngine;
using UnityEngine.UI;

namespace BrokenDice.UI
{
    /// <summary>
    /// Dash hakları göstergesi: zar panelinin altında küçük karolar. Dolu hak parlak, dolan hak yavaşça doluyor.
    /// Görünüş UITheme'den gelir (DiceInHand dolu, DiceSlotEmpty boş). Prefab gerekmez.
    /// </summary>
    public class DashChargesHUD : MonoBehaviour
    {
        private const float PipSize = 22f;
        private const float Spacing = 8f;

        private RectTransform root;
        private Image[] fills = new Image[0];
        private RectTransform[] fillRects = new RectTransform[0];
        private CanvasGroup group;

        private void Start()
        {
            GameObject go = new GameObject("DashChargesCanvas", typeof(RectTransform));
            go.transform.SetParent(transform, false);
            Canvas canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 1;
            CanvasScaler scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            group = go.AddComponent<CanvasGroup>();
            group.blocksRaycasts = false;

            GameObject r = new GameObject("DashPips", typeof(RectTransform));
            r.transform.SetParent(go.transform, false);
            root = (RectTransform)r.transform;
            root.anchorMin = root.anchorMax = root.pivot = new Vector2(0f, 1f);
            // Zar panelinin hemen altı (sol üst)
            root.anchoredPosition = new Vector2(40f, -140f);
            root.sizeDelta = new Vector2(200f, PipSize);
        }

        private void Build(int count)
        {
            foreach (Transform c in root) Destroy(c.gameObject);
            fills = new Image[count];
            fillRects = new RectTransform[count];
            for (int i = 0; i < count; i++)
            {
                GameObject slot = new GameObject("Pip", typeof(RectTransform));
                slot.transform.SetParent(root, false);
                RectTransform s = (RectTransform)slot.transform;
                s.anchorMin = s.anchorMax = s.pivot = new Vector2(0f, 0.5f);
                s.anchoredPosition = new Vector2(i * (PipSize + Spacing), 0f);
                s.sizeDelta = new Vector2(PipSize, PipSize);
                s.localRotation = Quaternion.Euler(0f, 0f, 45f);
                Themed(slot, UIImageKey.DiceSlotEmpty);

                GameObject fill = new GameObject("Fill", typeof(RectTransform));
                fill.transform.SetParent(slot.transform, false);
                RectTransform f = (RectTransform)fill.transform;
                f.anchorMin = Vector2.zero;
                f.anchorMax = Vector2.one;
                f.offsetMin = new Vector2(3f, 3f);
                f.offsetMax = new Vector2(-3f, -3f);
                fills[i] = Themed(fill, UIImageKey.DiceInHand);
                fillRects[i] = f;
            }
        }

        private void Update()
        {
            PlayerRoot player = PlayerRoot.Instance;
            if (root == null) return;
            group.alpha = player != null && player.Dice.IsAlive ? 1f : 0f;
            if (player == null || player.Motor == null) return;

            PlayerMotor motor = player.Motor;
            int max = motor.DashChargesMax;
            if (fills.Length != max) Build(max);

            int left = motor.DashChargesLeft;
            float charging = 1f - motor.DashRecharge01;
            for (int i = 0; i < fills.Length; i++)
            {
                // Dolu haklar tam, sıradaki hak dolum oranında küçük, gerisi boş
                float amount = i < left ? 1f : i == left ? charging : 0f;
                fillRects[i].localScale = Vector3.one * Mathf.Lerp(0.15f, 1f, amount);
                Color c = fills[i].color;
                c.a = i < left ? 1f : 0.45f * amount;
                fills[i].color = c;
            }
        }

        private static Image Themed(GameObject go, UIImageKey key)
        {
            Image image = go.AddComponent<Image>();
            image.raycastTarget = false;
            ThemedImage themed = go.AddComponent<ThemedImage>();
            themed.Key = key;
            themed.Apply();
            return image;
        }
    }
}
