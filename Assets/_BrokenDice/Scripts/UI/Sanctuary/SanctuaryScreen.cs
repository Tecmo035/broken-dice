using System.Collections.Generic;
using BrokenDice.Core;
using TMPro;
using UnityEngine;

namespace BrokenDice.UI
{
    /// <summary>
    /// Sığınak NPC ekranlarının ortak tabanı (Tüccar, Eğitmen, Zar Ustası).
    /// Oyunu durdurur, bir satır kart gösterir, isteğe bağlı sekmeleri vardır.
    ///
    /// Kontroller:
    ///   Fare: üstüne gel / tıkla · Klavye: A-D / oklar gez, Enter seç, Q-E sekme, Esc kapat
    ///   Kol: D-pad / sol çubuk gez, A seç, LB-RB sekme, B kapat
    /// </summary>
    [RequireComponent(typeof(CanvasGroup))]
    public abstract class SanctuaryScreen : MonoBehaviour
    {
        [SerializeField] protected BoonCardView cardPrefab;
        [SerializeField, Tooltip("Kartların dizildiği satır (Horizontal Layout Group).")] protected RectTransform cardRow;
        [SerializeField] protected TMP_Text titleText;
        [SerializeField, Tooltip("Sekme başlıkları (tek sekmeli ekranlarda gizlenir).")] protected TMP_Text tabsText;
        [SerializeField, Tooltip("Durum satırı: takılı eşyalar, uyarılar...")] protected TMP_Text infoText;
        [SerializeField] protected TMP_Text promptText;

        [Header("Kart boyutu")]
        [SerializeField] protected Vector2 cardSize = new Vector2(300f, 400f);
        [SerializeField, Tooltip("Kart sayısı bunu aşınca küçük boyut kullanılır.")] protected int maxFullCards = 5;
        [SerializeField] protected Vector2 smallCardSize = new Vector2(235f, 380f);

        public bool IsOpen { get; private set; }

        protected readonly List<BoonCardView> cards = new List<BoonCardView>();
        protected int highlighted;
        protected int tab;

        private CanvasGroup group;
        private int openedFrame;
        private string message;
        private float messageTimer;

        // ---------------------------------------------------------------- Alt sınıfların dolduracağı yerler

        protected abstract string Title { get; }
        protected virtual int TabCount => 1;
        protected virtual string TabLabel(int index) => "";
        /// <summary>Kartları oluşturur (AddCard ile).</summary>
        protected abstract void BuildCards();
        /// <summary>Seçili karta basıldı.</summary>
        protected abstract void OnConfirm(int index);
        /// <summary>Durum satırı (mesaj yokken görünür).</summary>
        protected virtual string Info => "";
        /// <summary>Ekran açılırken (kartlar kurulmadan önce) başlangıç sekmesini ve vurguyu seçmek için.</summary>
        protected virtual void OnOpen() { }

        /// <summary>Kartın altındaki tuş/fiyat yazısı.</summary>
        protected virtual string CardHint(int index) => "";

        // ---------------------------------------------------------------- Yaşam döngüsü

        protected virtual void Awake()
        {
            group = GetComponent<CanvasGroup>();
            SetVisible(false);
        }

        protected virtual void OnDestroy()
        {
            GamePause.Resume(this);
        }

        public void Open()
        {
            if (IsOpen) return;
            IsOpen = true;
            openedFrame = Time.frameCount;
            tab = 0;
            highlighted = 0;
            message = null;
            GamePause.Pause(this);
            SetVisible(true);
            OnOpen();
            Rebuild();
            Haptics.Play(0.15f, 0.1f, 0.08f);
        }

        public void Close()
        {
            if (!IsOpen) return;
            IsOpen = false;
            ClearCards();
            SetVisible(false);
            GamePause.Resume(this);
            SaveSystem.Save();
            Haptics.UiMove();
        }

        /// <summary>Kartları baştan kurar; vurgulu kart mümkünse korunur.</summary>
        protected void Rebuild()
        {
            ClearCards();
            if (titleText != null) titleText.text = Title;
            BuildCards();

            Vector2 size = cards.Count > maxFullCards ? smallCardSize : cardSize;
            foreach (BoonCardView c in cards) c.SetSize(size);

            highlighted = cards.Count == 0 ? 0 : Mathf.Clamp(highlighted, 0, cards.Count - 1);
            RefreshTabs();
            RefreshHighlight();
            RefreshTexts();
        }

