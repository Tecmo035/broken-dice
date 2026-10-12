using TMPro;
using UnityEngine;

namespace BrokenDice.UI
{
    /// <summary>
    /// Bir TextMeshPro yazısının yazı tipini, rengini ve boyutunu UI temasından alır.
    /// Yazı tipi değiştirmek için (örn. Cinzel) sadece UITheme dosyası düzenlenir.
    /// </summary>
    [ExecuteAlways, DisallowMultipleComponent, RequireComponent(typeof(TMP_Text))]
    public class ThemedText : MonoBehaviour
    {
        [SerializeField] private UITextKey key = UITextKey.None;

        private TMP_Text text;

        public UITextKey Key
        {
            get => key;
            set
            {
                if (key == value) return;
                key = value;
                Apply();
            }
        }

        public TMP_Text Text => text != null ? text : (text = GetComponent<TMP_Text>());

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

        public void Apply()
        {
            UITheme theme = UITheme.Active;
            if (theme == null || key == UITextKey.None) return;
            theme.ApplyTo(Text, key);
        }
    }
}
