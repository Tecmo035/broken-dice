using BrokenDice.Cinematics;
using Unity.Cinemachine;
using UnityEditor;
using UnityEngine;
using UnityEngine.Timeline;

namespace BrokenDice.EditorTools
{
    /// <summary>
    /// Boss sinematiklerinin Timeline asset'lerini ve Sinematik Listesi'ni kurar.
    /// Timeline'lar her çalıştırmada yeniden üretilir (elle düzenlediysen önce kopyala); listedeki tekrar ayarları korunur.
    /// İzler: Kamera (Cinemachine çekimleri: Genis / Yakin / Hedef), rol adlı oyuncu izleri (Boss, Ek1), Olaylar.
    /// Model ve animasyon gelince: rol adıyla bir Animation Track ekle, oyuncunun Animator'ına bağlanır.
    /// </summary>
    public static class CinematicBuilder
    {
        private const string Root = "Assets/_BrokenDice";
        private const string TimelineDir = Root + "/Cinematics";
        private const string LibraryPath = Root + "/Resources/Cinematics/CinematicLibrary.asset";

        [MenuItem("Broken Dice/Geliştirici/Sinematikleri Kur", priority = 6)]
        public static void BuildMenu()
        {
            EnsureFolder(TimelineDir);
            EnsureFolder(Root + "/Resources/Cinematics");

            CinematicLibrary library = AssetDatabase.LoadAssetAtPath<CinematicLibrary>(LibraryPath);
            if (library == null)
            {
                library = ScriptableObject.CreateInstance<CinematicLibrary>();
                AssetDatabase.CreateAsset(library, LibraryPath);
            }

            // Standart boss girişi: geniş çekim → boss'a yaklaşma → boss hareketi → kart
            library.SetTimeline(CinematicIds.IntroCadi, BuildIntro(CinematicIds.IntroCadi), 1.9f);
            library.SetTimeline(CinematicIds.IntroZarUstasi, BuildIntro(CinematicIds.IntroZarUstasi), 1.9f);
            library.SetTimeline(CinematicIds.IntroPeygamber, BuildProphetIntro(), 3.6f);
            library.SetTimeline(CinematicIds.FazPeygamber, BuildProphetPhase(), 1.4f);
            library.SetTimeline(CinematicIds.FazCadi, BuildWitchPhase(), 1.2f);
            library.SetTimeline(CinematicIds.UstaDuvarPatlatir, BuildMasterBlast(), 1.5f);

            EditorUtility.SetDirty(library);
            AssetDatabase.SaveAssets();
            Debug.Log("[Broken Dice] Sinematikler kuruldu: " + TimelineDir + " ve " + LibraryPath);
        }

        // ---------------------------------------------------------------- Sinematikler

        private static TimelineAsset BuildIntro(string id)
        {
            TimelineAsset tl = NewTimeline(id);
            CinemachineTrack cam = tl.CreateTrack<CinemachineTrack>(null, "Kamera");
            Shot(cam, CinematicPlayer.CamWide, 0f, 1.4f, easeIn: 0.5f);
            Shot(cam, CinematicPlayer.CamClose, 1.1f, 2.3f, blendIn: 0.3f, easeOut: 0.6f);

            ActorMoveTrack boss = tl.CreateTrack<ActorMoveTrack>(null, "Boss");
            Move(boss, ActorMotion.Ziplama, 1.4f, 0.6f, 1f);
            Move(boss, ActorMotion.Sisme, 2.0f, 0.6f, 0.18f);

            CinematicEventTrack ev = tl.CreateTrack<CinematicEventTrack>(null, "Olaylar");
            Event(ev, "KART", 2.2f, true);
            return Save(tl);
        }

        /// <summary>1-9 girişi: Peygamber Zar Ustası'nı duvara fırlatıp altın zincirlerle yapıştırır.</summary>
        private static TimelineAsset BuildProphetIntro()
        {
            TimelineAsset tl = NewTimeline(CinematicIds.IntroPeygamber);
            CinemachineTrack cam = tl.CreateTrack<CinemachineTrack>(null, "Kamera");
            Shot(cam, CinematicPlayer.CamWide, 0f, 2.4f, easeIn: 0.5f);
            Shot(cam, CinematicPlayer.CamTarget, 2.2f, 1.6f, blendIn: 0.2f);
            Shot(cam, CinematicPlayer.CamClose, 3.6f, 2.4f, blendIn: 0.2f, easeOut: 0.6f);

            ActorMoveTrack master = tl.CreateTrack<ActorMoveTrack>(null, "Ek1");
            Move(master, ActorMotion.Titreme, 0.3f, 0.9f, 0.15f);
            Move(master, ActorMotion.NoktayaGitme, 1.8f, 0.7f, 1.5f, anchor: "Duvar");

            ActorMoveTrack boss = tl.CreateTrack<ActorMoveTrack>(null, "Boss");
            Move(boss, ActorMotion.Sisme, 1.0f, 0.7f, 0.25f);
            Move(boss, ActorMotion.Ziplama, 4.0f, 0.6f, 0.8f);
            Move(boss, ActorMotion.Sisme, 4.6f, 0.6f, 0.18f);

            CinematicEventTrack ev = tl.CreateTrack<CinematicEventTrack>(null, "Olaylar");
            Event(ev, "ZINCIR_AT", 1.6f, false);
            Event(ev, "ZINCIR", 2.5f, true);
            Event(ev, "KART", 4.8f, true);
            return Save(tl);
        }

