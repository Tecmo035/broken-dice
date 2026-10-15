using BrokenDice.Dice;
using BrokenDice.Player;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace BrokenDice.UI
{
    /// <summary>
    /// Son zar çatlayınca açılan ekran. Sığınak sahnesi Build Settings'teyse oraya döner,
    /// yoksa (test sahnesinde) aynı sahneyi baştan yükler. Ölünce Kırıntılar kaybolmaz: ölüm anında kaydedilir.
    /// </summary>
    [RequireComponent(typeof(CanvasGroup))]
    public class DeathScreen : MonoBehaviour
    {
        [SerializeField] private TMP_Text titleText;
        [SerializeField] private TMP_Text bodyText;
        [SerializeField] private TMP_Text hintText;

        [Header("Metinler")]
        [SerializeField] private string title = "Zarların kırıldı.";
        [SerializeField] private string body = "Kader seni geri çekiyor...";
        [SerializeField] private string hint = "[R] Yeniden dene";
        [SerializeField, Tooltip("Ölünce dönülecek Sığınak sahnesi.")] private string sanctuarySceneName = "Sanctuary";

        [Header("Zamanlama")]
        [SerializeField, Tooltip("Ölümden sonra ekranın gelmesi için bekleme.")] private float showDelay = 0.8f;
        [SerializeField] private float fadeTime = 0.6f;

        private CanvasGroup group;
        private DiceHand hand;
        private float timer = -1f;

        private void Awake()
        {
            group = GetComponent<CanvasGroup>();
            group.alpha = 0f;
            group.blocksRaycasts = false;
            group.interactable = false;

            if (titleText != null) titleText.text = title;
            if (bodyText != null) bodyText.text = body;
            if (hintText != null) hintText.text = hint;
        }

        private void OnDestroy()
        {
            if (hand != null) hand.Died -= OnDied;
        }

        private void Update()
        {
            if (hand == null && PlayerRoot.Instance != null)
            {
                hand = PlayerRoot.Instance.Dice;
                hand.Died += OnDied;
            }

            if (timer < 0f) return;

            timer += Time.unscaledDeltaTime;
            if (hintText != null)
            {
                bool toSanctuary = Application.CanStreamedLevelBeLoaded(sanctuarySceneName);
                hintText.text = toSanctuary
                    ? (UIInput.UsingGamepad ? "[A] Sığınak'a dön" : "[R] Sığınak'a dön")
                    : (UIInput.UsingGamepad ? "[A] Yeniden dene" : hint);
            }
            group.alpha = Mathf.Clamp01((timer - showDelay) / fadeTime);

            if (timer >= showDelay + fadeTime * 0.5f)
            {
                Gamepad pad = Gamepad.current;
                bool restart = (Keyboard.current != null && Keyboard.current.rKey.wasPressedThisFrame)
                               || (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame)
                               || (pad != null && (pad.buttonSouth.wasPressedThisFrame || pad.startButton.wasPressedThisFrame));
                if (restart) Restart();
            }
        }

        private void OnDied()
        {
            timer = 0f;
            group.blocksRaycasts = true;
            // Koşu özeti (ekonomi ölçümü için günlüğe de yazılır)
            BrokenDice.Core.RunStats.EndRun("Öldü");
            if (bodyText != null && BrokenDice.Core.RunStats.EnemiesKilled + BrokenDice.Core.RunStats.CurrencyEarned > 0)
            {
                bodyText.text = body + "\n<size=70%>" + BrokenDice.Core.RunStats.Summary() + "</size>";
            }
            BrokenDice.Core.SaveSystem.Save();
        }

        private void Restart()
        {
            BrokenDice.Core.GamePause.Clear();
            Time.timeScale = 1f;
            if (Application.CanStreamedLevelBeLoaded(sanctuarySceneName))
            {
                BrokenDice.Dungeons.DungeonSession.Selected = null;
                SceneManager.LoadScene(sanctuarySceneName);
                return;
            }
            Scene scene = SceneManager.GetActiveScene();
            if (scene.buildIndex >= 0) SceneManager.LoadScene(scene.buildIndex);
            else SceneManager.LoadScene(scene.name);
        }
    }
}
