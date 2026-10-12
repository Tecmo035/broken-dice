using UnityEngine;

namespace BrokenDice.UI
{
    /// <summary>Dünyadaki bir noktayı UI üzerindeki konuma çevirir (hasar sayıları, can barları için).</summary>
    public static class UIWorldUtility
    {
        public static bool WorldToLocal(RectTransform parent, Vector3 worldPosition, out Vector2 localPosition)
        {
            localPosition = default;
            Camera cam = Camera.main;
            if (cam == null || parent == null) return false;

            Vector3 screen = cam.WorldToScreenPoint(worldPosition);
            if (screen.z < 0f) return false;

            Canvas canvas = parent.GetComponentInParent<Canvas>();
            Camera uiCamera = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null;
            return RectTransformUtility.ScreenPointToLocalPointInRectangle(parent, screen, uiCamera, out localPosition);
        }

        /// <summary>Bir barın dolu kısmını sağ anchor ile ayarlar (her sprite türüyle çalışır).</summary>
        public static void SetFill(RectTransform rect, float ratio)
        {
            if (rect == null) return;
            Vector2 max = rect.anchorMax;
            max.x = Mathf.Clamp01(ratio);
            rect.anchorMax = max;
        }
    }
}
