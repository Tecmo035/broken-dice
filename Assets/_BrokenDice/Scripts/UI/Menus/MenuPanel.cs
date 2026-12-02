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
    ///   Kol: D-pad / sol çubuk gez, A seç, B geri · Fare: üstüne gel, tıkla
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

        private readonly List<Row> rows = new List<Row>();
        private RectTransform list;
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

            GameObject listObj = UI("List", go.transform);
            panel.list = (RectTransform)listObj.transform;
            panel.list.anchorMin = panel.list.anchorMax = new Vector2(0.5f, 0.5f);
            panel.list.pivot = new Vector2(0.5f, 1f);
            panel.list.anchoredPosition = new Vector2(0f, 140f);
            panel.list.sizeDelta = new Vector2(900f, 600f);
            VerticalLayoutGroup v = listObj.AddComponent<VerticalLayoutGroup>();
            v.spacing = 10f;
            v.childAlignment = TextAnchor.UpperCenter;
            v.childControlWidth = v.childControlHeight = true;
            v.childForceExpandWidth = true;
            v.childForceExpandHeight = false;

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
            if (list != null) list.anchoredPosition = new Vector2(list.anchoredPosition.x, y);
        }

        public void Clear()
        {
            foreach (Row r in rows) if (r.text != null) Destroy(r.text.gameObject);
            rows.Clear();
            selected = 0;
        }

        public void AddButton(string label, Action onConfirm)
        {
            AddRow(new Row { label = label, onConfirm = onConfirm });
        }

        /// <summary>Sol/sağ ile değişen seçenek. onChange(-1 ya da +1); onaylamak da +1 sayılır.</summary>
        public void AddOption(string label, Func<string> valueLabel, Action<int> onChange)
        {
            AddRow(new Row { label = label, valueLabel = valueLabel, onChange = onChange, onConfirm = () => onChange(1) });
        }

        private void AddRow(Row row)
        {
            TMP_Text text = Text(UI("Row", list), UITextKey.Prompt, row.label);
            text.raycastTarget = true;
            text.fontSize = 34f;
            text.richText = true;
            LayoutElement le = text.gameObject.AddComponent<LayoutElement>();
            le.preferredHeight = 58f;
            MenuRowPointer pointer = text.gameObject.AddComponent<MenuRowPointer>();
            int index = rows.Count;
            pointer.Hovered = () => { if (!UIInput.UsingGamepad) { selected = index; Refresh(); } };
            pointer.Clicked = () => { selected = index; Activate(); };
            row.text = text;
            rows.Add(row);
            Refresh();
        }

        public void Show()
        {
            openedFrame = Time.frameCount;
            selected = Mathf.Clamp(selected, 0, Mathf.Max(0, rows.Count - 1));
            SetVisible(true);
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
            if (Time.frameCount == openedFrame || rows.Count == 0) return;

            int v = Vertical();
            if (v != 0)
            {
                selected = (selected + v + rows.Count) % rows.Count;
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
            if (selected < 0 || selected >= rows.Count) return;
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
                string label = r.valueLabel != null ? $"{r.label}:  <b>{r.valueLabel()}</b>" : r.label;
                bool sel = i == selected;
                if (sel && r.onChange != null) label = $"<color=#8a7f6a>‹</color>  {label}  <color=#8a7f6a>›</color>";
                r.text.text = sel ? $"<color=#f2c24f>{label}</color>" : label;
                r.text.transform.localScale = Vector3.one * (sel ? 1.08f : 1f);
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
