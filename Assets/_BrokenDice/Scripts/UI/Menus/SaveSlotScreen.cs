using System;
using BrokenDice.Core;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace BrokenDice.UI
{
    /// <summary>
    /// Kayıt yuvaları ekranı: 4 yuva yan yana dik kartlar olarak gösterilir.
    /// Dolu kartta bölüm, Kırıntı, zar, parça, oynama süresi ve son kayıt tarihi; boş kartta "Yeni oyun".
    /// Kontroller: sol/sağ (A/D, oklar, D-pad, sol çubuk) gez · Enter/Space/A oyna · Delete/Backspace/kolda Y sil (iki kez) · Esc/B geri.
    /// Fare: kartın üstüne gel, tıkla; kartın altındaki "Sil" yazısına iki kez tıkla.
    /// Kodla kurulur, prefab gerekmez; görünüş UITheme'den gelir.
    /// </summary>
    public class SaveSlotScreen : MonoBehaviour
    {
        // ---------------------------------------------------------------- Yazılar (ileride çeviri buradan)

        private static class Yazilar
        {
            public const string Baslik = "KAYIT YUVALARI";
            public const string AltBaslik = "Bir yuva seç";
            public const string Yuva = "YUVA";
            public const string Bos = "Boş";
            public const string YeniOyun = "Yeni oyun başlat";
            public const string DevamEt = "Devam et";
            public const string Bozuk = "Kayıt okunamadı";
            public const string BozukAlt = "Silip yeniden başlayabilirsin";
            public const string SonOynanan = "SON OYNANAN";
            public const string Bolum = "Bölüm";
            public const string Kirinti = "Kırıntı";
            public const string Zar = "Zar";
            public const string Parca = "Parça";
            public const string Yoldas = "Yoldaş";
            public const string Sure = "Süre";
            public const string Sil = "Sil";
            public const string SilOnay = "Silmek için tekrar bas";
            public const string IpucuKlavye = "A/D ya da oklar gez  ·  Enter oyna  ·  Delete sil  ·  Esc geri";
            public const string IpucuKol = "D-pad / sol çubuk gez  ·  A oyna  ·  Y sil  ·  B geri";
        }

        [SerializeField, Tooltip("Kart boyutu (1920x1080 referansında).")] private Vector2 cardSize = new Vector2(380f, 580f);
        [SerializeField, Tooltip("Kartlar arası boşluk.")] private float cardSpacing = 36f;
        [SerializeField, Tooltip("Seçili kartın büyüme oranı.")] private float selectedScale = 1.06f;

        private static readonly Color Gold = new Color(0.95f, 0.76f, 0.31f, 1f);
        private static readonly Color Dim = new Color(1f, 1f, 1f, 0.45f);
        private static readonly Color Danger = new Color(1f, 0.42f, 0.35f, 1f);

        private class Card
        {
            public RectTransform root;
            public Image highlight;
            public TMP_Text title, badge, body, action, delete;
            public SaveSystem.SlotSummary summary;
        }

        private readonly Card[] cards = new Card[SaveSystem.SlotCount];
        private CanvasGroup group;
        private TMP_Text footer;
        private int selected;
        private int deleteArmed = -1;
        private int openedFrame;
        private bool stickLatched;
        private Vector2 lastMouse;
        private Action<int> onPlay;
        private Action onBack;

        public bool Visible => group != null && group.alpha > 0.5f;

        // ---------------------------------------------------------------- Kurulum

        public static SaveSlotScreen Create(Transform parent, int sortingOrder)
        {
            GameObject go = new GameObject("SaveSlotCanvas", typeof(RectTransform));
            if (parent != null) go.transform.SetParent(parent, false);
            Canvas canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = sortingOrder;
            CanvasScaler scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            SaveSlotScreen screen = go.AddComponent<SaveSlotScreen>();
            screen.group = go.AddComponent<CanvasGroup>();
            screen.Build();
            screen.SetVisible(false);
            return screen;
        }

        private void Build()
        {
            TMP_Text title = Text(UI("Title", transform), UITextKey.ScreenTitle, Yazilar.Baslik);
            Band(title.rectTransform, 400f, 480f);
            TMP_Text sub = Text(UI("Subtitle", transform), UITextKey.Body, Yazilar.AltBaslik);
            Band(sub.rectTransform, 350f, 395f);

            float totalWidth = cards.Length * cardSize.x + (cards.Length - 1) * cardSpacing;
            for (int i = 0; i < cards.Length; i++)
            {
                Card c = new Card();
                GameObject root = UI("Yuva_" + (i + 1), transform);
                c.root = (RectTransform)root.transform;
                c.root.anchorMin = c.root.anchorMax = new Vector2(0.5f, 0.5f);
                c.root.pivot = new Vector2(0.5f, 0.5f);
                c.root.sizeDelta = cardSize;
                c.root.anchoredPosition = new Vector2(-totalWidth * 0.5f + cardSize.x * 0.5f + i * (cardSize.x + cardSpacing), -10f);

                // Seçim çerçevesi kartın biraz dışına taşar
                GameObject hl = UI("Highlight", root.transform);
                Stretch(hl, -8f);
                c.highlight = Themed(hl, UIImageKey.CardHighlight, Gold);

                GameObject bg = UI("Background", root.transform);
                Stretch(bg, 0f);
                Themed(bg, UIImageKey.PanelBackground, new Color(0.08f, 0.07f, 0.09f, 0.92f));

                c.badge = Text(UI("Badge", root.transform), UITextKey.Hint, "");
                Pin(c.badge.rectTransform, -18f, 28f);
                c.title = Text(UI("Title", root.transform), UITextKey.BoonTitle, Yazilar.Yuva + " " + (i + 1));
                Pin(c.title.rectTransform, -50f, 60f);

                c.body = Text(UI("Body", root.transform), UITextKey.BoonBody, "");
                c.body.textWrappingMode = TextWrappingModes.Normal;
                c.body.alignment = TextAlignmentOptions.Top;
                RectTransform brt = c.body.rectTransform;
                brt.anchorMin = new Vector2(0f, 0f);
                brt.anchorMax = new Vector2(1f, 1f);
                brt.offsetMin = new Vector2(28f, 130f);
                brt.offsetMax = new Vector2(-28f, -130f);

                c.action = Text(UI("Action", root.transform), UITextKey.Prompt, "");
                PinBottom(c.action.rectTransform, 70f, 44f);
                c.delete = Text(UI("Delete", root.transform), UITextKey.Hint, Yazilar.Sil);
                PinBottom(c.delete.rectTransform, 22f, 34f);
                cards[i] = c;
            }

            footer = Text(UI("Footer", transform), UITextKey.Hint, "");
            Band(footer.rectTransform, -440f, -390f);
        }

        // ---------------------------------------------------------------- Açma / kapama

        /// <summary>Ekranı açar. onPlay(yuva) seçilen yuvayla çağrılır; onBack geri tuşunda.</summary>
        public void Open(Action<int> play, Action back)
        {
            onPlay = play;
            onBack = back;
            selected = SaveSystem.ActiveSlot;
            deleteArmed = -1;
            openedFrame = Time.frameCount;
            RefreshAll();
            SetVisible(true);
        }

        public void Close() => SetVisible(false);

        private void SetVisible(bool visible)
        {
            group.alpha = visible ? 1f : 0f;
            group.blocksRaycasts = visible;
            group.interactable = visible;
        }

        // ---------------------------------------------------------------- Görünüm

        private void RefreshAll()
        {
            for (int i = 0; i < cards.Length; i++) cards[i].summary = SaveSystem.ReadSummary(i);
            Refresh();
        }

        private void Refresh()
        {
            for (int i = 0; i < cards.Length; i++)
            {
                Card c = cards[i];
                SaveSystem.SlotSummary s = c.summary;
                bool sel = i == selected;

                c.root.localScale = Vector3.one * (sel ? selectedScale : 1f);
                c.highlight.enabled = sel;
                c.title.color = sel ? Gold : Color.white;
                c.badge.text = s.exists && i == SaveSystem.ActiveSlot ? Yazilar.SonOynanan : "";

                if (!s.exists)
                {
                    c.body.text = $"\n\n\n<color=#ffffff73>{Yazilar.Bos}</color>";
                    c.action.text = Yazilar.YeniOyun;
                }
                else if (s.corrupt)
                {
                    c.body.text = $"\n\n<color=#ff6b5a>{Yazilar.Bozuk}</color>\n<size=80%>{Yazilar.BozukAlt}</size>";
                    c.action.text = "";
                }
                else
                {
                    c.body.text =
                        $"<size=125%><color=#f2c24f>{Yazilar.Bolum} {s.world}-{s.level}</color></size>\n\n" +
                        $"{Yazilar.Kirinti}:  <b>{s.currency}</b>\n" +
                        $"{Yazilar.Zar}:  <b>{s.diceCount}</b>\n" +
                        $"{Yazilar.Parca}:  <b>{s.shardCount}</b>\n" +
                        $"{Yazilar.Yoldas}:  <b>{s.npcCount}</b>\n\n" +
                        $"{Yazilar.Sure}:  <b>{FormatTime(s.playSeconds)}</b>\n" +
                        $"<size=80%><color=#ffffff99>{s.lastSaved:dd.MM.yyyy  HH:mm}</color></size>";
                    c.action.text = Yazilar.DevamEt;
                }
                c.action.color = sel ? Gold : Dim;

                c.delete.gameObject.SetActive(s.exists);
                bool armed = deleteArmed == i;
                c.delete.text = armed ? Yazilar.SilOnay : Yazilar.Sil;
                c.delete.color = armed ? Danger : sel ? new Color(1f, 1f, 1f, 0.7f) : new Color(1f, 1f, 1f, 0.3f);
            }
        }

        private static string FormatTime(float seconds)
        {
            int total = Mathf.FloorToInt(seconds / 60f);
            int h = total / 60;
            int m = total % 60;
            return h > 0 ? $"{h} sa {m:00} dk" : $"{m} dk";
        }

        // ---------------------------------------------------------------- Girdi

        private void Update()
        {
            if (!Visible) return;
            footer.text = UIInput.UsingGamepad ? Yazilar.IpucuKol : Yazilar.IpucuKlavye;
            if (Time.frameCount == openedFrame) return;

            if (HandleMouse()) return;

            int h = Horizontal();
            if (h != 0)
            {
                selected = (selected + h + cards.Length) % cards.Length;
                deleteArmed = -1;
                Haptics.UiMove();
                Refresh();
            }

            Keyboard kb = Keyboard.current;
            Gamepad pad = Gamepad.current;
            if ((kb != null && (kb.deleteKey.wasPressedThisFrame || kb.backspaceKey.wasPressedThisFrame)) || (pad != null && pad.buttonNorth.wasPressedThisFrame))
                RequestDelete(selected);
            else if ((kb != null && (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame)) || (pad != null && pad.buttonSouth.wasPressedThisFrame))
                Play(selected);
            else if ((kb != null && kb.escapeKey.wasPressedThisFrame) || (pad != null && pad.buttonEast.wasPressedThisFrame))
            {
                if (deleteArmed >= 0) { deleteArmed = -1; Refresh(); }
                else { Haptics.UiMove(); onBack?.Invoke(); }
            }
        }

        private void Play(int slot)
        {
            if (cards[slot].summary.corrupt) { Haptics.UiDenied(); return; }
            Haptics.UiConfirm();
            onPlay?.Invoke(slot);
        }

        /// <summary>İlk istek onay ister, ikincisi siler.</summary>
        private void RequestDelete(int slot)
        {
            if (!cards[slot].summary.exists) { Haptics.UiDenied(); return; }
            if (deleteArmed != slot)
            {
                deleteArmed = slot;
                Haptics.UiMove();
                Refresh();
                return;
            }
            deleteArmed = -1;
            SaveSystem.DeleteSlot(slot);
            Haptics.UiConfirm();
            RefreshAll();
        }

        /// <summary>Fareyi doğrudan okur: üstüne gelinen kart seçilir, tıklama oynatır ya da "Sil"e basar.</summary>
        private bool HandleMouse()
        {
            Mouse mouse = Mouse.current;
            if (mouse == null) return false;
            Vector2 pos = mouse.position.ReadValue();
            bool moved = (pos - lastMouse).sqrMagnitude > 1f;
            lastMouse = pos;
            bool click = mouse.leftButton.wasPressedThisFrame;
            if (!moved && !click) return false;

            for (int i = 0; i < cards.Length; i++)
            {
                if (!RectTransformUtility.RectangleContainsScreenPoint(cards[i].root, pos, null)) continue;
                if (i != selected)
                {
                    selected = i;
                    if (deleteArmed != i) deleteArmed = -1;
                    Refresh();
                }
                if (!click) return false;
                bool onDelete = cards[i].delete.gameObject.activeSelf
                    && RectTransformUtility.RectangleContainsScreenPoint(cards[i].delete.rectTransform, pos, null);
                if (onDelete) RequestDelete(i);
                else Play(i);
                return true;
            }
            return false;
        }

        private int Horizontal()
        {
            Keyboard kb = Keyboard.current;
            Gamepad pad = Gamepad.current;
            if (kb != null)
            {
                if (kb.leftArrowKey.wasPressedThisFrame || kb.aKey.wasPressedThisFrame) return -1;
                if (kb.rightArrowKey.wasPressedThisFrame || kb.dKey.wasPressedThisFrame) return 1;
            }
            if (pad != null)
            {
                if (pad.dpad.left.wasPressedThisFrame) return -1;
                if (pad.dpad.right.wasPressedThisFrame) return 1;
                float x = pad.leftStick.ReadValue().x;
                if (!stickLatched && Mathf.Abs(x) > 0.6f) { stickLatched = true; return x > 0f ? 1 : -1; }
                if (Mathf.Abs(x) < 0.3f) stickLatched = false;
            }
            return 0;
        }

        // ---------------------------------------------------------------- Yardımcılar

        private static GameObject UI(string name, Transform parent)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return go;
        }

        private static void Stretch(GameObject go, float inset)
        {
            RectTransform rt = (RectTransform)go.transform;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(inset, inset);
            rt.offsetMax = new Vector2(-inset, -inset);
        }

        private static void Band(RectTransform rt, float yMin, float yMax)
        {
            rt.anchorMin = new Vector2(0f, 0.5f);
            rt.anchorMax = new Vector2(1f, 0.5f);
            rt.offsetMin = new Vector2(0f, yMin);
            rt.offsetMax = new Vector2(0f, yMax);
        }

        /// <summary>Kartın üst kenarından verilen uzaklıkta yatay şerit.</summary>
        private static void Pin(RectTransform rt, float top, float height)
        {
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(1f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.anchoredPosition = new Vector2(0f, top);
            rt.sizeDelta = new Vector2(0f, height);
        }

        /// <summary>Kartın alt kenarından verilen yükseklikte yatay şerit.</summary>
        private static void PinBottom(RectTransform rt, float bottom, float height)
        {
            rt.anchorMin = new Vector2(0f, 0f);
            rt.anchorMax = new Vector2(1f, 0f);
            rt.pivot = new Vector2(0.5f, 0f);
            rt.anchoredPosition = new Vector2(0f, bottom);
            rt.sizeDelta = new Vector2(0f, height);
        }

        /// <summary>Temadaki görseli kullanır; temada yoksa verilen renkte düz kutu kalır.</summary>
        private static Image Themed(GameObject go, UIImageKey key, Color fallback)
        {
            Image img = go.AddComponent<Image>();
            img.color = fallback;
            img.raycastTarget = false;
            ThemedImage themed = go.AddComponent<ThemedImage>();
            themed.Key = key;
            themed.Apply();
            return img;
        }

        private static TMP_Text Text(GameObject go, UITextKey key, string value)
        {
            TextMeshProUGUI text = go.AddComponent<TextMeshProUGUI>();
            text.text = value;
            text.alignment = TextAlignmentOptions.Center;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.raycastTarget = false;
            text.richText = true;
            ThemedText themed = go.AddComponent<ThemedText>();
            themed.Key = key;
            themed.Apply();
            return text;
        }
    }
}
