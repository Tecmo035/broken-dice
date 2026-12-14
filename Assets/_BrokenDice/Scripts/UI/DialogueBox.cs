using System;
using BrokenDice.Core;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace BrokenDice.UI
{
    /// <summary>
    /// Ekranın altında satır satır ilerleyen diyalog kutusu (UITheme ile, kodla kurulur).
    /// İlerletme: klavyede E / Enter / Space ya da fare tıkı, kolda A ya da X. Son satırdan sonra kapanır ve geri çağırır.
    /// Kullanım: DialogueBox.Show("EĞİTMEN", satırlar, () => { ... });
    /// </summary>
    public class DialogueBox : MonoBehaviour
    {
        [SerializeField, Tooltip("Harflerin yazılma hızı (harf/sn, gerçek zaman). 0 = anında.")] private float charsPerSecond = 55f;

        private static DialogueBox instance;

        private CanvasGroup group;
        private TMP_Text nameText;
        private TMP_Text bodyText;
        private TMP_Text hintText;
        private string[] lines;
        private int index;
        private float revealed;
        private int openedFrame;
        private Action onFinished;

        /// <summary>Şu an bir diyalog açık mı?</summary>
        public static bool IsOpen => instance != null && instance.lines != null;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => instance = null;

        /// <summary>Diyalogu başlatır. Satır yoksa hemen bitirir.</summary>
        public static void Show(string speaker, string[] dialogueLines, Action finished)
        {
            if (dialogueLines == null || dialogueLines.Length == 0)
            {
                finished?.Invoke();
                return;
            }
            if (instance == null) instance = Build();
            instance.Begin(speaker, dialogueLines, finished);
        }

        private void Begin(string speaker, string[] dialogueLines, Action finished)
        {
            lines = dialogueLines;
            onFinished = finished;
            index = 0;
            revealed = 0f;
            openedFrame = Time.frameCount;
            nameText.text = speaker;
            group.alpha = 1f;
            group.blocksRaycasts = true;
            Refresh();
        }

        private void Update()
        {
            if (lines == null) return;

            if (charsPerSecond > 0f) revealed += Time.unscaledDeltaTime * charsPerSecond;
            else revealed = float.MaxValue;
            Refresh();

            hintText.text = UIInput.UsingGamepad ? "A  devam" : "E / Enter  devam";
            if (Time.frameCount == openedFrame || !AdvancePressed()) return;

            Haptics.UiMove();
            int length = lines[index].Length;
            if (revealed < length)
            {
                // İlk basış satırı tamamlar, ikincisi ilerletir
                revealed = length;
                Refresh();
                return;
            }

            index++;
            revealed = 0f;
            if (index >= lines.Length) Finish();
            else Refresh();
        }

        private void Finish()
        {
            lines = null;
            group.alpha = 0f;
            group.blocksRaycasts = false;
            Action done = onFinished;
            onFinished = null;
            done?.Invoke();
        }

        private void Refresh()
        {
            if (lines == null) return;
            bodyText.text = lines[index];
            bodyText.maxVisibleCharacters = Mathf.Min(lines[index].Length, Mathf.FloorToInt(revealed));
        }

        private static bool AdvancePressed()
        {
            Keyboard kb = Keyboard.current;
            Gamepad pad = Gamepad.current;
            Mouse mouse = Mouse.current;
            return BrokenDice.Core.KeyBindings.WasPressed(BrokenDice.Core.BindAction.Etkilesim)
                || (kb != null && (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame))
                || (pad != null && (pad.buttonSouth.wasPressedThisFrame || pad.buttonWest.wasPressedThisFrame))
                || (mouse != null && mouse.leftButton.wasPressedThisFrame);
        }

        private void OnDestroy()
        {
            if (instance == this) instance = null;
        }

        // ---------------------------------------------------------------- Kurulum

        private static DialogueBox Build()
        {
            GameObject go = new GameObject("[DialogueBox]", typeof(RectTransform));
            Canvas canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 50;
            CanvasScaler scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            go.AddComponent<GraphicRaycaster>();

            DialogueBox box = go.AddComponent<DialogueBox>();
            box.group = go.AddComponent<CanvasGroup>();
            box.group.alpha = 0f;
            box.group.blocksRaycasts = false;

            // Alt ortada panel
            GameObject panel = new GameObject("Panel", typeof(RectTransform));
            panel.transform.SetParent(go.transform, false);
            RectTransform prt = (RectTransform)panel.transform;
            prt.anchorMin = prt.anchorMax = prt.pivot = new Vector2(0.5f, 0f);
            prt.anchoredPosition = new Vector2(0f, 90f);
            prt.sizeDelta = new Vector2(1240f, 230f);
            panel.AddComponent<Image>();
            ThemedImage bg = panel.AddComponent<ThemedImage>();
            bg.Key = UIImageKey.PanelBackground;
            bg.Apply();

            box.nameText = Text(panel.transform, "Name", UITextKey.ScreenTitle, new Vector2(40f, -20f), new Vector2(-40f, -70f), TextAlignmentOptions.Left);
            box.nameText.fontSize = 34f;
            box.bodyText = Text(panel.transform, "Body", UITextKey.Body, new Vector2(40f, -80f), new Vector2(-40f, -190f), TextAlignmentOptions.TopLeft);
            box.bodyText.textWrappingMode = TextWrappingModes.Normal;
            box.hintText = Text(panel.transform, "Hint", UITextKey.Hint, new Vector2(40f, -190f), new Vector2(-40f, -225f), TextAlignmentOptions.Right);
            return box;
        }

        /// <summary>Panelin üstünden ölçülen yatay bant (offset: sol-üst, sağ-alt).</summary>
        private static TMP_Text Text(Transform parent, string name, UITextKey key, Vector2 topLeft, Vector2 bottomRight, TextAlignmentOptions align)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            RectTransform rt = (RectTransform)go.transform;
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(1f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.offsetMin = new Vector2(topLeft.x, bottomRight.y);
            rt.offsetMax = new Vector2(bottomRight.x, topLeft.y);
            TextMeshProUGUI text = go.AddComponent<TextMeshProUGUI>();
            text.alignment = align;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.raycastTarget = false;
            ThemedText themed = go.AddComponent<ThemedText>();
            themed.Key = key;
            themed.Apply();
            return text;
        }
    }
}
