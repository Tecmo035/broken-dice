using System;
using System.Collections.Generic;
using BrokenDice.CameraSystem;
using BrokenDice.Core;
using BrokenDice.Player;
using BrokenDice.UI;
using TMPro;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.InputSystem;
using UnityEngine.Playables;
using UnityEngine.Timeline;
using UnityEngine.UI;

namespace BrokenDice.Cinematics
{
    /// <summary>
    /// Bir sinematiğin oyuncu kadrosu: odak, rollere bağlanan nesneler, adlı noktalar ve olay karşılıkları.
    /// </summary>
    public class CinematicCast
    {
        public Transform Focus;
        public readonly Dictionary<string, Transform> Actors = new Dictionary<string, Transform>();
        public readonly Dictionary<string, Vector3> Anchors = new Dictionary<string, Vector3>();
        public readonly Dictionary<string, Action> Events = new Dictionary<string, Action>();

        public CinematicCast(Transform focus) { Focus = focus; }

        public CinematicCast Actor(string role, Transform t) { if (t != null) Actors[role] = t; return this; }
        public CinematicCast Anchor(string name, Vector3 pos) { Anchors[name] = pos; return this; }
        public CinematicCast On(string key, Action action) { if (action != null) Events[key] = action; return this; }
    }

    /// <summary>
    /// Timeline sinematiklerini oynatır. Oynarken oyun GamePause ile durur (yapay zekâ, mermiler ve hasar donar,
    /// oyuncu girdisi kilitlenir), ekranda sinema şeritleri çıkar; Timeline gerçek zamanla oynar.
    /// Kamera: izometrik kamera bırakılır, Cinemachine sinematik kameralarına geçilir; sonda oyun görüntüsüne
    /// yumuşakça dönülür. Esc / kolda Start ya da B ile atlanır. İlk izlemeden sonra kısaltılır ya da atlanır.
    /// </summary>
    public class CinematicPlayer : MonoBehaviour
    {
        // Timeline'daki Cinemachine çekimlerinin bağlandığı kamera adları
        public const string CamWide = "Genis";
        public const string CamClose = "Yakin";
        public const string CamTarget = "Hedef";
        public const string AnchorTarget = "Hedef";

        [Header("Sinema şeritleri")]
        [SerializeField, Range(0f, 0.25f), Tooltip("Şerit yüksekliği (ekran yüksekliğine oran).")] private float barHeight = 0.11f;
        [SerializeField, Tooltip("Şeritlerin açılıp kapanma süresi (sn).")] private float barAnimTime = 0.35f;
        [SerializeField, Tooltip("Atlama tuşunun çalışmaya başladığı süre (sn); sinematiği açan tuş hemen atlamasın.")] private float skipDelay = 0.35f;

        [Header("Kameralar")]
        [SerializeField, Tooltip("Geniş çekimin ortografik boyutu.")] private float wideOrtho = 7.5f;
        [SerializeField, Tooltip("Yakın çekimin ortografik boyutu.")] private float closeOrtho = 4.2f;
        [SerializeField, Tooltip("Hedef çekiminin ortografik boyutu.")] private float targetOrtho = 6f;
        [SerializeField, Tooltip("Geniş çekimin oyun kamerasına göre yatay açı farkı (derece).")] private float wideYawOffset = -18f;
        [SerializeField, Tooltip("Yakın çekimin oyun kamerasına göre yatay açı farkı (derece).")] private float closeYawOffset = 22f;
        [SerializeField, Tooltip("Geniş çekimin bakış açısı (derece).")] private float widePitch = 42f;
        [SerializeField, Tooltip("Yakın çekimin bakış açısı (derece).")] private float closePitch = 28f;
        [SerializeField, Tooltip("Kameraların hedefe uzaklığı.")] private float cameraDistance = 30f;

        /// <summary>Şu an bir sinematik oynuyor mu?</summary>
        public static bool IsPlaying => instance != null && instance.playing;

        /// <summary>Sinematik oynarken gerçek zaman, yoksa oyun zamanı (sinematikte çalışan kod için).</summary>
        public static float DeltaTime => IsPlaying ? Time.unscaledDeltaTime : Time.deltaTime;

        /// <summary>Oyun kamerasının yatay açısı (sahne oyuncularının kamera yönüne göre hareketi için).</summary>
        public static float CameraYaw { get; private set; } = 45f;

        /// <summary>Son başlayan sinematiğin kimliği (geliştirici paneli için).</summary>
        public static string LastPlayedId { get; private set; }

        public static event Action<string> Started;
        public static event Action<string> Finished;

