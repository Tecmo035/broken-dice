using UnityEngine;
using UnityEngine.SceneManagement;

namespace BrokenDice.Core
{
    /// <summary>
    /// Etkin kayıt yuvasının oynama süresini sayar (kayıt yuvası kartlarında gösterilir).
    /// Ana menüde ve oyun duraklatılmışken sayılmaz. Süre SaveSystem ile kayda yazılır.
    /// Oyun açılırken kendini kurar; sahnelere eklemek gerekmez.
    /// </summary>
    public class PlayTimeTracker : MonoBehaviour
    {
        [SerializeField, Tooltip("Süre sayılmayan sahne (ana menü).")] private string menuScene = "MainMenu";

        private static PlayTimeTracker instance;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            if (instance != null) return;
            GameObject go = new GameObject("[PlayTimeTracker]");
            DontDestroyOnLoad(go);
            instance = go.AddComponent<PlayTimeTracker>();
        }

        private void Update()
        {
            if (GamePause.IsPaused || SceneManager.GetActiveScene().name == menuScene) return;
            SaveSystem.PlaySeconds += Time.unscaledDeltaTime;
        }
    }
}
