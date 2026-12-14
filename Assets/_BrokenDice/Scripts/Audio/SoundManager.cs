using System.Collections.Generic;
using BrokenDice.Core;
using BrokenDice.Dungeons;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace BrokenDice.Audio
{
    /// <summary>
    /// Tek ses yöneticisi: sahne geçişlerinde yaşar, efektleri havuzdaki AudioSource'larla çalar,
    /// müzik ve ambiyansı yumuşak geçişle (crossfade) değiştirir. Ses düzeyleri GameSettings'ten uygulanır;
    /// SoundLibrary'de AudioMixer grupları verilmişse kaynaklar o gruplara yönlenir.
    /// Klipsiz ya da eksik olaylar sessizce geçilir.
    /// </summary>
    public class SoundManager : MonoBehaviour
    {
        [SerializeField, Tooltip("Efekt havuzundaki AudioSource sayısı.")] private int poolSize = 24;

        private static SoundManager instance;

        private class Voice
        {
            public AudioSource source;
            public SoundEvent sound;
            public float baseVolume;
        }

        private readonly List<Voice> voices = new List<Voice>();
        private readonly Dictionary<SoundEvent, float> lastPlayTime = new Dictionary<SoundEvent, float>();
        private SoundLibrary library;

        // Müzik ve ambiyans: ikişer kaynak, biri söner biri açılır
        private Layer music, ambience;
        private SoundEvent areaMusic;
        private bool bossActive;

        // ---------------------------------------------------------------- Geliştirici istatistiği

        /// <summary>Geliştirici paneli için: olay başına çalma sayısı ve klipsiz mi.</summary>
        public class Stat
        {
            public int count;
            public float lastTime = -1f;
            public bool missingClip;
            public bool missingAsset;
        }

        public static readonly Dictionary<SoundId, Stat> Stats = new Dictionary<SoundId, Stat>();

        // ---------------------------------------------------------------- Kurulum

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            EnsureInstance();
        }

        private static SoundManager EnsureInstance()
        {
            if (instance != null) return instance;
            GameObject go = new GameObject("[SoundManager]");
            DontDestroyOnLoad(go);
            instance = go.AddComponent<SoundManager>();
            return instance;
        }

        private void Awake()
        {
            if (instance != null && instance != this) { Destroy(gameObject); return; }
            instance = this;
            library = SoundLibrary.Load();
            for (int i = 0; i < poolSize; i++) voices.Add(new Voice { source = CreateSource("Efekt_" + i) });
            music = new Layer(CreateSource("Muzik_A"), CreateSource("Muzik_B"));
            ambience = new Layer(CreateSource("Ambiyans_A"), CreateSource("Ambiyans_B"));
            GameSettings.Changed += ApplyVolumes;
            SceneManager.sceneLoaded += OnSceneLoaded;
            OnSceneLoaded(SceneManager.GetActiveScene(), LoadSceneMode.Single);
        }

        private void OnDestroy()
        {
            GameSettings.Changed -= ApplyVolumes;
            SceneManager.sceneLoaded -= OnSceneLoaded;
            if (instance == this) instance = null;
        }

        private AudioSource CreateSource(string name)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(transform, false);
            AudioSource s = go.AddComponent<AudioSource>();
            s.playOnAwake = false;
            return s;
        }

        // ---------------------------------------------------------------- Efektler

        /// <summary>Kütüphanedeki olayı çalar (yoksa ya da klipsizse sessizce geçer).</summary>
        public static void Play(SoundId id, Vector3? position = null)
        {
            // Editörde (testler, editör araçları) ses yöneticisi kurulmaz
            if (!Application.isPlaying) return;
            SoundManager m = EnsureInstance();
            SoundEvent s = m.library != null ? m.library.Get(id) : null;
            if (!Stats.TryGetValue(id, out Stat stat)) Stats[id] = stat = new Stat();
            stat.count++;
            stat.lastTime = Time.unscaledTime;
            stat.missingAsset = s == null;
            stat.missingClip = s == null || !s.HasClips;
            if (s != null) m.PlayInternal(s, position);
        }

        /// <summary>Verilen olayı çalar (yoksa ya da klipsizse sessizce geçer).</summary>
        public static void Play(SoundEvent sound, Vector3? position)
        {
            if (sound == null || !Application.isPlaying) return;
            EnsureInstance().PlayInternal(sound, position);
        }

        private void PlayInternal(SoundEvent sound, Vector3? position)
        {
            AudioClip clip = sound.PickClip();
            if (clip == null) return;

            float now = Time.unscaledTime;
            if (lastPlayTime.TryGetValue(sound, out float last) && now - last < sound.Cooldown) return;

            // Aynı anda çalma sınırı: doluysa en eskisini kes
            Voice free = null, oldestSame = null;
            int sameCount = 0;
            foreach (Voice v in voices)
            {
                bool busy = v.source.isPlaying;
                if (!busy) { if (free == null) free = v; continue; }
                if (v.sound == sound)
                {
                    sameCount++;
                    if (oldestSame == null || v.source.time > oldestSame.source.time) oldestSame = v;
                }
            }
            if (sound.MaxInstances > 0 && sameCount >= sound.MaxInstances) free = oldestSame;
            if (free == null) return; // havuz dolu: bu ses atlanır

            lastPlayTime[sound] = now;
            AudioSource src = free.source;
            src.Stop();
            src.clip = clip;
            src.loop = false;
            src.pitch = sound.PickPitch();
            src.outputAudioMixerGroup = library != null ? library.GroupFor(sound.Bus) : null;
            bool spatial = sound.Spatial && position.HasValue;
            src.spatialBlend = spatial ? 1f : 0f;
            src.minDistance = sound.MinDistance;
            src.maxDistance = sound.MaxDistance;
            src.rolloffMode = AudioRolloffMode.Linear;
            src.transform.position = position ?? Vector3.zero;
            free.sound = sound;
            free.baseVolume = sound.PickVolume();
            src.volume = free.baseVolume * BusVolume(sound.Bus);
            src.Play();
        }

        // ---------------------------------------------------------------- Ses düzeyleri

        private static float BusVolume(SoundBus bus)
        {
            float master = GameSettings.MasterVolume;
            switch (bus)
            {
                case SoundBus.Muzik: return master * GameSettings.MusicVolume;
                case SoundBus.Ambiyans: return master * GameSettings.AmbienceVolume;
                case SoundBus.Arayuz: return master * GameSettings.UiVolume;
                default: return master * GameSettings.SfxVolume;
            }
        }

        private void ApplyVolumes()
        {
            foreach (Voice v in voices)
                if (v.source.isPlaying && v.sound != null) v.source.volume = v.baseVolume * BusVolume(v.sound.Bus);
            music?.ApplyVolume(BusVolume(SoundBus.Muzik));
            ambience?.ApplyVolume(BusVolume(SoundBus.Ambiyans));
        }

        // ---------------------------------------------------------------- Müzik ve ambiyans

        private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (mode != LoadSceneMode.Single) return;
            bossActive = false;
            if (library == null) return;

            SoundEvent amb;
            if (scene.name == "MainMenu")
            {
                areaMusic = library.MenuMusic;
                amb = null;
            }
            else if (scene.name == "Sanctuary")
            {
                areaMusic = library.SanctuaryMusic;
                amb = library.SanctuaryAmbience;
            }
            else
            {
                RealmDefinition realm = DungeonSession.Selected != null ? DungeonSession.Selected.realm : null;
                areaMusic = realm != null && realm.music != null ? realm.music : library.DefaultDungeonMusic;
                amb = realm != null && realm.ambience != null ? realm.ambience : library.DefaultDungeonAmbience;
            }
            music.CrossfadeTo(areaMusic, library);
            ambience.CrossfadeTo(amb, library);
        }

        /// <summary>Boss savaşı başladı: boss müziğine geçilir (giriş kartıyla birlikte çağrılır).</summary>
        public static void EnterBoss()
        {
            SoundManager m = EnsureInstance();
            if (m.bossActive || m.library == null || m.library.BossMusic == null) return;
            m.bossActive = true;
            m.music.CrossfadeTo(m.library.BossMusic, m.library);
        }

        /// <summary>Boss savaşı bitti: bölgenin müziğine dönülür.</summary>
        public static void ExitBoss()
        {
            if (instance == null || !instance.bossActive) return;
            instance.bossActive = false;
            instance.music.CrossfadeTo(instance.areaMusic, instance.library);
        }

        private void Update()
        {
            float dt = Time.unscaledDeltaTime;
            float fade = library != null ? library.CrossfadeTime : 1.5f;
            music.Tick(dt, fade, BusVolume(SoundBus.Muzik));
            ambience.Tick(dt, fade, BusVolume(SoundBus.Ambiyans));
        }

        /// <summary>İki kaynaklı döngü katmanı: yeni parça açılırken eskisi söner.</summary>
        private class Layer
        {
            private readonly AudioSource[] sources;
            private readonly float[] weights = new float[2];
            private readonly float[] baseVolumes = new float[2];
            private readonly SoundEvent[] playing = new SoundEvent[2];
            private int current;

            public Layer(AudioSource a, AudioSource b)
            {
                sources = new[] { a, b };
                foreach (AudioSource s in sources) { s.loop = true; s.spatialBlend = 0f; }
            }

            public void CrossfadeTo(SoundEvent sound, SoundLibrary library)
            {
                if (playing[current] == sound && (sound == null || sources[current].isPlaying)) return;
                AudioClip clip = sound != null ? sound.PickClip() : null;
                current = 1 - current;
                playing[current] = clip != null ? sound : null;
                AudioSource s = sources[current];
                s.Stop();
                if (clip == null) return; // klipsiz: eskisi söner, sessizlik
                s.clip = clip;
                s.pitch = 1f;
                s.outputAudioMixerGroup = library != null ? library.GroupFor(sound.Bus) : null;
                baseVolumes[current] = sound.PickVolume();
                weights[current] = 0f;
                s.volume = 0f;
                s.Play();
            }

            public void Tick(float dt, float fadeTime, float bus)
            {
                float step = fadeTime > 0f ? dt / fadeTime : 1f;
                for (int i = 0; i < 2; i++)
                {
                    float target = i == current && playing[i] != null ? 1f : 0f;
                    weights[i] = Mathf.MoveTowards(weights[i], target, step);
                    AudioSource s = sources[i];
                    if (weights[i] <= 0f && target == 0f) { if (s.isPlaying) s.Stop(); continue; }
                    s.volume = baseVolumes[i] * weights[i] * bus;
                }
            }

            public void ApplyVolume(float bus)
            {
                for (int i = 0; i < 2; i++) sources[i].volume = baseVolumes[i] * weights[i] * bus;
            }
        }
    }
}
