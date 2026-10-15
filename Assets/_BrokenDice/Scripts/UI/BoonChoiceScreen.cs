using System;
using System.Collections.Generic;
using BrokenDice.Boons;
using BrokenDice.Core;
using BrokenDice.Player;
using TMPro;
using UnityEngine;

namespace BrokenDice.UI
{
    /// <summary>
    /// Lütuf Sandığı açılınca gelen seçim ekranı. Oyun durur, 3 kart çıkar (en fazla 1'i kilitli).
    /// Yuvalar doluysa ikinci adımda hangi Lütufun yerine geçeceği seçilir ya da yeni Lütuf reddedilir.
    ///
    /// Kontroller: fare (üstüne gel / tıkla), klavye (oklar + Enter, 1-3), kol (D-pad / sol çubuk + A, B ile reddet).
    /// </summary>
    [RequireComponent(typeof(CanvasGroup))]
    public class BoonChoiceScreen : MonoBehaviour
    {
        private enum Mode { Closed, Choose, Replace }

        [SerializeField] private BoonCardView cardPrefab;
        [SerializeField, Tooltip("Kartların dizildiği satır (Horizontal Layout Group).")] private RectTransform cardRow;
        [SerializeField] private TMP_Text titleText;
        [SerializeField] private TMP_Text promptText;
        [SerializeField, Tooltip("Seçimden sonra parlama süresi (gerçek zaman).")] private float confirmDelay = 0.25f;

        public static BoonChoiceScreen Instance { get; private set; }
        public bool IsOpen => mode != Mode.Closed;

        private readonly List<BoonCardView> cards = new List<BoonCardView>();
        private CanvasGroup group;
        private Mode mode = Mode.Closed;
        private int highlighted;
        private BoonDefinition pendingBoon;
        private float confirmTimer = -1f;
        private int confirmIndex;
        private int openedFrame;
        private Action onClosed;

        private void Awake()
        {
            Instance = this;
            group = GetComponent<CanvasGroup>();
            SetVisible(false);
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
            GamePause.Resume(this);
        }

        // ---------------------------------------------------------------- Açma

        /// <summary>Teklif üretip ekranı açar. Teklif yoksa false döner (sandık başka ödül vermeli).</summary>
        public bool Open(Action closed = null)
        {
            PlayerRoot player = PlayerRoot.Instance;
            BoonCatalog catalog = BoonCatalog.Instance;
            if (player == null || catalog == null) return false;

            BoonInventory inventory = player.GetComponent<BoonInventory>();
            if (inventory == null) return false;

            List<BoonDefinition> offers = catalog.RollOffers(new List<BoonDefinition>(inventory.Boons));
            bool anyUnlocked = offers.Exists(b => b.IsUnlocked);
            if (offers.Count == 0 || !anyUnlocked) return false;

            onClosed = closed;
            openedFrame = Time.frameCount;
            GamePause.Pause(this);
            SetVisible(true);
            ShowChoose(offers);
            Haptics.Play(0.15f, 0.1f, 0.08f);
            return true;
        }

        private void ShowChoose(List<BoonDefinition> offers)
        {
            mode = Mode.Choose;
            if (titleText != null) titleText.text = "LÜTUF SEÇ";
            BuildCards(offers, false);
            highlighted = FirstUnlocked();
            RefreshHighlight();
            RefreshPrompt();
        }

        private void ShowReplace(BoonDefinition incoming, BoonInventory inventory)
        {
            mode = Mode.Replace;
            pendingBoon = incoming;
            if (titleText != null) titleText.text = $"YUVALAR DOLU · {incoming.displayName}";
            BuildCards(new List<BoonDefinition>(inventory.Boons), true);
            highlighted = 0;
            RefreshHighlight();
            RefreshPrompt();
        }

        private void BuildCards(List<BoonDefinition> boons, bool compact)
        {
            foreach (BoonCardView c in cards) if (c != null) Destroy(c.gameObject);
            cards.Clear();
            if (cardPrefab == null || cardRow == null) return;

            for (int i = 0; i < boons.Count; i++)
            {
                BoonCardView card = Instantiate(cardPrefab, cardRow);
                card.Index = i;
                card.Bind(boons[i], compact);
                card.Hovered += OnCardHovered;
                card.Clicked += OnCardClicked;
                cards.Add(card);
            }
        }

        // ---------------------------------------------------------------- Girdi

