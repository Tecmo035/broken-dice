using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace BrokenDice.UI
{
    /// <summary>
    /// Oyunun tüm UI görsellerini ve yazı stillerini tek yerde tutan tema dosyası.
    ///
    /// NASIL ÇALIŞIR:
    /// - Sahnedeki her UI görseli bir <see cref="ThemedImage"/>, her yazı bir <see cref="ThemedText"/> taşır
    ///   ve sadece bir anahtar (örn. DiceInHand) bilir.
    /// - Görünüşü bu dosya belirler. Sprite boşsa gri kutu rengi (fallbackColor) kullanılır.
    /// - Sanatçı görseli hazırlayınca: Resources/UI/UITheme dosyasını seç → ilgili satıra Sprite'ı sürükle.
    ///   Oyundaki tüm kopyaları anında değişir, hiçbir prefab ya da kod değişmez (Play modunda bile).
    /// </summary>
    [CreateAssetMenu(menuName = "Broken Dice/UI Teması", fileName = "UITheme")]
    public class UITheme : ScriptableObject
    {
        /// <summary>Oyunun çalışırken yüklediği tema yolu (Resources klasörü altında).</summary>
        public const string ResourcePath = "UI/UITheme";

        [Serializable]
        public class ImageStyle
        {
            public UIImageKey key;

            [Tooltip("Asıl görsel. Boşsa gri kutu rengi kullanılır.")]
            public Sprite sprite;

            [Tooltip("Sprite atanınca uygulanacak renk tonu (çoğunlukla beyaz kalmalı).")]
            public Color spriteTint = Color.white;

            [Tooltip("Sprite atanınca çizim tipi. 9-slice çerçeveler için Sliced.")]
            public Image.Type spriteType = Image.Type.Simple;

            [Tooltip("Sprite oranını korusun mu (ikonlar için açık).")]
            public bool preserveAspect = true;

            [Tooltip("Gri kutu modunda (sprite yokken) kullanılacak renk.")]
            public Color fallbackColor = Color.gray;

            [Tooltip("Gri kutu modunda yuvarlak köşeli varsayılan sprite kullanılsın mı? İnce barlar için kapalı.")]
            public bool roundedFallback = true;
        }

        [Serializable]
        public class TextStyle
        {
            public UITextKey key;

            [Tooltip("Yazı tipi. Boşsa TextMeshPro varsayılanı kullanılır.")]
            public TMP_FontAsset font;

            public Color color = Color.white;
            public float fontSize = 32f;
            public FontStyles fontStyle = FontStyles.Normal;

            [Tooltip("Okunabilirlik için dış çizgi kalınlığı (0 = yok).")]
            [Range(0f, 0.5f)] public float outlineWidth = 0f;
            public Color outlineColor = Color.black;
        }

        [Header("Gri kutu modu")]
        [SerializeField, Tooltip("Sprite atanmamış yuvalarda kullanılan yuvarlak köşeli varsayılan görsel.")]
        private Sprite fallbackSprite;

        [Header("Görseller")]
        [SerializeField] private List<ImageStyle> images = new List<ImageStyle>();

        [Header("Yazılar")]
        [SerializeField] private List<TextStyle> texts = new List<TextStyle>();

        /// <summary>Tema değiştiğinde (Inspector'dan düzenlenince dahil) tüm UI'lar kendini yeniler.</summary>
        public static event Action Changed;

        private static UITheme active;

        /// <summary>Kullanımdaki tema. İlk erişimde Resources'tan yüklenir.</summary>
        public static UITheme Active
        {
            get
            {
                if (active == null) active = Resources.Load<UITheme>(ResourcePath);
                return active;
            }
        }

        /// <summary>Temayı çalışırken değiştirir (örn. farklı diyar için farklı tema).</summary>
        public static void SetActive(UITheme theme)
        {
            active = theme;
            Changed?.Invoke();
        }

        public Sprite FallbackSprite { get => fallbackSprite; set => fallbackSprite = value; }

        public bool TryGetImage(UIImageKey key, out ImageStyle style)
        {
            for (int i = 0; i < images.Count; i++)
            {
                if (images[i].key == key) { style = images[i]; return true; }
            }
            style = null;
            return false;
        }

        public bool TryGetText(UITextKey key, out TextStyle style)
        {
            for (int i = 0; i < texts.Count; i++)
            {
                if (texts[i].key == key) { style = texts[i]; return true; }
            }
            style = null;
            return false;
        }

        /// <summary>Görsel stilini bir Image'a uygular.</summary>
        public void ApplyTo(Image image, UIImageKey key)
        {
            if (image == null || !TryGetImage(key, out ImageStyle s)) return;

            if (s.sprite != null)
            {
                image.sprite = s.sprite;
                image.color = s.spriteTint;
                image.type = s.spriteType;
                image.preserveAspect = s.preserveAspect;
            }
            else
            {
                bool rounded = s.roundedFallback && fallbackSprite != null;
                image.sprite = rounded ? fallbackSprite : null;
                image.color = s.fallbackColor;
                image.type = rounded ? Image.Type.Sliced : Image.Type.Simple;
                image.preserveAspect = false;
            }
        }

        /// <summary>Yazı stilini bir TMP yazısına uygular.</summary>
        public void ApplyTo(TMP_Text text, UITextKey key)
        {
            if (text == null || !TryGetText(key, out TextStyle s)) return;

            if (s.font != null) text.font = s.font;
            text.color = s.color;
            text.fontSize = s.fontSize;
            text.fontStyle = s.fontStyle;

            // Dış çizgi sadece gerekiyorsa ayarlanır (materyal kopyası oluşturduğu için)
            // Prefab dosyası ya da henüz çizilmemiş yazı üzerinde dış çizgi ayarlamak hata verir, atlanır
            if (s.outlineWidth > 0f && Application.isPlaying && text.isActiveAndEnabled
                && text.gameObject.scene.IsValid() && text.TryGetComponent(out CanvasRenderer _))
            {
                text.outlineWidth = s.outlineWidth;
                text.outlineColor = s.outlineColor;
            }
        }

        /// <summary>Eksik anahtarları varsayılan değerlerle ekler, var olanlara dokunmaz. (Editör aracı kullanır.)</summary>
        public void AddIfMissing(ImageStyle style)
        {
            if (!TryGetImage(style.key, out _)) images.Add(style);
        }

        /// <summary>Eksik anahtarları varsayılan değerlerle ekler, var olanlara dokunmaz. (Editör aracı kullanır.)</summary>
        public void AddIfMissing(TextStyle style)
        {
            if (!TryGetText(style.key, out _)) texts.Add(style);
        }

        private void OnValidate()
        {
            // Inspector'da bir değer değişince açık UI'lar anında güncellenir
            if (active != null && active != this) return;
#if UNITY_EDITOR
            UnityEditor.EditorApplication.delayCall += () => Changed?.Invoke();
#else
            Changed?.Invoke();
#endif
        }
    }
}