        /// <summary>Peygamber 1→2: yükselir, döner, şişer (can barı bu sırada dolar).</summary>
        private static TimelineAsset BuildProphetPhase()
        {
            TimelineAsset tl = NewTimeline(CinematicIds.FazPeygamber);
            CinemachineTrack cam = tl.CreateTrack<CinemachineTrack>(null, "Kamera");
            Shot(cam, CinematicPlayer.CamClose, 0f, 2.8f, easeIn: 0.4f, easeOut: 0.5f);

            ActorMoveTrack boss = tl.CreateTrack<ActorMoveTrack>(null, "Boss");
            Move(boss, ActorMotion.Ziplama, 0.3f, 0.8f, 1.4f);
            Move(boss, ActorMotion.Donme, 0.3f, 1.2f, 1f);
            Move(boss, ActorMotion.Sisme, 1.5f, 0.7f, 0.3f);
            return Save(tl);
        }

        /// <summary>Cadı aşama geçişi: şişer, döner.</summary>
        private static TimelineAsset BuildWitchPhase()
        {
            TimelineAsset tl = NewTimeline(CinematicIds.FazCadi);
            CinemachineTrack cam = tl.CreateTrack<CinemachineTrack>(null, "Kamera");
            Shot(cam, CinematicPlayer.CamClose, 0f, 2.4f, easeIn: 0.4f, easeOut: 0.5f);

            ActorMoveTrack boss = tl.CreateTrack<ActorMoveTrack>(null, "Boss");
            Move(boss, ActorMotion.Sisme, 0.2f, 0.7f, 0.25f);
            Move(boss, ActorMotion.Donme, 0.6f, 1.2f, 1f);
            Move(boss, ActorMotion.Titreme, 1.8f, 0.5f, 0.12f);
            return Save(tl);
        }

        /// <summary>1-9 kaçış öncesi: Zar Ustası duvardan kurtulur, oyuncunun yanına iner, zarı duvara atar.</summary>
        private static TimelineAsset BuildMasterBlast()
        {
            TimelineAsset tl = NewTimeline(CinematicIds.UstaDuvarPatlatir);
            CinemachineTrack cam = tl.CreateTrack<CinemachineTrack>(null, "Kamera");
            Shot(cam, CinematicPlayer.CamWide, 0f, 1.9f, easeIn: 0.4f);
            Shot(cam, CinematicPlayer.CamTarget, 1.7f, 1.9f, blendIn: 0.2f, easeOut: 0.5f);

            ActorMoveTrack master = tl.CreateTrack<ActorMoveTrack>(null, "Ek1");
            Move(master, ActorMotion.Titreme, 0f, 0.3f, 0.12f);
            Move(master, ActorMotion.NoktayaGitme, 0.3f, 0.7f, 1.2f, anchor: "OyuncuYani");

            CinematicEventTrack ev = tl.CreateTrack<CinematicEventTrack>(null, "Olaylar");
            Event(ev, "BURADAN", 1.0f, false);
            Event(ev, "ZAR_AT", 1.6f, false);
            Event(ev, "PATLAMA", 2.2f, true);
            return Save(tl);
        }

        // ---------------------------------------------------------------- Yardımcılar

        private static TimelineAsset NewTimeline(string id)
        {
            string path = TimelineDir + "/" + id + ".playable";
            if (AssetDatabase.LoadAssetAtPath<TimelineAsset>(path) != null) AssetDatabase.DeleteAsset(path);
            TimelineAsset tl = ScriptableObject.CreateInstance<TimelineAsset>();
            tl.name = id;
            AssetDatabase.CreateAsset(tl, path);
            return tl;
        }

        private static TimelineAsset Save(TimelineAsset tl)
        {
            EditorUtility.SetDirty(tl);
            return tl;
        }

        private static void Shot(CinemachineTrack track, string cameraName, float start, float duration,
            float easeIn = 0f, float easeOut = 0f, float blendIn = 0f)
        {
            TimelineClip clip = track.CreateClip<CinemachineShot>();
            clip.start = start;
            clip.duration = duration;
            clip.displayName = cameraName;
            if (easeIn > 0f) clip.easeInDuration = easeIn;
            if (easeOut > 0f) clip.easeOutDuration = easeOut;
            if (blendIn > 0f)
            {
                // Üst üste binen çekimler arasında karışım: önceki çekimin çıkışı da aynı süre
                clip.blendInDuration = blendIn;
                foreach (TimelineClip other in track.GetClips())
                    if (other != clip && other.start < start && other.end > start) other.blendOutDuration = other.end - start;
            }
            CinemachineShot shot = (CinemachineShot)clip.asset;
            shot.DisplayName = cameraName;
            shot.VirtualCamera = new UnityEngine.ExposedReference<CinemachineVirtualCameraBase> { exposedName = new PropertyName(cameraName) };
            EditorUtility.SetDirty(shot);
        }

        private static void Move(ActorMoveTrack track, ActorMotion motion, float start, float duration, float amount, string anchor = null)
        {
            TimelineClip clip = track.CreateClip<ActorMoveClip>();
            clip.start = start;
            clip.duration = duration;
            clip.displayName = motion + (string.IsNullOrEmpty(anchor) ? "" : " → " + anchor);
            ActorMoveClip asset = (ActorMoveClip)clip.asset;
            asset.motion = motion;
            asset.amount = amount;
            asset.anchor = anchor;
            EditorUtility.SetDirty(asset);
        }

        private static void Event(CinematicEventTrack track, string key, float time, bool fireOnSkip)
        {
            TimelineClip clip = track.CreateClip<CinematicEventClip>();
            clip.start = time;
            clip.duration = 0.1f;
            clip.displayName = key;
            CinematicEventClip asset = (CinematicEventClip)clip.asset;
            asset.key = key;
            asset.fireOnSkip = fireOnSkip;
            EditorUtility.SetDirty(asset);
        }

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            System.IO.Directory.CreateDirectory(path);
            AssetDatabase.Refresh();
        }
    }
}
