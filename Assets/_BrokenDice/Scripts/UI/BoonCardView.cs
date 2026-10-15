using System;
using BrokenDice.Boons;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace BrokenDice.UI
{
    /// <summary>
    /// Lütuf kartı. Seçim ekranında ve yuva değiştirmede kullanılır.
    /// Vurgulanınca büyür ve altın çerçeve nabız gibi atar; seçilince parlar; kilitliyken sarsılır.
    /// Görünüş: UITheme (BoonCard, BoonCardLocked, CardHighlight) + Prefabs/UI/BoonCard yerleşimi.
    /// </summary>
    public class BoonCardView : MonoBehaviour, IPointerEnterHandler, IPointerClickHandler
    {
        [SerializeField] private ThemedImage background;
        [SerializeField] private ThemedImage highlightFrame;
        [SerializeField] private Image statStripe;
        [SerializeField] private Image icon;
        [SerializeField] private TMP_Text title;
        [SerializeField] private TMP_Text requirement;
        [SerializeField] private TMP_Text description;
        [SerializeField] private TMP_Text flavor;
        [SerializeField] private TMP_Text keyHint;
        [SerializeField] private Image flash;
        [SerializeField] private LayoutElement layout;
        [SerializeField, Tooltip("Sarsılan ve büyüyen gövde (kartın tüm görselleri bunun altında).")] private RectTransform body;

        [Header("Boyut")]
        [SerializeField] private Vector2 normalSize = new Vector2(300f, 400f);
        [SerializeField] private Vector2 compactSize = new Vector2(190f, 170f);

        public event Action<BoonCardView> Hovered;
        public event Action<BoonCardView> Clicked;

        public BoonDefinition Boon { get; private set; }
        public int Index { get; set; }
        public bool Locked { get; private set; }

        private bool highlighted;
        private float flashTimer;
        private float shakeTimer;

        /// <summary>Kartı bir Lütufla doldurur. compact: yuva değiştirme listesi için küçük hâli.</summary>
        public void Bind(BoonDefinition boon, bool compact)
        {
            Boon = boon;
            Locked = boon != null && !boon.IsUnlocked;

            if (background != null) background.Key = Locked ? UIImageKey.BoonCardLocked : UIImageKey.BoonCard;

            Color statColor = boon != null ? BoonVisuals.ColorFor(boon.requiredStat) : Color.gray;
            if (statStripe != null) statStripe.color = Locked ? statColor * 0.5f : statColor;

            if (icon != null)
            {
                ThemedImage themedIcon = icon.GetComponent<ThemedImage>();
                if (boon != null && boon.icon != null)
                {
                    if (themedIcon != null) themedIcon.enabled = false;
                    icon.sprite = boon.icon;
                    icon.color = Locked ? new Color(1f, 1f, 1f, 0.4f) : Color.white;
                }
                else
                {
                    // Gri kutu: temadaki varsayılan ikon, stat rengine boyanır
                    if (themedIcon != null) { themedIcon.enabled = true; themedIcon.Apply(); }
                    icon.color = Locked ? statColor * 0.5f : statColor;
                }
            }

            if (title != null) title.text = boon != null ? boon.displayName : "";
            if (requirement != null)
            {
                string req = boon != null ? boon.RequirementText : "";
                requirement.text = Locked ? $"KİLİTLİ · {req} gerekli" : string.IsNullOrEmpty(req) ? "Şartsız" : $"Şart: {req}";
            }
            if (description != null)
            {
                description.text = boon != null ? boon.description : "";
                description.gameObject.SetActive(!compact);
            }
            if (flavor != null)
            {
                flavor.text = boon != null ? boon.flavor : "";
                flavor.gameObject.SetActive(!compact && boon != null && !string.IsNullOrEmpty(boon.flavor));
            }

            if (layout != null)
            {
                Vector2 size = compact ? compactSize : normalSize;
                layout.preferredWidth = size.x;
                layout.preferredHeight = size.y;
            }

            SetHighlighted(false);
            if (flash != null) flash.color = new Color(1f, 1f, 1f, 0f);
        }

        /// <summary>
        /// Lütuf dosyası olmadan kart doldurur (Sığınak'taki stat ve zar kartları).
        /// color: üst şerit ve ikon rengi. locked: kart soluk görünür ve seçilince sarsılır.
        /// </summary>
        public void BindCustom(string titleText, string requirementText, string descriptionText, string flavorText, Color color, bool locked)
        {
            Boon = null;
            Locked = locked;

            if (background != null) background.Key = locked ? UIImageKey.BoonCardLocked : UIImageKey.BoonCard;
            if (statStripe != null) statStripe.color = locked ? color * 0.5f : color;
            if (icon != null)
            {
                ThemedImage themedIcon = icon.GetComponent<ThemedImage>();
                if (themedIcon != null) { themedIcon.enabled = true; themedIcon.Apply(); }
                icon.color = locked ? color * 0.5f : color;
            }

            if (title != null) title.text = titleText;
            if (requirement != null) requirement.text = requirementText;
            if (description != null)
            {
                description.text = descriptionText;
                description.gameObject.SetActive(true);
            }
            if (flavor != null)
            {
                flavor.text = flavorText;
                flavor.gameObject.SetActive(!string.IsNullOrEmpty(flavorText));
            }

            if (layout != null)
            {
                layout.preferredWidth = normalSize.x;
                layout.preferredHeight = normalSize.y;
            }

            SetHighlighted(false);
            if (flash != null) flash.color = new Color(1f, 1f, 1f, 0f);
        }

        /// <summary>Şart satırının yazısını değiştirir (Tüccar'da fiyat/sahiplik durumu için).</summary>
        public void SetRequirement(string text)
        {
            if (requirement != null) requirement.text = text;
        }

        /// <summary>Kilitli görünümünü dışarıdan ayarlar (örn. parası yetmeyen ama şartı tutan eşya kilitli sayılmaz).</summary>
        public void SetLocked(bool value)
        {
            Locked = value;
            if (background != null) background.Key = value ? UIImageKey.BoonCardLocked : UIImageKey.BoonCard;
        }

        /// <summary>Kartın genişlik ve yüksekliğini değiştirir (çok kartlı satırlar için).</summary>
        public void SetSize(Vector2 size)
        {
            if (layout == null) return;
            layout.preferredWidth = size.x;
            layout.preferredHeight = size.y;
        }

        public void SetKeyHint(string text)
        {
            if (keyHint != null) keyHint.text = text;
        }

        public void SetHighlighted(bool value)
        {
            highlighted = value;
            if (highlightFrame != null) highlightFrame.gameObject.SetActive(value);
        }

        /// <summary>Seçildi: beyaz parlama.</summary>
        public void Flash() => flashTimer = 0.25f;

        /// <summary>Kilitli karta basıldı: sarsılma.</summary>
        public void Shake() => shakeTimer = 0.35f;

        private void Update()
        {
            // Oyun duraklatılmış olduğu için gerçek zaman kullanılır
            float dt = Time.unscaledDeltaTime;

            Transform scaled = body != null ? body : transform;
            float targetScale = highlighted ? 1.07f : 1f;
            float s = Mathf.Lerp(scaled.localScale.x, targetScale, 1f - Mathf.Exp(-16f * dt));
            scaled.localScale = new Vector3(s, s, 1f);

            if (highlightFrame != null && highlighted)
            {
                float pulse = 0.65f + 0.35f * Mathf.Sin(Time.unscaledTime * 6f);
                Image frameImage = highlightFrame.Image;
                Color c = frameImage.color;
                c.a = Locked ? pulse * 0.6f : pulse;
                frameImage.color = c;
            }

            if (flash != null)
            {
                if (flashTimer > 0f) flashTimer -= dt;
                flash.color = new Color(1f, 1f, 1f, Mathf.Clamp01(flashTimer / 0.25f) * 0.55f);
            }

            if (body != null)
            {
                float offset = 0f;
                if (shakeTimer > 0f)
                {
                    shakeTimer -= dt;
                    offset = Mathf.Sin(shakeTimer * 70f) * 12f * (shakeTimer / 0.35f);
                }
                body.anchoredPosition = new Vector2(offset, highlighted ? 10f : 0f);
            }
        }

        public void OnPointerEnter(PointerEventData eventData) => Hovered?.Invoke(this);
        public void OnPointerClick(PointerEventData eventData) => Clicked?.Invoke(this);
    }
}