        private void Update()
        {
            if (!IsOpen) return;

            if (messageTimer > 0f)
            {
                messageTimer -= Time.unscaledDeltaTime;
                if (messageTimer <= 0f) message = null;
            }

            // Ekranı açan basım aynı karede seçim yapmasın
            if (Time.frameCount == openedFrame) { RefreshTexts(); return; }

            if (UIInput.Cancel()) { Close(); return; }

            int tabStep = UIInput.TabStep();
            if (tabStep != 0 && TabCount > 1)
            {
                tab = (tab + tabStep + TabCount) % TabCount;
                highlighted = 0;
                Rebuild();
                Haptics.UiMove();
            }

            int step = UIInput.Navigate();
            if (step != 0 && cards.Count > 0)
            {
                highlighted = (highlighted + step + cards.Count) % cards.Count;
                RefreshHighlight();
                Haptics.UiMove();
            }

            if (UIInput.Confirm()) Select(highlighted);

            int number = UIInput.NumberPressed();
            if (number >= 0 && number < cards.Count) Select(number);

            RefreshTexts();
        }

        private void Select(int index)
        {
            if (index < 0 || index >= cards.Count) return;
            highlighted = index;
            RefreshHighlight();
            OnConfirm(index);
        }

        // ---------------------------------------------------------------- Kart yardımcıları

        protected BoonCardView AddCard()
        {
            if (cardPrefab == null || cardRow == null) return null;
            BoonCardView card = Instantiate(cardPrefab, cardRow);
            card.Index = cards.Count;
            card.Hovered += OnCardHovered;
            card.Clicked += OnCardClicked;
            cards.Add(card);
            return card;
        }

        private void ClearCards()
        {
            foreach (BoonCardView c in cards) if (c != null) Destroy(c.gameObject);
            cards.Clear();
        }

        private void OnCardHovered(BoonCardView card)
        {
            if (UIInput.UsingGamepad) return;
            highlighted = card.Index;
            RefreshHighlight();
        }

        private void OnCardClicked(BoonCardView card) => Select(card.Index);

        /// <summary>Başarılı işlem: kart parlar, kol titrer, mesaj gösterilir.</summary>
        protected void Success(int index, string text)
        {
            Haptics.UiConfirm();
            ShowMessage(text);
            Rebuild();
            if (index >= 0 && index < cards.Count) cards[index].Flash();
        }

        /// <summary>Yapılamayan işlem: kart sarsılır, uyarı gösterilir.</summary>
        protected void Deny(int index, string text)
        {
            Haptics.UiDenied();
            ShowMessage(text);
            if (index >= 0 && index < cards.Count) cards[index].Shake();
        }

        protected void ShowMessage(string text)
        {
            message = text;
            messageTimer = 2f;
            RefreshTexts();
        }

        // ---------------------------------------------------------------- Görünüm

        private void RefreshHighlight()
        {
            for (int i = 0; i < cards.Count; i++) cards[i].SetHighlighted(i == highlighted);
        }

        private void RefreshTabs()
        {
            if (tabsText == null) return;
            tabsText.gameObject.SetActive(TabCount > 1);
            if (TabCount <= 1) return;

            System.Text.StringBuilder sb = new System.Text.StringBuilder();
            string left = UIInput.UsingGamepad ? "LB" : "Q";
            string right = UIInput.UsingGamepad ? "RB" : "E";
            sb.Append($"<color=#8a7f6a>{left}</color>    ");
            for (int i = 0; i < TabCount; i++)
            {
                if (i > 0) sb.Append("     ");
                sb.Append(i == tab ? $"<color=#f2c24f><b>{TabLabel(i)}</b></color>" : $"<color=#8a7f6a>{TabLabel(i)}</color>");
            }
            sb.Append($"    <color=#8a7f6a>{right}</color>");
            tabsText.text = sb.ToString();
        }

        private void RefreshTexts()
        {
            for (int i = 0; i < cards.Count; i++) cards[i].SetKeyHint(CardHint(i));

            if (infoText != null)
            {
                infoText.text = !string.IsNullOrEmpty(message) ? $"<color=#f2c24f>{message}</color>" : Info;
            }

            if (promptText != null)
            {
                bool pad = UIInput.UsingGamepad;
                string tabs = TabCount > 1 ? (pad ? "  ·  LB / RB sekme" : "  ·  Q / E sekme") : "";
                promptText.text = pad
                    ? $"D-pad / sol çubuk gez  ·  A seç{tabs}  ·  B kapat"
                    : $"Tıkla ya da oklar + Enter{tabs}  ·  Esc kapat";
            }
        }

        private void SetVisible(bool visible)
        {
            if (group == null) group = GetComponent<CanvasGroup>();
            group.alpha = visible ? 1f : 0f;
            group.blocksRaycasts = visible;
            group.interactable = visible;
        }

        /// <summary>Fiyat yazısı: parası yetmiyorsa kırmızı.</summary>
        protected static string Price(int cost)
        {
            if (cost < 0) return "";
            string color = Currency.Amount >= cost ? "#f2c24f" : "#d9534a";
            return $"<color={color}>{cost} Kırıntı</color>";
        }
    }
}
