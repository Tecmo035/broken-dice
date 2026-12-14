using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace BrokenDice.Core
{
    /// <summary>
    /// Görüntü ve erişilebilirlik ayarlarını oyun çalışırken uygular:
    /// ekran modu, çözünürlük, dikey senkron, FPS sınırı, URP kalite değerleri (gölge, kenar yumuşatma, çözünürlük ölçeği),
    /// parlaklık, arayüz ölçeği, FPS göstergesi ve arka planda ses kısma.
    /// Oyun açılırken kendini kurar; sahnelere eklemek gerekmez.
    /// Editörde değiştirilen URP ve kalite değerleri Play Mode bitince eski hâline döner (proje dosyaları değişmez).
    /// </summary>
    public class SettingsRuntime : MonoBehaviour
    {
        [SerializeField, Tooltip("Parlaklığın her adımında pozlama (EV) değişimi.")] private float exposurePerStep = 0.15f;
        [SerializeField, Tooltip("Arayüz tuvallerinin yeniden tarandığı aralık (gerçek zaman, sn). Sonradan açılan menüler de ölçeklenir.")] private float canvasScanInterval = 0.5f;
        [SerializeField, Tooltip("Gölge mesafeleri: düşük, orta (yüksek = projedeki değer).")] private Vector2 shadowDistances = new Vector2(20f, 35f);
        [SerializeField, Tooltip("Gölge çözünürlükleri: düşük, orta (yüksek = projedeki değer).")] private Vector2Int shadowResolutions = new Vector2Int(512, 1024);

        private static SettingsRuntime instance;

        // Projedeki URP ve kalite değerleri (Play Mode sonunda geri yüklenir; yüksek kalite bunları kullanır)
        private UniversalRenderPipelineAsset pipeline;
        private float originalRenderScale, originalShadowDistance;
        private int originalMsaa, originalShadowResolution, originalVSync, originalFrameRate;
        private bool captured;

        // Parlaklık için kodla kurulan genel Volume
        private Volume volume;
        private ColorAdjustments colorAdjustments;
        private Camera brightnessCamera;
        private bool cameraPostWasOn;

        // Arayüz ölçeği: her tuvalin özgün referans çözünürlüğü
        private readonly Dictionary<CanvasScaler, Vector2> scalers = new Dictionary<CanvasScaler, Vector2>();
        private readonly List<CanvasScaler> deadScalers = new List<CanvasScaler>();
        private float nextScan;

        // FPS göstergesi
        private TMP_Text fpsText;
        private float fpsSmoothed;
        private float fpsRefresh;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            if (instance != null) return;
            GameObject go = new GameObject("[SettingsRuntime]");
            DontDestroyOnLoad(go);
            instance = go.AddComponent<SettingsRuntime>();
        }

        private void Awake()
        {
            if (instance != null && instance != this) { Destroy(gameObject); return; }
            instance = this;
            CaptureOriginals();
            GameSettings.Changed += ApplyAll;
            SceneManager.sceneLoaded += OnSceneLoaded;
            ApplyAll();
        }

        private void OnDestroy()
        {
            GameSettings.Changed -= ApplyAll;
            SceneManager.sceneLoaded -= OnSceneLoaded;
            if (instance == this) instance = null;
        }

        private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            nextScan = 0f;
            ApplyBrightness();
        }

        private void ApplyAll()
        {
            ApplyDisplay();
            ApplyQuality();
            ApplyBrightness();
            ApplyUiScale(true);
            ApplyFpsCounter();
        }

        // ---------------------------------------------------------------- Ekran

        private void ApplyDisplay()
        {
            QualitySettings.vSyncCount = GameSettings.VSync ? 1 : 0;
            Application.targetFrameRate = GameSettings.FpsLimit > 0 ? GameSettings.FpsLimit : -1;

            // Editörde pencere ve çözünürlük değiştirilemez
            if (Application.isEditor) return;

            FullScreenMode mode = GameSettings.WindowMode == 0 ? FullScreenMode.ExclusiveFullScreen
                : GameSettings.WindowMode == 1 ? FullScreenMode.FullScreenWindow
                : FullScreenMode.Windowed;
            int w = GameSettings.ResolutionWidth;
            int h = GameSettings.ResolutionHeight;
            if (w <= 0 || h <= 0)
            {
                w = Screen.currentResolution.width;
                h = Screen.currentResolution.height;
            }
            if (Screen.width != w || Screen.height != h || Screen.fullScreenMode != mode) Screen.SetResolution(w, h, mode);
        }

        // ---------------------------------------------------------------- URP kalitesi

        private void CaptureOriginals()
        {
            pipeline = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            originalVSync = QualitySettings.vSyncCount;
            originalFrameRate = Application.targetFrameRate;
            if (pipeline == null) return;
            originalRenderScale = pipeline.renderScale;
            originalMsaa = pipeline.msaaSampleCount;
            originalShadowDistance = pipeline.shadowDistance;
            originalShadowResolution = pipeline.mainLightShadowmapResolution;
            captured = true;
        }

        private void ApplyQuality()
        {
            if (!captured) return;
            pipeline.renderScale = GameSettings.RenderScale;
            pipeline.msaaSampleCount = GameSettings.Msaa;
            switch (GameSettings.Shadows)
            {
                case 0:
                    pipeline.shadowDistance = 0f;
                    break;
                case 1:
                    pipeline.shadowDistance = shadowDistances.x;
                    pipeline.mainLightShadowmapResolution = shadowResolutions.x;
                    break;
                case 2:
                    pipeline.shadowDistance = shadowDistances.y;
                    pipeline.mainLightShadowmapResolution = shadowResolutions.y;
                    break;
                default:
                    pipeline.shadowDistance = originalShadowDistance;
                    pipeline.mainLightShadowmapResolution = originalShadowResolution;
                    break;
            }
        }

        private void OnApplicationQuit()
        {
            // Editörde Play Mode biterken proje ayarları ilk hâline döner
            QualitySettings.vSyncCount = originalVSync;
            Application.targetFrameRate = originalFrameRate;
            if (!captured) return;
            pipeline.renderScale = originalRenderScale;
            pipeline.msaaSampleCount = originalMsaa;
            pipeline.shadowDistance = originalShadowDistance;
            pipeline.mainLightShadowmapResolution = originalShadowResolution;
        }

        // ---------------------------------------------------------------- Parlaklık

        /// <summary>
        /// Parlaklık, kameranın post-processing'i üzerinden pozlama ile verilir.
        /// Ayar 0'dayken post-processing'e dokunulmaz (oyunun görünüşü değişmez).
        /// </summary>
        private void ApplyBrightness()
        {
            bool needed = GameSettings.Brightness != 0;
            Camera cam = Camera.main;

            // Kamera değiştiyse eskisinin ayarını geri ver
            if (brightnessCamera != null && brightnessCamera != cam) RestoreCameraPost();

            if (needed && volume == null)
            {
                GameObject go = new GameObject("Parlaklik");
                go.transform.SetParent(transform, false);
                volume = go.AddComponent<Volume>();
                volume.isGlobal = true;
                volume.priority = 1000f;
                VolumeProfile profile = ScriptableObject.CreateInstance<VolumeProfile>();
                colorAdjustments = profile.Add<ColorAdjustments>(true);
                volume.sharedProfile = profile;
            }
            if (volume != null)
            {
                volume.enabled = needed;
                colorAdjustments.postExposure.Override(GameSettings.Brightness * exposurePerStep);
            }

            if (cam == null) return;
            UniversalAdditionalCameraData data = cam.GetUniversalAdditionalCameraData();
            if (data == null) return;
            if (needed && brightnessCamera != cam)
            {
                brightnessCamera = cam;
                cameraPostWasOn = data.renderPostProcessing;
                data.renderPostProcessing = true;
            }
            else if (!needed && brightnessCamera == cam)
            {
                RestoreCameraPost();
            }
        }

        private void RestoreCameraPost()
        {
            if (brightnessCamera != null)
            {
                UniversalAdditionalCameraData data = brightnessCamera.GetUniversalAdditionalCameraData();
                if (data != null) data.renderPostProcessing = cameraPostWasOn;
            }
            brightnessCamera = null;
        }

        // ---------------------------------------------------------------- Arayüz ölçeği

        /// <summary>
        /// Ekran boyutuna göre ölçeklenen tuvallerin referans çözünürlüğünü ölçeğe böler
        /// (%120 → arayüz %20 büyük). Yeni açılan tuvaller düzenli taramayla yakalanır.
        /// </summary>
        private void ApplyUiScale(bool force)
        {
            float scale = GameSettings.UiScale;
            CanvasScaler[] found = FindObjectsByType<CanvasScaler>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            foreach (CanvasScaler s in found)
            {
                if (s.uiScaleMode != CanvasScaler.ScaleMode.ScaleWithScreenSize) continue;
                bool known = scalers.TryGetValue(s, out Vector2 original);
                if (!known)
                {
                    original = s.referenceResolution;
                    scalers[s] = original;
                }
                if (force || !known) s.referenceResolution = original / scale;
            }

            // Yok olan tuvalleri listeden çıkar
            deadScalers.Clear();
            foreach (CanvasScaler s in scalers.Keys) if (s == null) deadScalers.Add(s);
            foreach (CanvasScaler s in deadScalers) scalers.Remove(s);
        }

        // ---------------------------------------------------------------- FPS göstergesi

        private void ApplyFpsCounter()
        {
            if (GameSettings.ShowFps && fpsText == null)
            {
                GameObject go = new GameObject("FpsGostergesi", typeof(RectTransform));
                go.transform.SetParent(transform, false);
                Canvas canvas = go.AddComponent<Canvas>();
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                canvas.sortingOrder = 5000;
                CanvasScaler scaler = go.AddComponent<CanvasScaler>();
                scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                scaler.referenceResolution = new Vector2(1920f, 1080f);
                scaler.matchWidthOrHeight = 0.5f;

                GameObject t = new GameObject("Text", typeof(RectTransform));
                t.transform.SetParent(go.transform, false);
                RectTransform rt = (RectTransform)t.transform;
                rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0f, 1f);
                rt.anchoredPosition = new Vector2(16f, -12f);
                rt.sizeDelta = new Vector2(240f, 40f);
                TextMeshProUGUI tmp = t.AddComponent<TextMeshProUGUI>();
                tmp.fontSize = 22f;
                tmp.raycastTarget = false;
                tmp.alignment = TextAlignmentOptions.TopLeft;
                fpsText = tmp;
            }
            if (fpsText != null) fpsText.transform.parent.gameObject.SetActive(GameSettings.ShowFps);
        }

        // ---------------------------------------------------------------- Döngü

        private void Update()
        {
            if (Time.unscaledTime >= nextScan)
            {
                nextScan = Time.unscaledTime + canvasScanInterval;
                ApplyUiScale(false);
                if (GameSettings.Brightness != 0 && brightnessCamera != Camera.main) ApplyBrightness();
            }

            if (fpsText != null && GameSettings.ShowFps)
            {
                float dt = Mathf.Max(Time.unscaledDeltaTime, 0.0001f);
                fpsSmoothed = fpsSmoothed <= 0f ? 1f / dt : Mathf.Lerp(fpsSmoothed, 1f / dt, 0.1f);
                if (Time.unscaledTime >= fpsRefresh)
                {
                    fpsRefresh = Time.unscaledTime + 0.25f;
                    int fps = Mathf.RoundToInt(fpsSmoothed);
                    string color = fps >= 55 ? "#9be37a" : fps >= 30 ? "#f2c24f" : "#ff6b5a";
                    fpsText.text = $"<color={color}>{fps} FPS</color>";
                }
            }
        }

        private void OnApplicationFocus(bool focus)
        {
            // Ayarlar > Ses: oyun arka plandayken sesi kıs
            AudioListener.volume = focus || !GameSettings.MuteInBackground ? 1f : 0f;
        }
    }
}
