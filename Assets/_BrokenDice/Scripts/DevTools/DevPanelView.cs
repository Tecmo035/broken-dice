#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System;
using System.Collections.Generic;
using BrokenDice.UI;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace BrokenDice.DevTools
{
    /// <summary>
    /// Geliştirici panelinin görünümü: ekranın sol kenarında, kodla kurulan, UITheme uyumlu dikey liste.
    /// Satır türleri:
    ///   Başlık    : seçilmez, uzun metin satır kaydırır
    ///   Düğme     : tek hücre, panel genişliğinde
    ///   Seçenek   : "Etiket ............ ‹ değer ›" (etiket solda esner, oklar ve değer sağda sabit genişlikte)
    ///   Izgara    : yan yana düğmeler, sütun sayısı panel genişliğine göre (fazlası alt satıra geçer)
    /// Gezinme (oyun duraklatılmışken de çalışır):
    ///   Fare: üstüne gel, tıkla, tekerlekle kaydır
    ///   Klavye: oklar gez, Enter seç, PageUp/PageDown sekme (W/A/S/D ve Space oyuncuya kalır)
    ///   Kol: D-pad / sol çubuk gez, A seç, LB/RB sekme
    ///
    /// Yazılar tema anahtarlarını (ScreenTitle, Prompt, Hint) kurulumda bir kez uygular; boyutu panel belirler.
    /// ThemedText kullanılmaz: Editor'de temayı bir kare sonra yeniden uygulayıp paneldeki boyutları eziyordu.
    /// </summary>
    public class DevPanelView : MonoBehaviour
    {
        private class Cell
        {
            public Func<string> label;
            public Action onConfirm;
            public Image background;
            public TMP_Text text;
            public Color textColor;
        }

        private class Row
        {
            public RectTransform rect;
            public readonly List<Cell> cells = new List<Cell>();
            public Action<int> onChange;   // Seçenek satırı: sol/sağ değeri değiştirir
            public int mainCell;           // Seçili kalan hücre (seçenekte ortadaki değer)
        }

        private class DynamicText
        {
            public TMP_Text text;
            public Func<string> label;
        }

        /// <summary>Kayda yazılan düğmelerin sonuna eklenen etiket.</summary>
        public const string PermanentTag = "<color=#e0574c>[KALICI]</color>";

        [Header("Ölçüler (1920x1080 referansında)")]
        [SerializeField, Tooltip("Panelin genişliği.")] private float panelWidth = 540f;
        [SerializeField, Tooltip("Panelin iç boşluğu (sol/sağ).")] private int padding = 14;
        [SerializeField, Tooltip("Satır yüksekliği.")] private float rowHeight = 38f;
        [SerializeField, Tooltip("Seçenek satırındaki ok düğmelerinin genişliği.")] private float arrowWidth = 40f;
        [SerializeField, Tooltip("Seçenek satırındaki değer alanının genişliği.")] private float valueWidth = 150f;
        [SerializeField, Tooltip("Izgarada bir hücrenin en küçük genişliği (sütun sayısını belirler).")] private float gridMinCellWidth = 64f;

        [Header("Yazı boyutları")]
        [SerializeField] private float titleFontSize = 26f;
        [SerializeField] private float fontSize = 20f;
        [SerializeField] private float headerFontSize = 16f;
        [SerializeField] private float tabFontSize = 16f;
        [SerializeField] private float footerFontSize = 15f;
        [SerializeField, Tooltip("Uzun yazılar en fazla bu boyuta kadar küçülür.")] private float minFontSize = 14f;

        [Header("Renkler")]
        [SerializeField, Tooltip("Panel arka planının en düşük opaklığı (oyun arkadan görünüp yazıyı bozmasın).")] private float minBackgroundAlpha = 0.94f;
        [SerializeField] private Color cellColor = new Color(1f, 1f, 1f, 0.08f);
        [SerializeField] private Color selectedColor = new Color(0.95f, 0.76f, 0.31f, 0.95f);
        [SerializeField] private Color selectedTextColor = new Color(0.09f, 0.07f, 0.04f, 1f);
        [SerializeField, Tooltip("Ara başlıklar tema Hint renginden bu oranda açılır (koyu zeminde okunsun).")] private float headerLighten = 0.35f;

        private const float Spacing = 4f;

        private readonly List<Row> rows = new List<Row>();
        private readonly List<DynamicText> texts = new List<DynamicText>();
        private readonly List<Cell> tabs = new List<Cell>();

        private CanvasGroup group;
        private RectTransform panel;
        private RectTransform tabBar;
        private RectTransform content;
        private ScrollRect scroll;
        private TMP_Text footerText;
        private int selectedRow;
        private int selectedCell;
        private int activeTab;
        private bool stickLatchedX, stickLatchedY;
        private bool scrollToSelection;
        private Action<int> tabSelected;

        public bool Visible => group != null && group.alpha > 0.5f;

        /// <summary>Liste içeriğinin kullanılabilir genişliği (ızgara sütun sayısı için).</summary>
        private float ContentWidth => panelWidth - padding * 2f - 6f;

        // ---------------------------------------------------------------- Kurulum

        /// <summary>Kendi tuvaliyle paneli oluşturur (gizli başlar).</summary>
        public static DevPanelView Create(Transform parent)
        {
            GameObject go = new GameObject("DevPanelCanvas", typeof(RectTransform));
            go.transform.SetParent(parent, false);
            Canvas canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 500; // Menülerin üstünde, ekran karartmasının (1000) altında
            CanvasScaler scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            go.AddComponent<GraphicRaycaster>();

            DevPanelView view = go.AddComponent<DevPanelView>();
            view.group = go.AddComponent<CanvasGroup>();
            view.Build();
            view.SetVisible(false);
            return view;
        }

        private void Build()
        {
            // Sol kenarda, ekranın yüksekliği boyunca panel
            GameObject panelObj = UI("Panel", transform);
            panel = (RectTransform)panelObj.transform;
            panel.anchorMin = new Vector2(0f, 0f);
            panel.anchorMax = new Vector2(0f, 1f);
            panel.pivot = new Vector2(0f, 1f);
            panel.offsetMin = new Vector2(16f, 16f);
            panel.offsetMax = new Vector2(16f + panelWidth, -16f);

            // Tema görünümü bir kez uygulanır, sonra opaklık yükseltilir
            Image bg = panelObj.AddComponent<Image>();
            bg.raycastTarget = true;
            if (UITheme.Active != null) UITheme.Active.ApplyTo(bg, UIImageKey.PanelBackground);
            Color c = bg.color;
            c.a = Mathf.Max(c.a, minBackgroundAlpha);
            bg.color = c;

            VerticalLayoutGroup layout = panelObj.AddComponent<VerticalLayoutGroup>();
            layout.padding = new RectOffset(padding, padding, 12, 12);
            layout.spacing = 8f;
            layout.childControlWidth = layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;

            TMP_Text title = NewText(panel, UITextKey.ScreenTitle, titleFontSize, "GELİŞTİRİCİ PANELİ", TextAlignmentOptions.Center, true);
            Fixed(title.gameObject, 36f);

            // Sekme çubuğu
            GameObject bar = UI("Tabs", panel);
            tabBar = (RectTransform)bar.transform;
            HorizontalLayoutGroup h = bar.AddComponent<HorizontalLayoutGroup>();
            h.spacing = Spacing;
            h.childControlWidth = h.childControlHeight = true;
            h.childForceExpandWidth = true;
            h.childForceExpandHeight = true;
            Fixed(bar, 34f);

            // Kaydırılabilir liste: kalan bütün yükseklik
            GameObject scrollObj = UI("Scroll", panel);
            LayoutElement scrollLayout = scrollObj.AddComponent<LayoutElement>();
            scrollLayout.flexibleHeight = 1f;
            scrollLayout.minHeight = 120f;
            scroll = scrollObj.AddComponent<ScrollRect>();
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.inertia = false;
            scroll.scrollSensitivity = 30f;

            GameObject viewportObj = UI("Viewport", scrollObj.transform);
            RectTransform viewport = (RectTransform)viewportObj.transform;
            Stretch(viewport);
            viewport.pivot = new Vector2(0f, 1f);
            viewportObj.AddComponent<RectMask2D>();
            Image catcher = viewportObj.AddComponent<Image>();
            catcher.color = Color.clear; // Tekerlek boşluklarda da kaydırsın
            scroll.viewport = viewport;

            GameObject contentObj = UI("Content", viewport);
            content = (RectTransform)contentObj.transform;
            content.anchorMin = new Vector2(0f, 1f);
            content.anchorMax = new Vector2(1f, 1f);
            content.pivot = new Vector2(0f, 1f);
            content.sizeDelta = Vector2.zero;
            VerticalLayoutGroup list = contentObj.AddComponent<VerticalLayoutGroup>();
            list.spacing = 6f;
            list.padding = new RectOffset(0, 6, 0, 16); // Alt boşluk: son satır tam görünsün
            list.childControlWidth = list.childControlHeight = true;
            list.childForceExpandWidth = true;
            list.childForceExpandHeight = false;
            ContentSizeFitter fitter = contentObj.AddComponent<ContentSizeFitter>();
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            scroll.content = content;

            footerText = NewText(panel, UITextKey.Hint, footerFontSize, "", TextAlignmentOptions.Center, true);
            footerText.textWrappingMode = TextWrappingModes.Normal;
            footerText.color = Lighten(footerText.color);
            Fixed(footerText.gameObject, 44f);
        }

        // ---------------------------------------------------------------- Sekmeler

        /// <summary>Sekme düğmelerini kurar. Seçilince onSelected(indeks) çağrılır.</summary>
        public void SetTabs(IList<string> names, Action<int> onSelected)
        {
            tabSelected = onSelected;
            foreach (Cell t in tabs) if (t.background != null) Destroy(t.background.gameObject);
            tabs.Clear();

            for (int i = 0; i < names.Count; i++)
            {
                int index = i;
                string name = names[i];
                Cell cell = NewCell(tabBar, () => name, () => tabSelected?.Invoke(index), tabFontSize);
                // 6 sekme yan yana sığsın diye sekme yazısı gerekirse biraz daha küçülebilir
                cell.text.fontSizeMin = Mathf.Min(11f, tabFontSize);
                cell.background.GetComponent<LayoutElement>().flexibleWidth = 1f;
                MenuRowPointer pointer = cell.background.gameObject.AddComponent<MenuRowPointer>();
                pointer.Clicked = () => tabSelected?.Invoke(index);
                tabs.Add(cell);
            }
        }

        public void SetActiveTab(int index)
        {
            activeTab = index;
            RefreshLabels();
        }

        public void SetFooter(string text)
        {
            if (footerText != null && footerText.text != text) footerText.text = text;
        }

        // ---------------------------------------------------------------- Satırlar

        /// <summary>Listeyi temizler. keepSelection: aynı sekme yeniden kuruluyorsa seçim yerinde kalsın.</summary>
        public void Clear(bool keepSelection)
        {
            // Destroy kare sonunda çalışır: eski satırlar bu kare düzende kalıp yenileriyle üst üste binmesin
            for (int i = content.childCount - 1; i >= 0; i--)
            {
                GameObject child = content.GetChild(i).gameObject;
                child.SetActive(false);
                Destroy(child);
            }
            rows.Clear();
            texts.Clear();
            if (!keepSelection)
            {
                selectedRow = selectedCell = 0;
                content.anchoredPosition = Vector2.zero;
            }
        }

        /// <summary>Seçilemeyen ara başlık ya da bilgi satırı (uzun metin satır kaydırır).</summary>
        public void AddHeader(string text) => AddHeader(() => text);

        public void AddHeader(Func<string> label)
        {
            TMP_Text text = NewText(content, UITextKey.Hint, headerFontSize, label(), TextAlignmentOptions.BottomLeft, false);
            text.textWrappingMode = TextWrappingModes.Normal;
            text.overflowMode = TextOverflowModes.Overflow;
            text.color = Lighten(text.color);
            text.gameObject.AddComponent<LayoutElement>().minHeight = 26f;
            texts.Add(new DynamicText { text = text, label = label });
        }

        public void AddButton(string label, Action onClick) => AddButton(() => label, onClick);

        public void AddButton(Func<string> label, Action onClick)
        {
            Row row = NewRow();
            Cell cell = AddCell(row, label, onClick);
            Flexible(cell, 1f);
            Finish(row);
        }

        /// <summary>
        /// Seçenek satırı: "Etiket ..... ‹ değer ›". Sol/sağ (ya da oklara tıklama) onChange(-1 / +1) çağırır;
        /// değere tıklamak / seçmek +1 sayılır. Oklar ve değer sabit genişlikte, panelin içinde kalır.
        /// </summary>
        public void AddOption(string label, Func<string> value, Action<int> onChange) => AddOption(() => label, value, onChange);

        public void AddOption(Func<string> label, Func<string> value, Action<int> onChange)
        {
            Row row = NewRow();
            row.onChange = onChange;
            int rowIndex = rows.Count;

            // Etiket: solda, kalan genişliği alır, uzunsa küçülür
            GameObject labelObj = UI("Label", row.rect);
            LayoutElement le = labelObj.AddComponent<LayoutElement>();
            le.flexibleWidth = 1f;
            le.minWidth = 60f;
            Image hit = labelObj.AddComponent<Image>();
            hit.color = Color.clear; // Etikete gelince/tıklayınca satır seçilsin
            TMP_Text text = NewText(labelObj.transform, UITextKey.Prompt, fontSize, label(), TextAlignmentOptions.Left, true);
            Stretch((RectTransform)text.transform);
            ((RectTransform)text.transform).offsetMin = new Vector2(4f, 0f);
            texts.Add(new DynamicText { text = text, label = label });
            MenuRowPointer labelPointer = labelObj.AddComponent<MenuRowPointer>();
            labelPointer.Hovered = () => { if (!UIInput.UsingGamepad) Select(rowIndex, 1); };
            labelPointer.Clicked = () => Select(rowIndex, 1);

            Fixed(AddCell(row, () => "‹", () => onChange(-1)), arrowWidth);
            Fixed(AddCell(row, value, () => onChange(1)), valueWidth);
            Fixed(AddCell(row, () => "›", () => onChange(1)), arrowWidth);
            row.mainCell = 1;
            Finish(row);
        }

        /// <summary>
        /// Yan yana düğmeler (örn. 1-1 … 1-9). Sütun sayısı panel genişliğinden hesaplanır, fazlası alt satıra geçer.
        /// Son satır boşluklarla doldurulur ki bütün hücreler aynı genişlikte olsun.
        /// </summary>
        public void AddGrid(int count, Func<int, string> label, Action<int> onClick)
        {
            int columns = Mathf.Max(1, Mathf.FloorToInt((ContentWidth + Spacing) / (gridMinCellWidth + Spacing)));
            for (int start = 0; start < count; start += columns)
            {
                Row row = NewRow();
                for (int c = 0; c < columns; c++)
                {
                    int index = start + c;
                    if (index < count)
                    {
                        Flexible(AddCell(row, () => label(index), () => onClick(index)), 1f);
                    }
                    else
                    {
                        GameObject spacer = UI("Spacer", row.rect);
                        spacer.AddComponent<LayoutElement>().flexibleWidth = 1f;
                    }
                }
                Finish(row);
            }
        }

        private Row NewRow()
        {
            GameObject go = UI("Row", content);
            HorizontalLayoutGroup h = go.AddComponent<HorizontalLayoutGroup>();
            h.spacing = Spacing;
            h.childControlWidth = h.childControlHeight = true;
            // Genişlikler LayoutElement ile verilir; zorla eşit genişletme okları değer kadar büyütüyordu
            h.childForceExpandWidth = false;
            h.childForceExpandHeight = true;
            Fixed(go, rowHeight);
            return new Row { rect = (RectTransform)go.transform };
        }

        private Cell AddCell(Row row, Func<string> label, Action onConfirm)
        {
            Cell cell = NewCell(row.rect, label, onConfirm, fontSize);

            int rowIndex = rows.Count; // Satır Finish ile listeye bu indeksle eklenecek
            int cellIndex = row.cells.Count;
            MenuRowPointer pointer = cell.background.gameObject.AddComponent<MenuRowPointer>();
            pointer.Hovered = () =>
            {
                if (UIInput.UsingGamepad) return;
                Select(rowIndex, cellIndex);
            };
            pointer.Clicked = () =>
            {
                Select(rowIndex, cellIndex);
                Activate();
            };
            row.cells.Add(cell);
            return cell;
        }

        private void Finish(Row row)
        {
            rows.Add(row);
            selectedRow = Mathf.Clamp(selectedRow, 0, rows.Count - 1);
            // Seçili satır seçenekse vurgu oktan değil değerden başlasın
            if (selectedRow == rows.Count - 1) selectedCell = row.onChange != null ? row.mainCell : Mathf.Clamp(selectedCell, 0, row.cells.Count - 1);
        }

        private Cell NewCell(Transform parent, Func<string> label, Action onConfirm, float size)
        {
            GameObject go = UI("Cell", parent);
            Image img = go.AddComponent<Image>();
            img.color = cellColor;
            img.raycastTarget = true;
            go.AddComponent<LayoutElement>();

            TMP_Text text = NewText(go.transform, UITextKey.Prompt, size, label(), TextAlignmentOptions.Center, true);
            Stretch((RectTransform)text.transform);
            ((RectTransform)text.transform).offsetMin = new Vector2(4f, 0f);
            ((RectTransform)text.transform).offsetMax = new Vector2(-4f, 0f);

            return new Cell { label = label, onConfirm = onConfirm, background = img, text = text, textColor = text.color };
        }

        private static void Flexible(Cell cell, float weight)
        {
            LayoutElement le = cell.background.GetComponent<LayoutElement>();
            le.flexibleWidth = weight;
            le.minWidth = 0f;
        }

        private static void Fixed(Cell cell, float width)
        {
            LayoutElement le = cell.background.GetComponent<LayoutElement>();
            le.minWidth = le.preferredWidth = width;
            le.flexibleWidth = 0f;
        }

        // ---------------------------------------------------------------- Seçim ve yenileme

        private void Select(int row, int cell)
        {
            if (row < 0 || row >= rows.Count) return;
            selectedRow = row;
            selectedCell = Mathf.Clamp(cell, 0, rows[row].cells.Count - 1);
            RefreshLabels();
        }

        private void Activate()
        {
            if (selectedRow < 0 || selectedRow >= rows.Count) return;
            Row row = rows[selectedRow];
            if (selectedCell < 0 || selectedCell >= row.cells.Count) return;
            BrokenDice.Core.Haptics.UiConfirm();
            row.cells[selectedCell].onConfirm?.Invoke();
            RefreshLabels();
        }

        /// <summary>Bütün yazıları (değişen değerler dahil) ve seçim vurgusunu yeniler.</summary>
        public void RefreshLabels()
        {
            for (int r = 0; r < rows.Count; r++)
            {
                Row row = rows[r];
                for (int c = 0; c < row.cells.Count; c++)
                {
                    bool selected = r == selectedRow && c == selectedCell;
                    Paint(row.cells[c], selected);
                }
            }

            foreach (DynamicText t in texts) if (t.text != null) SetText(t.text, t.label());

            for (int i = 0; i < tabs.Count; i++) Paint(tabs[i], i == activeTab);
        }

        /// <summary>Seçili hücre: dolu amber zemin + koyu yazı (kol/klavyede belirgin olsun).</summary>
        private void Paint(Cell cell, bool selected)
        {
            if (cell.text == null) return;
            SetText(cell.text, cell.label());
            cell.background.color = selected ? selectedColor : cellColor;
            cell.text.color = selected ? selectedTextColor : cell.textColor;
        }

        private static void SetText(TMP_Text text, string value)
        {
            if (text.text != value) text.text = value;
        }

        private Color Lighten(Color color) => Color.Lerp(color, Color.white, headerLighten);

        // ---------------------------------------------------------------- Girdi

        /// <summary>Panel açıkken her karede DevPanel çağırır.</summary>
        public void HandleInput()
        {
            int tab = TabStep();
            if (tab != 0 && tabs.Count > 0)
            {
                tabSelected?.Invoke((activeTab + tab + tabs.Count) % tabs.Count);
                return;
            }
            if (rows.Count == 0) return;

            int v = Vertical();
            if (v != 0)
            {
                selectedRow = (selectedRow + v + rows.Count) % rows.Count;
                Row row = rows[selectedRow];
                selectedCell = row.onChange != null ? row.mainCell : Mathf.Clamp(selectedCell, 0, row.cells.Count - 1);
                scrollToSelection = true;
                RefreshLabels();
            }

            int h = Horizontal();
            if (h != 0)
            {
                Row row = rows[selectedRow];
                if (row.onChange != null)
                {
                    row.onChange(h);
                    RefreshLabels();
                }
                else if (row.cells.Count > 1)
                {
                    selectedCell = Mathf.Clamp(selectedCell + h, 0, row.cells.Count - 1);
                    RefreshLabels();
                }
            }

            if (Confirm()) Activate();
        }

        private void LateUpdate()
        {
            if (!scrollToSelection || !Visible || selectedRow >= rows.Count) return;
            scrollToSelection = false;
            Canvas.ForceUpdateCanvases();
            ScrollTo(rows[selectedRow].rect);
        }

        /// <summary>Klavye/kolla seçilen satır görünür alanın dışındaysa liste kaydırılır.</summary>
        private void ScrollTo(RectTransform target)
        {
            RectTransform viewport = scroll.viewport;
            Bounds b = RectTransformUtility.CalculateRelativeRectTransformBounds(viewport, target);
            Rect vr = viewport.rect;
            Vector2 pos = content.anchoredPosition;
            if (b.max.y > vr.yMax) pos.y -= b.max.y - vr.yMax;
            else if (b.min.y < vr.yMin) pos.y += vr.yMin - b.min.y + 8f;
            pos.y = Mathf.Clamp(pos.y, 0f, Mathf.Max(0f, content.rect.height - vr.height));
            content.anchoredPosition = pos;
        }

        private static int TabStep()
        {
            Keyboard kb = Keyboard.current;
            Gamepad pad = Gamepad.current;
            if ((kb != null && kb.pageUpKey.wasPressedThisFrame) || (pad != null && pad.leftShoulder.wasPressedThisFrame)) return -1;
            if ((kb != null && kb.pageDownKey.wasPressedThisFrame) || (pad != null && pad.rightShoulder.wasPressedThisFrame)) return 1;
            return 0;
        }

        private int Vertical()
        {
            Keyboard kb = Keyboard.current;
            Gamepad pad = Gamepad.current;
            if (kb != null)
            {
                if (kb.upArrowKey.wasPressedThisFrame) return -1;
                if (kb.downArrowKey.wasPressedThisFrame) return 1;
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
                if (kb.leftArrowKey.wasPressedThisFrame) return -1;
                if (kb.rightArrowKey.wasPressedThisFrame) return 1;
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
            return (kb != null && (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame))
                || (pad != null && pad.buttonSouth.wasPressedThisFrame);
        }

        // ---------------------------------------------------------------- Görünürlük

        public void SetVisible(bool visible)
        {
            group.alpha = visible ? 1f : 0f;
            group.blocksRaycasts = visible;
            group.interactable = visible;
            if (visible) RefreshLabels();
        }

        /// <summary>Ekran noktası panelin üstünde mi? (Düşman doğurma imleci panelin altını yok saysın.)</summary>
        public bool ContainsScreenPoint(Vector2 screenPoint)
        {
            return Visible && RectTransformUtility.RectangleContainsScreenPoint(panel, screenPoint, null);
        }

        // ---------------------------------------------------------------- Yardımcılar

        private static GameObject UI(string name, Transform parent)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return go;
        }

        private static void Stretch(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
        }

        /// <summary>Sabit yükseklik; esnemez (boş alanı kaydırma alanına bırakır).</summary>
        private static void Fixed(GameObject go, float height)
        {
            LayoutElement le = go.GetComponent<LayoutElement>();
            if (le == null) le = go.AddComponent<LayoutElement>();
            le.minHeight = le.preferredHeight = height;
            le.flexibleHeight = 0f;
        }

        /// <summary>
        /// Tema anahtarının yazı tipi ve rengini bir kez uygular, boyutu panel belirler.
        /// autoSize: sığmayan yazı minFontSize'a kadar küçülür.
        /// </summary>
        private TMP_Text NewText(Transform parent, UITextKey key, float size, string value, TextAlignmentOptions alignment, bool autoSize)
        {
            GameObject go = UI("Text", parent);
            TextMeshProUGUI text = go.AddComponent<TextMeshProUGUI>();
            if (UITheme.Active != null) UITheme.Active.ApplyTo(text, key);
            text.fontSize = size;
            text.enableAutoSizing = autoSize;
            text.fontSizeMax = size;
            text.fontSizeMin = Mathf.Min(minFontSize, size);
            text.alignment = alignment;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.overflowMode = TextOverflowModes.Ellipsis;
            text.richText = true;
            text.raycastTarget = false;
            text.text = value;
            return text;
        }
    }
}
#endif