        private static CinematicPlayer instance;

        private bool playing;
        private string currentId;
        private CinematicLibrary.Entry entry;
        private CinematicCast cast;
        private Action onDone;
        private float elapsed;
        private readonly HashSet<string> firedEvents = new HashSet<string>();

        // Düşük kare hızında Timeline kısa klipleri atlayabilir: olaylar ve oyuncu klipleri zamana bakılarak da işlenir
        private readonly List<(TimelineClip clip, CinematicEventClip ev)> eventClips = new List<(TimelineClip, CinematicEventClip)>();
        private readonly List<(TimelineClip clip, ActorMoveClip move, Transform actor)> actorClips = new List<(TimelineClip, ActorMoveClip, Transform)>();
        private readonly HashSet<ActorMoveClip> handledClips = new HashSet<ActorMoveClip>();

        private PlayableDirector director;
        private CinemachineBrain brain;
        private IsometricCameraRig rig;
        private GameObject cameraRoot;
        private readonly List<(NavMeshAgent agent, bool updatePosition)> pausedAgents = new List<(NavMeshAgent, bool)>();

        // Sinema şeritleri
        private Canvas canvas;
        private RectTransform topBar, bottomBar;
        private CanvasGroup hintGroup;
        private float barValue;

        // ---------------------------------------------------------------- Dış arayüz

        /// <summary>
        /// Sinematiği oynatır. Sinematik yoksa ya da atlama modundaysa sonucu (fireOnSkip olaylar ve son konumlar)
        /// hemen uygulanır ve onDone çağrılır. Oynadıysa true.
        /// </summary>
        public static bool Play(string id, CinematicCast cast, Action onDone)
        {
            CinematicLibrary library = CinematicLibrary.Load();
            CinematicLibrary.Entry e = library != null ? library.Find(id) : null;
            if (e == null || e.timeline == null || IsPlaying)
            {
                onDone?.Invoke();
                return false;
            }

            bool seen = GameProgress.SeenCinematics.Contains(id);
            CinematicRepeatMode mode = seen ? e.repeatMode : CinematicRepeatMode.Tam;
            // Ayarlar > Oynanış: izlenmiş sinematikleri atla
            if (seen && GameSettings.SkipSeenCinematics) mode = CinematicRepeatMode.Atla;
            // Oyuncu ölüyse (ölüm ekranı açık) sinematik oynamaz, sadece sonucu uygulanır
            PlayerRoot player = PlayerRoot.Instance;
            if (player != null && !player.Dice.IsAlive) mode = CinematicRepeatMode.Atla;
            if (mode == CinematicRepeatMode.Atla)
            {
                // Hiç oynamadan sonucu uygula
                CinematicPlayer p = EnsureInstance();
                p.cast = cast;
                p.firedEvents.Clear();
                p.ApplySkippedUntil(e.timeline, double.MaxValue);
                p.cast = null;
                onDone?.Invoke();
                return false;
            }

            EnsureInstance().Begin(id, e, cast, mode == CinematicRepeatMode.Kisa ? e.shortStart : 0f, onDone);
            return true;
        }

        /// <summary>
        /// Boss giriş sinematiği: "KART" olayında (ya da sinematik oynamazsa sonunda) giriş kartı bir kez gösterilir.
        /// </summary>
        public static void PlayBossIntro(string id, Transform boss, Action showCard, CinematicCast cast = null)
        {
            bool shown = false;
            Action card = () =>
            {
                if (shown) return;
                shown = true;
                showCard?.Invoke();
            };
            cast = cast ?? new CinematicCast(boss);
            cast.Focus = boss;
            cast.Actor("Boss", boss).On("KART", card);
            Play(id, cast, card);
        }

        /// <summary>Olay izinden çağrılır.</summary>
        public static void FireEvent(string key)
        {
            if (instance == null || instance.cast == null || string.IsNullOrEmpty(key)) return;
            if (!instance.firedEvents.Add(key)) return;
            if (instance.cast.Events.TryGetValue(key, out Action a))
            {
                try { a?.Invoke(); }
                catch (Exception ex) { Debug.LogException(ex); }
            }
        }

        /// <summary>Oyuncu klibi Timeline tarafından oynamaya başladı (son durumu klibin kendisi uygular).</summary>
        public static void MarkClipStarted(ActorMoveClip clip)
        {
            if (instance != null && clip != null) instance.handledClips.Add(clip);
        }

