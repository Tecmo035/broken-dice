using BrokenDice.Dice;
using BrokenDice.Player;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace BrokenDice.UI
{
    /// <summary>
    /// Son zar çatlayınca açılan ekran. Şimdilik sahneyi baştan yükler;
    /// Sığınak'a dönüş Aşama 9'da bağlanacak.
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
            group.alpha = Mathf.Clamp01((timer - showDelay) / fadeTime);

            if (timer >= showDelay + fadeTime * 0.5f)
            {
                bool restart = (Keyboard.current != null && Keyboard.current.rKey.wasPressedThisFrame)
                               || (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame);
                if (restart) Restart();
            }
        }

        private void OnDied()
        {
            timer = 0f;
            group.blocksRaycasts = true;
        }

        private void Restart()
        {
            Time.timeScale = 1f;
            Scene scene = SceneManager.GetActiveScene();
            if (scene.buildIndex >= 0) SceneManager.LoadScene(scene.buildIndex);
            else SceneManager.LoadScene(scene.name);
        }
    }
}
