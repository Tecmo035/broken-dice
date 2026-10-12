using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace BrokenDice.UI
{
    /// <summary>
    /// Oda geçişlerinde ekranı karartıp açan siyah perde. Sahneye eklemeye gerek yok, ilk kullanımda kendini oluşturur.
    /// Kullanım: yield return ScreenFader.FadeOut(0.35f);
    /// </summary>
    public class ScreenFader : MonoBehaviour
    {
        private static ScreenFader instance;
        private CanvasGroup group;

        private static ScreenFader Instance
        {
            get
            {
                if (instance != null) return instance;

                GameObject go = new GameObject("[ScreenFader]");
                Canvas canvas = go.AddComponent<Canvas>();
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                canvas.sortingOrder = 1000; // Her şeyin üstünde

                GameObject panel = new GameObject("Black", typeof(RectTransform));
                panel.transform.SetParent(go.transform, false);
                RectTransform rt = (RectTransform)panel.transform;
                rt.anchorMin = Vector2.zero;
                rt.anchorMax = Vector2.one;
                rt.offsetMin = rt.offsetMax = Vector2.zero;
                panel.AddComponent<Image>().color = Color.black;

                instance = go.AddComponent<ScreenFader>();
                instance.group = go.AddComponent<CanvasGroup>();
                instance.group.alpha = 0f;
                instance.group.blocksRaycasts = false;
                return instance;
            }
        }

        public static IEnumerator FadeOut(float duration) => Instance.FadeTo(1f, duration);
        public static IEnumerator FadeIn(float duration) => Instance.FadeTo(0f, duration);

        private IEnumerator FadeTo(float target, float duration)
        {
            float start = group.alpha;
            float t = 0f;
            while (t < duration)
            {
                t += Time.unscaledDeltaTime;
                group.alpha = Mathf.Lerp(start, target, duration > 0f ? t / duration : 1f);
                yield return null;
            }
            group.alpha = target;
        }

        private void OnDestroy()
        {
            if (instance == this) instance = null;
        }
    }
}