        /// <summary>Oynayan sinematiğin adlı noktası (hedef yoksa false).</summary>
        public static bool TryGetAnchor(string name, out Vector3 pos)
        {
            pos = Vector3.zero;
            return instance != null && instance.cast != null && !string.IsNullOrEmpty(name) && instance.cast.Anchors.TryGetValue(name, out pos);
        }

        /// <summary>Oynayan sinematiği atlar (geliştirici paneli ve testler için de).</summary>
        public static void SkipCurrent()
        {
            if (IsPlaying) instance.Finish(true);
        }

        private static CinematicPlayer EnsureInstance()
        {
            if (instance != null) return instance;
            GameObject go = new GameObject("[CinematicPlayer]");
            instance = go.AddComponent<CinematicPlayer>();
            return instance;
        }

        // ---------------------------------------------------------------- Yaşam döngüsü

        private void Awake()
        {
            instance = this;
            director = gameObject.AddComponent<PlayableDirector>();
            director.playOnAwake = false;
            director.timeUpdateMode = DirectorUpdateMode.UnscaledGameTime;
            director.extrapolationMode = DirectorWrapMode.None;
            BuildLetterbox();
        }

        private void OnDestroy()
        {
            // Sahne kapanırken oynuyorsa oyunu kilitli bırakma
            if (playing)
            {
                playing = false;
                GamePause.Resume(this);
            }
            if (instance == this) instance = null;
        }

        private void Update()
        {
            float dt = Time.unscaledDeltaTime;
            float wanted = playing ? 1f : 0f;
            barValue = Mathf.MoveTowards(barValue, wanted, dt / Mathf.Max(0.01f, barAnimTime));
            ApplyLetterbox();
            if (!playing) return;

            elapsed += dt;
            if (hintGroup != null) hintGroup.alpha = entry.skippable ? Mathf.Clamp01((elapsed - skipDelay) / 0.3f) : 0f;

            if (entry.skippable && elapsed > skipDelay && SkipPressed())
            {
                Finish(true);
                return;
            }

            if (director.state != PlayState.Playing || director.time >= director.duration - 0.0001)
            {
                Finish(false);
                return;
            }
            CatchUp(director.time);
        }

        /// <summary>Zamanı gelmiş ama Timeline'ın atladığı olayları tetikler, hiç oynamamış bitmiş klipleri sonuçlandırır.</summary>
        private void CatchUp(double time)
        {
            foreach (var (clip, ev) in eventClips)
                if (clip.start <= time) FireEvent(ev.key);
            foreach (var (clip, move, actor) in actorClips)
            {
                if (clip.end > time || handledClips.Contains(move)) continue;
                handledClips.Add(move);
                move.ApplyFinal(actor);
            }
        }

        private static bool SkipPressed()
        {
            Keyboard kb = Keyboard.current;
            Gamepad pad = Gamepad.current;
            return (kb != null && kb.escapeKey.wasPressedThisFrame)
                   || (pad != null && (pad.startButton.wasPressedThisFrame || pad.buttonEast.wasPressedThisFrame));
        }

        // ---------------------------------------------------------------- Başlat / bitir

        private void Begin(string id, CinematicLibrary.Entry e, CinematicCast c, float startTime, Action done)
        {
            currentId = id;
            LastPlayedId = id;
            entry = e;
            cast = c ?? new CinematicCast(null);
            onDone = done;
            elapsed = 0f;
            firedEvents.Clear();
            playing = true;

            if (GameProgress.MarkCinematicSeen(id)) SaveSystem.Save();
            GamePause.Pause(this);

            SetupCameras();
            BindAndPlay(e.timeline, startTime);
            Started?.Invoke(id);
        }

        private void BindAndPlay(TimelineAsset timeline, double startTime)
        {
            director.playableAsset = timeline;
            pausedAgents.Clear();
            eventClips.Clear();
            actorClips.Clear();
            handledClips.Clear();
            foreach (TrackAsset track in timeline.GetOutputTracks())
            {
                if (track is CinemachineTrack)
                {
                    director.SetGenericBinding(track, brain);
                }
                else if (track is ActorMoveTrack)
                {
                    cast.Actors.TryGetValue(track.name, out Transform t);
                    director.SetGenericBinding(track, t);
                    if (t != null) PauseAgent(t);
                    foreach (TimelineClip clip in track.GetClips())
                        if (clip.asset is ActorMoveClip move && t != null && clip.end > startTime) actorClips.Add((clip, move, t));
                }
                else if (track is CinematicEventTrack)
                {
                    foreach (TimelineClip clip in track.GetClips())
                        if (clip.asset is CinematicEventClip ev && clip.start >= startTime) eventClips.Add((clip, ev));
                }
                else if (track is AnimationTrack)
                {
                    // Model ve animasyon gelince: rol adıyla adlandırılmış Animation Track, oyuncunun Animator'ına bağlanır
                    cast.Actors.TryGetValue(track.name, out Transform t);
                    director.SetGenericBinding(track, t != null ? t.GetComponentInChildren<Animator>() : null);
                }
            }

            // Kısa oynatma: başlangıçtan önceki kısmın sonucu hemen uygulanır
            if (startTime > 0) ApplySkippedUntil(timeline, startTime);

            director.RebuildGraph();
            director.time = startTime;
            director.Play();
        }

