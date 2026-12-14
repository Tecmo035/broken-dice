using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Audio;

namespace BrokenDice.Audio
{
    /// <summary>Oyundaki tek seferlik ses olayları (asset adları "Ses_" + bu ad).</summary>
    public enum SoundId
    {
        ZarAtma,
        ZarUcus,
        DusmanaCarpma,
        ZarDonme,
        Sonuc,
        Kritik,
        KomboCift,
        KomboSeri,
        KomboUclu,
        Yakalama,
        GeriCagirma,
        ZarCatlama,
        CatlakZarToplama,
        CatlakZarKaybolma,
        Dash,
        HasarAlma,
        Olum,
        DusmanUyari,
        DusmanOlum,
        SandikAcma,
        KirintiToplama,
        KapiAcilma,
        MenuGezinme,
        MenuSecim,
        BossGirisKarti,
        // Yeni olaylar hep sona eklenir: kütüphanedeki kayıtlar sayı olarak saklanıyor
        AgirAtis,       // ağır saldırı bırakıldı (1-3 zar)
        OfkeDolu,       // öfke barı doldu
        UltiAktif,      // ulti açıldı
        BossFazGecis,   // boss 2. faza geçti
        NpcKatildi,     // kurtarılan NPC Sığınak'a katıldı
        ParcaYerlesme,  // parça sunaktaki yuvasına oturdu
        SatinAlma,      // Kırıntı harcandı (Sığınak alışverişi)
        Reddedildi,     // yapılamayan işlem (yetersiz Kırıntı, kilitli kart)
        KorSevme        // Sığınak'ta Kor (tilki) sevildi
    }

    /// <summary>
    /// Ses olaylarının listesi, Sığınak / menü / boss müzikleri ve isteğe bağlı AudioMixer grupları.
    /// "Broken Dice/Ses Olaylarını Oluştur" bunu Resources/Audio altında kurar. Diyar müziği RealmDefinition'da.
    /// </summary>
    [CreateAssetMenu(menuName = "Broken Dice/Ses Kütüphanesi", fileName = "SoundLibrary")]
    public class SoundLibrary : ScriptableObject
    {
        public const string ResourcePath = "Audio/SoundLibrary";

        [Serializable]
        public class Entry
        {
            public SoundId id;
            public SoundEvent sound;
        }

        [Header("Efekt ve arayüz olayları")]
        [SerializeField] private List<Entry> events = new List<Entry>();

        [Header("Müzik ve ambiyans")]
        [SerializeField] private SoundEvent menuMusic;
        [SerializeField] private SoundEvent sanctuaryMusic;
        [SerializeField] private SoundEvent sanctuaryAmbience;
        [Tooltip("Diyarın kendi müziği yoksa zindanda çalar.")] [SerializeField] private SoundEvent defaultDungeonMusic;
        [Tooltip("Diyarın kendi ambiyansı yoksa zindanda çalar.")] [SerializeField] private SoundEvent defaultDungeonAmbience;
        [SerializeField] private SoundEvent bossMusic;
        [Tooltip("Müzik ve ambiyans geçiş süresi (sn).")] [SerializeField, Min(0f)] private float crossfadeTime = 1.5f;

        [Header("AudioMixer (isteğe bağlı)")]
        [Tooltip("Boşsa sesler doğrudan çıkar; ses düzeyleri ayarlardan yine uygulanır.")]
        [SerializeField] private AudioMixerGroup efektGroup;
        [SerializeField] private AudioMixerGroup muzikGroup;
        [SerializeField] private AudioMixerGroup ambiyansGroup;
        [SerializeField] private AudioMixerGroup arayuzGroup;

        public IReadOnlyList<Entry> Events => events;
        public SoundEvent MenuMusic => menuMusic;
        public SoundEvent SanctuaryMusic => sanctuaryMusic;
        public SoundEvent SanctuaryAmbience => sanctuaryAmbience;
        public SoundEvent DefaultDungeonMusic => defaultDungeonMusic;
        public SoundEvent DefaultDungeonAmbience => defaultDungeonAmbience;
        public SoundEvent BossMusic => bossMusic;
        public float CrossfadeTime => crossfadeTime;

        private Dictionary<SoundId, SoundEvent> lookup;

        public SoundEvent Get(SoundId id)
        {
            if (lookup == null)
            {
                lookup = new Dictionary<SoundId, SoundEvent>();
                foreach (Entry e in events) if (e != null && e.sound != null) lookup[e.id] = e.sound;
            }
            lookup.TryGetValue(id, out SoundEvent s);
            return s;
        }

        public AudioMixerGroup GroupFor(SoundBus bus)
        {
            switch (bus)
            {
                case SoundBus.Muzik: return muzikGroup;
                case SoundBus.Ambiyans: return ambiyansGroup;
                case SoundBus.Arayuz: return arayuzGroup;
                default: return efektGroup;
            }
        }

        private static SoundLibrary cached;

        public static SoundLibrary Load()
        {
            if (cached == null) cached = Resources.Load<SoundLibrary>(ResourcePath);
            return cached;
        }

#if UNITY_EDITOR
        /// <summary>Editör: olay girdisini ekler (varsa dokunmaz).</summary>
        public void EditorEnsure(SoundId id, SoundEvent sound)
        {
            foreach (Entry e in events)
                if (e.id == id) { if (e.sound == null) e.sound = sound; return; }
            events.Add(new Entry { id = id, sound = sound });
            lookup = null;
        }

        public void EditorSetMusic(SoundEvent menu, SoundEvent sanctuary, SoundEvent sanctuaryAmb, SoundEvent dungeon, SoundEvent dungeonAmb, SoundEvent boss)
        {
            if (menuMusic == null) menuMusic = menu;
            if (sanctuaryMusic == null) sanctuaryMusic = sanctuary;
            if (sanctuaryAmbience == null) sanctuaryAmbience = sanctuaryAmb;
            if (defaultDungeonMusic == null) defaultDungeonMusic = dungeon;
            if (defaultDungeonAmbience == null) defaultDungeonAmbience = dungeonAmb;
            if (bossMusic == null) bossMusic = boss;
        }
#endif
    }
}
