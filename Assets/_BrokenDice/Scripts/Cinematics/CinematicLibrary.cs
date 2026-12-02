using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Timeline;

namespace BrokenDice.Cinematics
{
    /// <summary>Sinematik ikinci kez (ve sonrasında) oynarken ne olur?</summary>
    public enum CinematicRepeatMode
    {
        Tam,    // Her seferinde baştan sona oynar
        Kisa,   // Kısa başlangıç noktasından oynar (önceki kısmın sonucu anında uygulanır)
        Atla    // Hiç oynamaz; sadece sonucu uygulanır (kart, zincir vb.)
    }

    /// <summary>Oyundaki sinematik kimlikleri (Timeline asset'leri ve izlenme kaydı bu adlarla eşleşir).</summary>
    public static class CinematicIds
    {
        public const string IntroCadi = "Giris_CurukCadi";
        public const string IntroZarUstasi = "Giris_ZarUstasi";
        public const string IntroPeygamber = "Giris_SahtePeygamber";
        public const string FazCadi = "Faz_CurukCadi";
        public const string FazPeygamber = "Faz_SahtePeygamber";
        public const string UstaDuvarPatlatir = "ZarUstasi_DuvarPatlatir";
    }

    /// <summary>
    /// Sinematik listesi: kimlik → Timeline asset'i ve tekrar oynama ayarı.
    /// "Broken Dice/Geliştirici/Sinematikleri Kur" menüsü bunu Resources/Cinematics altında oluşturur.
    /// </summary>
    [CreateAssetMenu(menuName = "Broken Dice/Sinematik Listesi", fileName = "CinematicLibrary")]
    public class CinematicLibrary : ScriptableObject
    {
        public const string ResourcePath = "Cinematics/CinematicLibrary";

        [Serializable]
        public class Entry
        {
            [Tooltip("Sinematik kimliği (CinematicIds).")] public string id;
            [Tooltip("Oynanacak Timeline.")] public TimelineAsset timeline;
            [Tooltip("İlk izlemeden sonra nasıl oynasın?")] public CinematicRepeatMode repeatMode = CinematicRepeatMode.Kisa;
            [Tooltip("Kısa modda oynamaya başlanan saniye.")] public float shortStart;
            [Tooltip("Esc / Start / B ile atlanabilir mi?")] public bool skippable = true;
        }

        [SerializeField] private List<Entry> entries = new List<Entry>();

        public IReadOnlyList<Entry> Entries => entries;

        private static CinematicLibrary cached;

        public static CinematicLibrary Load()
        {
            if (cached == null) cached = Resources.Load<CinematicLibrary>(ResourcePath);
            return cached;
        }

        public Entry Find(string id)
        {
            foreach (Entry e in entries) if (e != null && e.id == id) return e;
            return null;
        }

#if UNITY_EDITOR
        /// <summary>Editör: kayıt ekler ya da timeline'ını günceller (ayarlar korunur).</summary>
        public Entry SetTimeline(string id, TimelineAsset timeline, float shortStart)
        {
            Entry e = Find(id);
            if (e == null)
            {
                e = new Entry { id = id, shortStart = shortStart };
                entries.Add(e);
            }
            e.timeline = timeline;
            return e;
        }
#endif
    }
}