        private void Finish(bool skipped)
        {
            if (!playing) return;
            playing = false;

            double t = director.time;
            TimelineAsset timeline = entry != null ? entry.timeline : null;
            if (skipped && timeline != null)
            {
                CatchUp(t);
                director.Stop(); // oynayan klipler son durumlarına oturur
                ApplySkippedFrom(timeline, t);
            }
            else
            {
                if (director.state == PlayState.Playing) director.Stop();
                // Doğal bitiş: kaçırılmış olay ve klip kalmasın
                CatchUp(double.MaxValue);
            }
            director.playableAsset = null;

            RestoreAgents();
            TearDownCameras();
            GamePause.Resume(this);

            string id = currentId;
            Action done = onDone;
            onDone = null;
            cast = null;
            Finished?.Invoke(id);
            done?.Invoke();
        }

        /// <summary>Başlangıçtan until'e kadar bitmiş kliplerin sonucunu uygular (kısa oynatma ve atlama modu).</summary>
        private void ApplySkippedUntil(TimelineAsset timeline, double until)
        {
            ApplySkipped(timeline, clip => clip.end <= until || until == double.MaxValue);
        }

        /// <summary>Atlandığında: from anından sonra başlayacak kliplerin sonucunu uygular.</summary>
        private void ApplySkippedFrom(TimelineAsset timeline, double from)
        {
            ApplySkipped(timeline, clip => clip.start >= from || from <= 0);
        }

        private void ApplySkipped(TimelineAsset timeline, Func<TimelineClip, bool> include)
        {
            // Zaman sırasıyla: önce oyuncu son konumları, sonra kalıcı olaylar
            var clips = new List<(TimelineClip clip, TrackAsset track)>();
            foreach (TrackAsset track in timeline.GetOutputTracks())
                foreach (TimelineClip clip in track.GetClips())
                    if (include(clip)) clips.Add((clip, track));
            clips.Sort((a, b) => a.clip.start.CompareTo(b.clip.start));

            foreach (var (clip, track) in clips)
            {
                if (clip.asset is ActorMoveClip move && cast != null && cast.Actors.TryGetValue(track.name, out Transform t))
                    move.ApplyFinal(t);
                else if (clip.asset is CinematicEventClip ev && ev.fireOnSkip)
                    FireEvent(ev.key);
            }
        }

        // ---------------------------------------------------------------- Yapay zekâ gezinmesi

        private void PauseAgent(Transform t)
        {
            // Sahne oyuncusu kök konumundan hareket ettirilir: NavMeshAgent konumu geri yazmasın
            NavMeshAgent agent = t.GetComponent<NavMeshAgent>();
            if (agent == null || !agent.enabled) return;
            pausedAgents.Add((agent, agent.updatePosition));
            agent.updatePosition = false;
        }

        private void RestoreAgents()
        {
            foreach (var (agent, update) in pausedAgents)
            {
                if (agent == null) continue;
                if (agent.enabled && agent.isOnNavMesh) agent.Warp(agent.transform.position);
                agent.updatePosition = update;
            }
            pausedAgents.Clear();
        }

        // ---------------------------------------------------------------- Kameralar