        private void Update()
        {
            if (mode == Mode.Closed) return;

            // Seçilen kart kısa süre parlar, sonra seçim uygulanır
            if (confirmTimer >= 0f)
            {
                confirmTimer -= Time.unscaledDeltaTime;
                if (confirmTimer < 0f) ApplySelection(confirmIndex);
                return;
            }

            // Sandığı açan basım aynı karede seçim yapmasın
            if (Time.frameCount == openedFrame) return;

            int step = UIInput.Navigate();
            if (step != 0 && cards.Count > 0)
            {
                highlighted = (highlighted + step + cards.Count) % cards.Count;
                RefreshHighlight();
                Haptics.UiMove();
            }

            if (UIInput.Confirm()) TrySelect(highlighted);

            int number = UIInput.NumberPressed();
            if (number >= 0 && number < cards.Count) TrySelect(number);

            if (mode == Mode.Replace && UIInput.Cancel()) RejectNew();

            RefreshPrompt();
        }

        private void OnCardHovered(BoonCardView card)
        {
            if (confirmTimer >= 0f || UIInput.UsingGamepad) return;
            highlighted = card.Index;
            RefreshHighlight();
        }

        private void OnCardClicked(BoonCardView card)
        {
            if (confirmTimer >= 0f) return;
            TrySelect(card.Index);
        }

        private void TrySelect(int index)
        {
            if (index < 0 || index >= cards.Count) return;
            highlighted = index;
            RefreshHighlight();

            BoonCardView card = cards[index];
            if (mode == Mode.Choose && card.Locked)
            {
                card.Shake();
                Haptics.UiDenied();
                return;
            }

            card.Flash();
            Haptics.UiConfirm();
            confirmIndex = index;
            confirmTimer = confirmDelay;
        }

        // ---------------------------------------------------------------- Sonuç

        private void ApplySelection(int index)
        {
            PlayerRoot player = PlayerRoot.Instance;
            BoonInventory inventory = player != null ? player.GetComponent<BoonInventory>() : null;
            if (inventory == null || index < 0 || index >= cards.Count) { Close(); return; }

            if (mode == Mode.Choose)
            {
                BoonDefinition chosen = cards[index].Boon;
                if (inventory.IsFull)
                {
                    ShowReplace(chosen, inventory);
                    return;
                }

                inventory.Add(chosen);
                Announce($"+ {chosen.displayName}");
                Close();
            }
            else
            {
                BoonDefinition removed = inventory.Boons[index];
                inventory.Replace(index, pendingBoon);
                Announce($"{removed.displayName} → {pendingBoon.displayName}");
                Close();
            }
        }

        private void RejectNew()
        {
            Haptics.UiMove();
            Announce("Lütuf reddedildi");
            Close();
        }

        private void Close()
        {
            mode = Mode.Closed;
            pendingBoon = null;
            confirmTimer = -1f;
            foreach (BoonCardView c in cards) if (c != null) Destroy(c.gameObject);
            cards.Clear();
            SetVisible(false);
            GamePause.Resume(this);

            Action callback = onClosed;
            onClosed = null;
            callback?.Invoke();
        }

        // ---------------------------------------------------------------- Görünüm

        private void RefreshHighlight()
        {
            for (int i = 0; i < cards.Count; i++) cards[i].SetHighlighted(i == highlighted);
        }

        private void RefreshPrompt()
        {
            bool pad = UIInput.UsingGamepad;
            for (int i = 0; i < cards.Count; i++)
            {
                string hint;
                if (mode == Mode.Choose && cards[i].Locked) hint = "";
                else if (pad) hint = i == highlighted ? (mode == Mode.Replace ? "A · DEĞİŞTİR" : "A · SEÇ") : "";
                else hint = $"[{i + 1}]";
                cards[i].SetKeyHint(hint);
            }

            if (promptText == null) return;
            if (mode == Mode.Choose)
            {
                promptText.text = pad ? "D-pad / sol çubuk ile gez  ·  A ile seç" : "Tıkla, oklar + Enter ya da 1-3";
            }
            else
            {
                promptText.text = pad ? "Yerine geçeceği Lütufu seç (A)  ·  B ile reddet" : "Yerine geçeceği Lütufu seç  ·  Esc ile reddet";
            }
        }

        private int FirstUnlocked()
        {
            for (int i = 0; i < cards.Count; i++) if (!cards[i].Locked) return i;
            return 0;
        }

        private void SetVisible(bool visible)
        {
            if (group == null) group = GetComponent<CanvasGroup>();
            group.alpha = visible ? 1f : 0f;
            group.blocksRaycasts = visible;
            group.interactable = visible;
        }

        private static void Announce(string text)
        {
            PlayerRoot player = PlayerRoot.Instance;
            if (player != null) DamageNumbers.Show(player.transform.position + Vector3.up * 2.6f, text, UITextKey.EliteLabel, 1.4f, 50f);
        }
    }
}
