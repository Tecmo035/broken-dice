using System;
using System.Collections.Generic;
using BrokenDice.Core;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace BrokenDice.UI
{
    /// <summary>
    /// Kodla kurulan dikey menü (ana menü, duraklatma, ayarlar). Prefab gerekmez; görünüş UITheme'den gelir.
    /// Satır türleri: Buton (seçince çalışır) ve Seçenek (sol/sağ ile değer değiştirir, ör. "Titreşim: Açık").
    ///
    /// Kontroller (oyun duraklatılmışken de çalışır):
    ///   Klavye: W/S ya da oklar gez, A/D ya da sol/sağ değer değiştir, Enter/Space seç, Esc geri
    ///   Kol: D-pad / sol çubuk gez, A seç, B geri
    ///   Fare: üstüne gel, tıkla; tekerlek ya da sağdaki çubukla sayfa kayar. Değerli satırda sol kısma (‹) tıklamak azaltır,
    ///   sağ kısma ya da ortaya tıklamak artırır; sağ tık da azaltır.
    /// Satırlar sığmazsa sayfa yumuşakça kayar; klavye/kolla gezerken seçili satır görünür tutulur.
    /// </summary>
    public class MenuPanel : MonoBehaviour
    {
        private class Row
        {
            public string label;
            public Func<string> valueLabel;
            public Action onConfirm;
            public Action<int> onChange;
            public TMP_Text text;
        }

        // Satır yüksekliği + satır aralığı (kaydırma hesabı için)
        private const float RowHeight = 58f;
        private const float RowSpacing = 10f;
        private const float RowStep = RowHeight + RowSpacing;

        private readonly List<Row> rows = new List<Row>();
        private RectTransform viewport;
        private RectTransform list;
        private TMP_Text moreAbove, moreBelow;
        // Sayfa kaydırma (piksel): hedef ve yumuşakça ona yaklaşan güncel değer
        private float scrollTarget, scrollCurrent;
        private RectTransform scrollTrack, scrollThumb;
        private bool draggingThumb;
        private float dragOffset;
        private Func<bool> capture;
        private TMP_Text titleText;
        private TMP_Text subtitleText;
        private TMP_Text footerText;
        private CanvasGroup group;
        private int selected;
        private int openedFrame;
        private bool stickLatchedY, stickLatchedX;

        /// <summary>Geri tuşu (Esc / B). Boşsa geri tuşu bir şey yapmaz.</summary>
        public Action OnBack { get; set; }

        public bool Visible => group != null && group.alpha > 0.5f;

        // ---------------------------------------------------------------- Kurulum

        /// <summary>Kendi tuvaliyle tam ekran menü oluşturur.</summary>
        public static MenuPanel Create(string name, int sortingOrder, bool dimBackground)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            Canvas canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = sortingOrder;
            CanvasScaler scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            go.AddComponent<GraphicRaycaster>();

            MenuPanel panel = go.AddComponent<MenuPanel>();
            panel.group = go.AddComponent<CanvasGroup>();

            if (dimBackground)
            {
                GameObject dim = UI("Dim", go.transform);
                Stretch(dim);
                Image img = dim.AddComponent<Image>();
                img.raycastTarget = true;
                ThemedImage themed = dim.AddComponent<ThemedImage>();
                themed.Key = UIImageKey.ScreenDim;
                themed.Apply();
            }

            panel.titleText = Text(UI("Title", go.transform), UITextKey.ScreenTitle, "");
            Band(panel.titleText.rectTransform, 250f, 340f);
            panel.subtitleText = Text(UI("Subtitle", go.transform), UITextKey.Body, "");
            Band(panel.subtitleText.rectTransform, 195f, 245f);

            // Görünür alan: içindeki liste kayar, taşan satırlar kırpılır
            GameObject viewObj = UI("Viewport", go.transform);
            panel.viewport = (RectTransform)viewObj.transform;
            panel.viewport.anchorMin = panel.viewport.anchorMax = new Vector2(0.5f, 0.5f);
            panel.viewport.pivot = new Vector2(0.5f, 1f);
            panel.viewport.anchoredPosition = new Vector2(0f, 140f);
            panel.viewport.sizeDelta = new Vector2(1000f, 500f);
            viewObj.AddComponent<RectMask2D>();

            GameObject listObj = UI("List", viewObj.transform);
            panel.list = (RectTransform)listObj.transform;
            panel.list.anchorMin = panel.list.anchorMax = new Vector2(0.5f, 1f);
            panel.list.pivot = new Vector2(0.5f, 1f);
            panel.list.anchoredPosition = Vector2.zero;
            panel.list.sizeDelta = new Vector2(1000f, 0f);
            ContentSizeFitter fitter = listObj.AddComponent<ContentSizeFitter>();
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            VerticalLayoutGroup v = listObj.AddComponent<VerticalLayoutGroup>();
            v.spacing = RowSpacing;
            v.childAlignment = TextAnchor.UpperCenter;
            v.childControlWidth = v.childControlHeight = true;
            v.childForceExpandWidth = true;
            v.childForceExpandHeight = false;

            // Listenin üstünde/altında daha fazla satır olduğunu gösteren işaretler
            panel.moreAbove = Text(UI("MoreAbove", viewObj.transform), UITextKey.Hint, "· · ·");
            Edge(panel.moreAbove.rectTransform, true);
            panel.moreBelow = Text(UI("MoreBelow", viewObj.transform), UITextKey.Hint, "· · ·");
            Edge(panel.moreBelow.rectTransform, false);

            // Kaydırma çubuğu: görünür alanın sağında, sayfa sığmıyorsa görünür; tutamaç sürüklenebilir
            GameObject track = UI("ScrollTrack", go.transform);
            panel.scrollTrack = (RectTransform)track.transform;
            panel.scrollTrack.anchorMin = panel.scrollTrack.anchorMax = new Vector2(0.5f, 0.5f);
            panel.scrollTrack.pivot = new Vector2(0.5f, 1f);
            panel.scrollTrack.sizeDelta = new Vector2(8f, 500f);
            Image trackImg = track.AddComponent<Image>();
            trackImg.color = new Color(1f, 1f, 1f, 0.08f);
            trackImg.raycastTarget = false;
            GameObject thumb = UI("Thumb", track.transform);
            panel.scrollThumb = (RectTransform)thumb.transform;
            panel.scrollThumb.anchorMin = new Vector2(0f, 1f);
            panel.scrollThumb.anchorMax = new Vector2(1f, 1f);
            panel.scrollThumb.pivot = new Vector2(0.5f, 1f);
            Image thumbImg = thumb.AddComponent<Image>();
            thumbImg.color = new Color(0.95f, 0.76f, 0.31f, 0.7f);
            thumbImg.raycastTarget = false;

            panel.footerText = Text(UI("Footer", go.transform), UITextKey.Hint, "");
            Band(panel.footerText.rectTransform, -420f, -370f);

            panel.SetVisible(false);
            return panel;
        }

        public void SetTitle(string title, string subtitle = "")
        {
            titleText.text = title;
            subtitleText.text = subtitle;
        }

        /// <summary>Satır listesinin dikey konumunu değiştirir (listenin üst kenarı, ekran ortasına göre).</summary>
        public void SetListTop(float y)
        {
            if (viewport != null) viewport.anchoredPosition = new Vector2(viewport.anchoredPosition.x, y);
        }

        public void Clear()
        {
            foreach (Row r in rows) if (r.text != null) Destroy(r.text.gameObject);
            rows.Clear();
            selected = 0;
            scrollTarget = scrollCurrent = 0f;
            capture = null;
        }

        /// <summary>Seçili satırın sırası (sayfa yenilenince konumu korumak için).</summary>
        public int Selected
        {
            get => selected;
            set
            {
                selected = Mathf.Clamp(value, 0, Mathf.Max(0, rows.Count - 1));
                EnsureSelectedVisible(true);
                Refresh();
            }
        }

        /// <summary>
        /// Yakalama modu (ör. tuş atama): verilen işlev her kare çağrılır, true dönene kadar menü gezintisi durur.
        /// </summary>
        public void BeginCapture(Func<bool> poll)
        {
            capture = poll;
            openedFrame = Time.frameCount; // tetikleyen tuş aynı karede yakalanmasın
            Refresh();
        }

        public bool Capturing => capture != null;

        public void AddButton(string label, Action onConfirm)
        {
            AddRow(new Row { label = label, onConfirm = onConfirm });
        }

        /// <summary>Sol/sağ ile değişen seçenek. onChange(-1 ya da +1); onaylamak da +1 sayılır.</summary>
        public void AddOption(string label, Func<string> valueLabel, Action<int> onChange)
        {
            AddRow(new Row { label = label, valueLabel = valueLabel, onChange = onChange, onConfirm = () => onChange(1) });
        }

        /// <summary>Değeri gösteren ama sol/sağ ile değişmeyen buton (ör. tuş atama: seçince tuş beklenir).</summary>
        public void AddValueButton(string label, Func<string> valueLabel, Action onConfirm)
        {
            AddRow(new Row { label = label, valueLabel = valueLabel, onConfirm = onConfirm });
        }

        private void AddRow(Row row)
        {
            TMP_Text text = Text(UI("Row", list), UITextKey.Prompt, row.label);
            text.raycastTarget = true;
            text.fontSize = 34f;
            text.richText = true;
            LayoutElement le = text.gameObject.AddComponent<LayoutElement>();
            le.preferredHeight = RowHeight;
            row.text = text;
            rows.Add(row);
            Refresh();
        }

        public void Show()
        {
            openedFrame = Time.frameCount;
            selected = Mathf.Clamp(selected, 0, Mathf.Max(0, rows.Count - 1));
            SetVisible(true);
            Canvas.ForceUpdateCanvases();
            EnsureSelectedVisible(true);
            Refresh();
        }

        public void Hide() => SetVisible(false);

        // ---------------------------------------------------------------- Girdi

        private void Update()
        {
            if (!Visible) return;
            if (footerText != null)
            {
                footerText.text = UIInput.UsingGamepad
                    ? "D-pad / sol çubuk gez  ·  A seç  ·  B geri"
                    : "W/S ya da oklar gez  ·  A/D değiştir  ·  Enter seç  ·  Esc geri";
            }
            AnimateScroll();
            if (Time.frameCount == openedFrame || rows.Count == 0) return;

            if (capture != null)
            {
                if (capture()) { capture = null; Refresh(); }
                return;
            }

            if (HandleScrollInput()) return;
            if (HandleMouse()) return;

            int v = Vertical();
            if (v != 0)
            {
                selected = (selected + v + rows.Count) % rows.Count;
                EnsureSelectedVisible(false);
                Refresh();
                Haptics.UiMove();
            }

            int h = Horizontal();
            if (h != 0 && rows[selected].onChange != null)
            {
                rows[selected].onChange(h);
                Refresh();
                Haptics.UiMove();
            }

            if (Confirm()) Activate();
            else if (Back() && OnBack != null) { Haptics.UiMove(); OnBack(); }
        }

        private void Activate()
        {
            if (selected < 0 || selected >= rows.Count || capture != null) return;
            Haptics.UiConfirm();
            rows[selected].onConfirm?.Invoke();
            Refresh();
        }

        /// <summary>Satır yazılarını ve vurguyu yeniler (seçenek değerleri değişince de çağrılır).</summary>
        public void Refresh()
        {
            for (int i = 0; i < rows.Count; i++)
            {
                Row r = rows[i];
                if (r.text == null) continue;
                string value = r.valueLabel != null ? r.valueLabel() : null;
                string label = string.IsNullOrEmpty(value) ? r.label : $"{r.label}:  <b>{value}</b>";
                bool sel = i == selected;
                if (sel && r.onChange != null) label = $"<color=#8a7f6a>‹</color>  {label}  <color=#8a7f6a>›</color>";
                r.text.text = sel ? $"<color=#f2c24f>{label}</color>" : label;
                r.text.transform.localScale = Vector3.one * (sel ? 1.08f : 1f);
            }
        }

        // ---------------------------------------------------------------- Fare

        [SerializeField, Tooltip("Değerli satırda bu orandan soldaki tıklama değeri azaltır.")]
        private float decreaseZone = 0.35f;

        private Vector2 lastMousePos;

        /// <summary>
        /// Fareyi doğrudan okur (olay sistemine bağlı değil, her sahnede çalışır).
        /// Üstüne gelinen satır seçilir; tıklama satırı çalıştırır ya da değerini değiştirir. Bir şey yaptıysa true.
        /// </summary>
        private bool HandleMouse()
        {
            Mouse mouse = Mouse.current;
            if (mouse == null) return false;
            Vector2 pos = mouse.position.ReadValue();
            bool moved = (pos - lastMousePos).sqrMagnitude > 1f;
            lastMousePos = pos;
            bool left = mouse.leftButton.wasPressedThisFrame;
            bool right = mouse.rightButton.wasPressedThisFrame;
            // Tekerlek dönünce imlecin altındaki satır değişebilir
            bool wheel = Mathf.Abs(mouse.scroll.ReadValue().y) > 0.01f || Mathf.Abs(scrollCurrent - scrollTarget) > 0.5f;
            if (!moved && !left && !right && !wheel) return false;
            if (wheel && !moved && !left && !right && UIInput.UsingGamepad) return false;

            int index = RowUnderPointer(pos, out float xRatio);
            if (index < 0) return false;

            if (index != selected)
            {
                selected = index;
                Refresh();
            }
            if (!left && !right) return false;

            Row row = rows[index];
            if (row.onChange != null)
            {
                int delta = right || xRatio < decreaseZone ? -1 : 1;
                row.onChange(delta);
                Haptics.UiMove();
                Refresh();
            }
            else if (left)
            {
                Activate();
            }
            return true;
        }

        /// <summary>İmlecin altındaki görünür satır (yoksa -1). xRatio: satır içinde soldan sağa 0–1.</summary>
        private int RowUnderPointer(Vector2 screenPos, out float xRatio)
        {
            xRatio = 0.5f;
            if (viewport == null || !RectTransformUtility.RectangleContainsScreenPoint(viewport, screenPos, null)) return -1;
            for (int i = 0; i < rows.Count; i++)
            {
                TMP_Text t = rows[i].text;
                if (t == null) continue;
                RectTransform rt = t.rectTransform;
                if (!RectTransformUtility.RectangleContainsScreenPoint(rt, screenPos, null)) continue;
                // Satırın ekranda görünen yazı genişliğine göre konum (‹ › işaretleri yazının iki ucunda)
                RectTransformUtility.ScreenPointToLocalPointInRectangle(rt, screenPos, null, out Vector2 local);
                float half = Mathf.Max(1f, Mathf.Min(t.preferredWidth, rt.rect.width) * 0.5f);
                xRatio = Mathf.Clamp01((local.x - rt.rect.center.x + half) / (2f * half));
                return i;
            }
            return -1;
        }

        // ---------------------------------------------------------------- Sayfa kaydırma

        [SerializeField, Tooltip("Tekerleğin bir çentiğinde kayan mesafe (satır).")] private float wheelRows = 1.5f;
        [SerializeField, Tooltip("Kaydırmanın hedefe yaklaşma hızı (büyüdükçe daha çabuk).")] private float scrollSmoothing = 14f;

        private float ViewHeight => viewport != null ? viewport.rect.height : 0f;
        private float ContentHeight => Mathf.Max(0f, rows.Count * RowStep - RowSpacing);
        private float MaxScroll => Mathf.Max(0f, ContentHeight - ViewHeight);

        /// <summary>Seçili satır görünür alanda değilse sayfayı ona doğru kaydırır (instant: animasyonsuz).</summary>
        private void EnsureSelectedVisible(bool instant)
        {
            float top = selected * RowStep;
            float bottom = top + RowHeight;
            if (top < scrollTarget) scrollTarget = top;
            else if (bottom > scrollTarget + ViewHeight) scrollTarget = bottom - ViewHeight;
            scrollTarget = Mathf.Clamp(scrollTarget, 0f, MaxScroll);
            if (instant) scrollCurrent = scrollTarget;
        }

        /// <summary>Tekerlek ve kaydırma çubuğu sürükleme. Bir şey yaptıysa true.</summary>
        private bool HandleScrollInput()
        {
            Mouse mouse = Mouse.current;
            if (mouse == null || MaxScroll <= 0f) { draggingThumb = false; return false; }

            float wheel = mouse.scroll.ReadValue().y;
            if (Mathf.Abs(wheel) > 0.01f)
            {
                scrollTarget = Mathf.Clamp(scrollTarget - Mathf.Sign(wheel) * wheelRows * RowStep, 0f, MaxScroll);
                return false; // üstüne gelinen satır seçimi yine çalışsın
            }

            Vector2 pos = mouse.position.ReadValue();
            if (mouse.leftButton.wasPressedThisFrame && scrollTrack != null)
            {
                // Çubuğun biraz genişletilmiş alanına tıklama: tutamacı yakala ya da oraya atla
                Rect hit = scrollTrack.rect;
                hit.xMin -= 16f;
                hit.xMax += 16f;
                RectTransformUtility.ScreenPointToLocalPointInRectangle(scrollTrack, pos, null, out Vector2 local);
                if (hit.Contains(local))
                {
                    draggingThumb = true;
                    float thumbTop = -scrollThumb.anchoredPosition.y;
                    float y = -(local.y - scrollTrack.rect.yMax);
                    dragOffset = y >= thumbTop && y <= thumbTop + scrollThumb.rect.height ? y - thumbTop : scrollThumb.rect.height * 0.5f;
                }
            }
            if (!mouse.leftButton.isPressed) draggingThumb = false;
            if (draggingThumb)
            {
                RectTransformUtility.ScreenPointToLocalPointInRectangle(scrollTrack, pos, null, out Vector2 local);
                float y = -(local.y - scrollTrack.rect.yMax) - dragOffset;
                float free = Mathf.Max(1f, scrollTrack.rect.height - scrollThumb.rect.height);
                scrollTarget = scrollCurrent = Mathf.Clamp01(y / free) * MaxScroll;
                return true;
            }
            return false;
        }

        /// <summary>Sayfayı hedefe yumuşakça taşır; kaydırma çubuğunu ve kenar işaretlerini günceller.</summary>
        private void AnimateScroll()
        {
            if (viewport == null || list == null) return;
            float max = MaxScroll;
            scrollTarget = Mathf.Clamp(scrollTarget, 0f, max);
            scrollCurrent = Mathf.Lerp(scrollCurrent, scrollTarget, 1f - Mathf.Exp(-scrollSmoothing * Time.unscaledDeltaTime));
            if (Mathf.Abs(scrollCurrent - scrollTarget) < 0.5f) scrollCurrent = scrollTarget;
            list.anchoredPosition = new Vector2(0f, scrollCurrent);

            if (moreAbove != null) moreAbove.enabled = scrollCurrent > 1f;
            if (moreBelow != null) moreBelow.enabled = scrollCurrent < max - 1f;

            if (scrollTrack != null)
            {
                bool show = max > 0f;
                scrollTrack.gameObject.SetActive(show);
                if (show)
                {
                    // Çubuk görünür alanın sağ kenarında durur (SetListTop ile birlikte kayar)
                    scrollTrack.anchoredPosition = viewport.anchoredPosition + new Vector2(viewport.rect.width * 0.5f + 20f, 0f);
                    scrollTrack.sizeDelta = new Vector2(8f, ViewHeight);
                    float h = Mathf.Max(40f, ViewHeight * ViewHeight / ContentHeight);
                    scrollThumb.sizeDelta = new Vector2(0f, h);
                    scrollThumb.anchoredPosition = new Vector2(0f, -(ViewHeight - h) * (scrollCurrent / max));
                }
            }
        }

        private int Vertical()
        {
            Keyboard kb = Keyboard.current;
            Gamepad pad = Gamepad.current;

            if (kb != null)
            {
                if (kb.upArrowKey.wasPressedThisFrame || kb.wKey.wasPressedThisFrame) return -1;
                if (kb.downArrowKey.wasPressedThisFrame || kb.sKey.wasPressedThisFrame) return 1;
            }
            if (pad != null)
            {
                if (pad.dpad.up.wasPressedThisFrame) return -1;
                if (pad.dpad.down.wasPressedThisFrame) return 1;
                float y = pad.leftStick.ReadValue().y;
                if (!stickLatchedY && Mathf.Abs(y) > 0.6f) { stickLatchedY = true; return y > 0f ? -1 : 1; }
                if (Mathf.Abs(y) < 0.3f) stickLatchedY = false;
            }
            return 0;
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
                if (!stickLatchedX && Mathf.Abs(x) > 0.6f) { stickLatchedX = true; return x > 0f ? 1 : -1; }
                if (Mathf.Abs(x) < 0.3f) stickLatchedX = false;
            }
            return 0;
        }

        private static bool Confirm()
        {
            Keyboard kb = Keyboard.current;
            Gamepad pad = Gamepad.current;
            return (kb != null && (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame))
                || (pad != null && pad.buttonSouth.wasPressedThisFrame);
        }

        private static bool Back()
        {
            Keyboard kb = Keyboard.current;
            Gamepad pad = Gamepad.current;
            return (kb != null && kb.escapeKey.wasPressedThisFrame) || (pad != null && (pad.buttonEast.wasPressedThisFrame || pad.startButton.wasPressedThisFrame));
        }

        private void SetVisible(bool visible)
        {
            group.alpha = visible ? 1f : 0f;
            group.blocksRaycasts = visible;
            group.interactable = visible;
        }

        // ---------------------------------------------------------------- Yardımcılar

        private static GameObject UI(string name, Transform parent)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return go;
        }

        private static void Stretch(GameObject go)
        {
            RectTransform rt = (RectTransform)go.transform;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
        }

        private static void Band(RectTransform rt, float yMin, float yMax)
        {
            rt.anchorMin = new Vector2(0f, 0.5f);
            rt.anchorMax = new Vector2(1f, 0.5f);
            rt.offsetMin = new Vector2(0f, yMin);
            rt.offsetMax = new Vector2(0f, yMax);
        }

        /// <summary>Görünür alanın üst ya da alt kenarına yapışık ince şerit.</summary>
        private static void Edge(RectTransform rt, bool top)
        {
            rt.anchorMin = new Vector2(0f, top ? 1f : 0f);
            rt.anchorMax = new Vector2(1f, top ? 1f : 0f);
            rt.pivot = new Vector2(0.5f, top ? 1f : 0f);
            rt.anchoredPosition = Vector2.zero;
            rt.sizeDelta = new Vector2(0f, 16f);
        }

        private static TMP_Text Text(GameObject go, UITextKey key, string value)
        {
            TextMeshProUGUI text = go.AddComponent<TextMeshProUGUI>();
            text.text = value;
            text.alignment = TextAlignmentOptions.Center;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.raycastTarget = false;
            ThemedText themed = go.AddComponent<ThemedText>();
            themed.Key = key;
            themed.Apply();
            return text;
        }
    }
}