        private void SetupCameras()
        {
            Camera cam = Camera.main;
            rig = IsometricCameraRig.Main;
            if (cam == null) return;

            CameraYaw = cam.transform.eulerAngles.y;
            brain = cam.GetComponent<CinemachineBrain>();
            if (brain == null) brain = cam.gameObject.AddComponent<CinemachineBrain>();
            brain.IgnoreTimeScale = true;
            brain.DefaultBlend = new CinemachineBlendDefinition(CinemachineBlendDefinition.Styles.EaseInOut, 0.5f);
            brain.enabled = true;

            cameraRoot = new GameObject("[SinematikKameralar]");
            Vector3 focus = cast.Focus != null ? cast.Focus.position : cam.transform.position + cam.transform.forward * cameraDistance;
            Vector3 target = cast.Anchors.TryGetValue(AnchorTarget, out Vector3 a) ? a : focus;

            CinemachineCamera wide = CreateShot(CamWide, focus + Vector3.up * 1f, CameraYaw + wideYawOffset, widePitch, wideOrtho, cam);
            CinemachineCamera close = CreateShot(CamClose, focus + Vector3.up * 1.6f, CameraYaw + closeYawOffset, closePitch, closeOrtho, cam);
            CinemachineCamera tgt = CreateShot(CamTarget, target + Vector3.up * 0.8f, CameraYaw, widePitch + 4f, targetOrtho, cam);
            director.SetReferenceValue(new PropertyName(CamWide), wide);
            director.SetReferenceValue(new PropertyName(CamClose), close);
            director.SetReferenceValue(new PropertyName(CamTarget), tgt);

            // Oyun görüntüsü: sinematiğin başı ve sonu buna yumuşakça bağlanır (en son açılan = Timeline dışı etkin kamera)
            CinemachineCamera game = new GameObject("Oyun").AddComponent<CinemachineCamera>();
            game.transform.SetParent(cameraRoot.transform, false);
            game.transform.SetPositionAndRotation(cam.transform.position, cam.transform.rotation);
            LensSettings lens = LensSettings.FromCamera(cam);
            game.Lens = lens;

            if (rig != null) rig.enabled = false;
        }

        private CinemachineCamera CreateShot(string name, Vector3 lookAt, float yaw, float pitch, float ortho, Camera cam)
        {
            CinemachineCamera vcam = new GameObject(name).AddComponent<CinemachineCamera>();
            vcam.transform.SetParent(cameraRoot.transform, false);
            Quaternion rot = Quaternion.Euler(pitch, yaw, 0f);
            vcam.transform.SetPositionAndRotation(lookAt - rot * Vector3.forward * cameraDistance, rot);
            LensSettings lens = LensSettings.FromCamera(cam);
            lens.OrthographicSize = ortho;
            vcam.Lens = lens;
            return vcam;
        }

        private void TearDownCameras()
        {
            if (cameraRoot != null) Destroy(cameraRoot);
            cameraRoot = null;
            if (brain != null) brain.enabled = false;
            if (rig != null)
            {
                rig.enabled = true;
                rig.SnapToTarget();
            }
        }

        // ---------------------------------------------------------------- Sinema şeritleri

        private void BuildLetterbox()
        {
            GameObject go = new GameObject("SinemaSeritleri", typeof(RectTransform));
            go.transform.SetParent(transform, false);
            canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 4; // boss giriş kartının (5) altında
            CanvasScaler scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            topBar = Bar("Ust", go.transform, 1f);
            bottomBar = Bar("Alt", go.transform, 0f);

            GameObject hint = new GameObject("AtlaIpucu", typeof(RectTransform));
            hint.transform.SetParent(bottomBar, false);
            RectTransform h = (RectTransform)hint.transform;
            h.anchorMin = new Vector2(1f, 0.5f);
            h.anchorMax = new Vector2(1f, 0.5f);
            h.pivot = new Vector2(1f, 0.5f);
            h.anchoredPosition = new Vector2(-40f, 0f);
            h.sizeDelta = new Vector2(500f, 40f);
            hintGroup = hint.AddComponent<CanvasGroup>();
            hintGroup.alpha = 0f;
            TextMeshProUGUI text = hint.AddComponent<TextMeshProUGUI>();
            text.text = "Esc / B: atla";
            text.alignment = TextAlignmentOptions.Right;
            text.raycastTarget = false;
            ThemedText themed = hint.AddComponent<ThemedText>();
            themed.Key = UITextKey.Hint;
            themed.Apply();
            text.fontSize = 24f;

            ApplyLetterbox();
        }

        private static RectTransform Bar(string name, Transform parent, float anchorY)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            Image img = go.AddComponent<Image>();
            img.color = Color.black;
            img.raycastTarget = false;
            RectTransform rt = (RectTransform)go.transform;
            rt.anchorMin = new Vector2(0f, anchorY);
            rt.anchorMax = new Vector2(1f, anchorY);
            rt.pivot = new Vector2(0.5f, anchorY);
            rt.anchoredPosition = Vector2.zero;
            return rt;
        }

        private void ApplyLetterbox()
        {
            if (canvas == null) return;
            canvas.enabled = barValue > 0.001f;
            float h = 1080f * barHeight * (barValue * barValue * (3f - 2f * barValue));
            topBar.sizeDelta = new Vector2(0f, h);
            bottomBar.sizeDelta = new Vector2(0f, h);
        }
    }
}
