using System;
using BrokenDice.Audio;
using UnityEditor;
using UnityEngine;

namespace BrokenDice.EditorTools
{
    /// <summary>
    /// Bütün ses olayları için boş SoundEvent asset'lerini ve Ses Kütüphanesi'ni oluşturur (var olanlara dokunmaz).
    /// Klipler sonradan Audio/Olaylar altındaki asset'lere sürüklenip bırakılır.
    /// </summary>
    public static class SoundBuilder
    {
        private const string Root = "Assets/_BrokenDice";
        private const string EventDir = Root + "/Audio/Olaylar";
        private const string MusicDir = Root + "/Audio/Muzik";
        private const string LibraryPath = Root + "/Resources/Audio/SoundLibrary.asset";

        [MenuItem("Broken Dice/Ses Olaylarını Oluştur", priority = 45)]
        public static void BuildMenu()
        {
            EnsureFolder(EventDir);
            EnsureFolder(MusicDir);
            EnsureFolder(Root + "/Resources/Audio");

            SoundLibrary library = AssetDatabase.LoadAssetAtPath<SoundLibrary>(LibraryPath);
            if (library == null)
            {
                library = ScriptableObject.CreateInstance<SoundLibrary>();
                AssetDatabase.CreateAsset(library, LibraryPath);
            }

            int created = 0;
            foreach (SoundId id in Enum.GetValues(typeof(SoundId)))
            {
                bool ui = id == SoundId.MenuGezinme || id == SoundId.MenuSecim || id == SoundId.BossGirisKarti
                          || id == SoundId.NpcKatildi || id == SoundId.SatinAlma || id == SoundId.Reddedildi;
                // Sık çalan sesler (uyarı, dönme, uçuş) aynı anda az sayıda çalsın
                int max = id == SoundId.DusmanUyari || id == SoundId.ZarDonme || id == SoundId.ZarUcus ? 3 : 4;
                SoundEvent e = Ensure(EventDir + "/Ses_" + id + ".asset", ui ? SoundBus.Arayuz : SoundBus.Efekt, !ui, false, ui ? 2 : max, ref created);
                library.EditorEnsure(id, e);
            }

            SoundEvent menu = Ensure(MusicDir + "/Muzik_Menu.asset", SoundBus.Muzik, false, true, 1, ref created);
            SoundEvent sanctuary = Ensure(MusicDir + "/Muzik_Siginak.asset", SoundBus.Muzik, false, true, 1, ref created);
            SoundEvent sanctuaryAmb = Ensure(MusicDir + "/Ambiyans_Siginak.asset", SoundBus.Ambiyans, false, true, 1, ref created);
            SoundEvent dungeon = Ensure(MusicDir + "/Muzik_Mahzen.asset", SoundBus.Muzik, false, true, 1, ref created);
            SoundEvent dungeonAmb = Ensure(MusicDir + "/Ambiyans_Mahzen.asset", SoundBus.Ambiyans, false, true, 1, ref created);
            SoundEvent boss = Ensure(MusicDir + "/Muzik_Boss.asset", SoundBus.Muzik, false, true, 1, ref created);
            library.EditorSetMusic(menu, sanctuary, sanctuaryAmb, dungeon, dungeonAmb, boss);

            EditorUtility.SetDirty(library);
            AssetDatabase.SaveAssets();
            Debug.Log("[Broken Dice] Ses olayları hazır (" + created + " yeni asset). Klipleri " + EventDir + " ve " + MusicDir + " altındaki asset'lere sürükle.");
        }

        private static SoundEvent Ensure(string path, SoundBus bus, bool spatial, bool loop, int max, ref int created)
        {
            SoundEvent e = AssetDatabase.LoadAssetAtPath<SoundEvent>(path);
            if (e != null) return e;
            e = ScriptableObject.CreateInstance<SoundEvent>();
            e.EditorSetup(bus, spatial, loop, max);
            AssetDatabase.CreateAsset(e, path);
            created++;
            return e;
        }

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            System.IO.Directory.CreateDirectory(path);
            AssetDatabase.Refresh();
        }
    }
}
