using UnityEngine;
using UnityEngine.UI;

namespace BrokenDice.UI
{
    /// <summary>
    /// Bir Image'ın görünüşünü UI temasından alır. Prefablarda görsel yerine bu anahtar ayarlanır.
    /// Görsel değiştirmek için prefaba değil, UITheme dosyasına dokunulur.
    /// </summary>
    [ExecuteAlways, DisallowMultipleComponent, RequireComponent(typeof(Image))]
    public class ThemedImage : MonoBehaviour
    {
        [SerializeField] private UIImageKey key = UIImageKey.None;

        private Image image;

        /// <summary>Kullanılan tema anahtarı. Değiştirince görsel hemen güncellenir (örn. zar durumu değişince).</summary>
        public UIImageKey Key
        {
            get => key;
            set
            {
                if (key == value) return;
                key = value;
                Apply();
            }
        }

        public Image Image => image != null ? image : (image = GetComponent<Image>());

        private void OnEnable()
        {
            UITheme.Changed += Apply;
            Apply();
        }

        private void OnDisable()
        {
            UITheme.Changed -= Apply;
        }

        private void OnValidate()
        {
#if UNITY_EDITOR
            // OnValidate içinde görsel değiştirmek Unity uyarısı verir; bir sonraki editör karesine ertelenir
            UnityEditor.EditorApplication.delayCall += () => { if (this != null && gameObject.scene.IsValid()) Apply(); };
#else
            Apply();
#endif
        }

        /// <summary>Temadaki stili yeniden uygular.</summary>
        public void Apply()
        {
            UITheme theme = UITheme.Active;
            if (theme == null || key == UIImageKey.None) return;
            theme.ApplyTo(Image, key);
        }
    }
}
