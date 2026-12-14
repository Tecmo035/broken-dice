using BrokenDice.Core;
using BrokenDice.Player;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace BrokenDice.UI
{
    /// <summary>
    /// Sağ altta küçük tuş ipuçları. Kol ya da klavye kullanımına göre değişir.
    /// Ayarlar > Tuş ipuçları ile kapatılabilir; oyun duraklatılmışken gizlenir.
    /// </summary>
    public class ControlsHint : MonoBehaviour
    {
        private CanvasGroup group;
        private TMP_Text text;
        private bool lastPad;
        private bool built;

        private void Start()
        {
            GameObject go = new GameObject("ControlsHintCanvas", typeof(RectTransform));
            go.transform.SetParent(transform, false);
            Canvas canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 2;
            CanvasScaler scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            group = go.AddComponent<CanvasGroup>();
            group.blocksRaycasts = false;

            GameObject t = new GameObject("Text", typeof(RectTransform));
            t.transform.SetParent(go.transform, false);
            RectTransform rt = (RectTransform)t.transform;
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(1f, 0f);
            rt.anchoredPosition = new Vector2(-32f, 32f);
            rt.sizeDelta = new Vector2(520f, 200f);
            TextMeshProUGUI tmp = t.AddComponent<TextMeshProUGUI>();
            tmp.alignment = TextAlignmentOptions.BottomRight;
            tmp.raycastTarget = false;
            tmp.richText = true;
            ThemedText themed = t.AddComponent<ThemedText>();
            themed.Key = UITextKey.Hint;
            themed.Apply();
            tmp.fontSize = 20f;
            text = tmp;
            built = true;
            Refresh(true);
            // Tuş ataması değişince ipucu yazısı yenilenir
            GameSettings.Changed += OnSettingsChanged;
        }

        private void OnDestroy() => GameSettings.Changed -= OnSettingsChanged;

        private void OnSettingsChanged() => Refresh(true);

        private void Update()
        {
            if (!built) return;
            bool show = GameSettings.ShowHints && !GamePause.IsPaused && PlayerRoot.Instance != null && PlayerRoot.Instance.Dice.IsAlive;
            group.alpha = Mathf.MoveTowards(group.alpha, show ? 0.85f : 0f, Time.unscaledDeltaTime * 4f);
            if (UIInput.UsingGamepad != lastPad) Refresh(false);
        }

        private void Refresh(bool force)
        {
            lastPad = UIInput.UsingGamepad;
            string k(string key) => $"<color=#f2c24f>{key}</color>";
            text.text = lastPad
                ? $"{k("RT")} zar at (tut: ağır)   {k("LT")} geri çağır\n{k("A")} dash   {k("X")} etkileşim   {k("Y")} öfke   {k("Start")} menü"
                : $"{k("Sol tık")} zar at (tut: ağır)   {k("Sağ tık / " + KeyBindings.DisplayName(BindAction.GeriCagirma))} geri çağır\n"
                  + $"{k(KeyBindings.DisplayName(BindAction.Kacinma))} dash   {k(KeyBindings.DisplayName(BindAction.Etkilesim))} etkileşim   "
                  + $"{k(KeyBindings.DisplayName(BindAction.Ofke))} öfke   {k("Esc")} menü";
        }
    }
}
