using System;
using System.ComponentModel;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.Timeline;

namespace BrokenDice.Cinematics
{
    [Serializable]
    public class CinematicEventClip : PlayableAsset, ITimelineClipAsset
    {
        [Tooltip("Olay anahtarı (CinematicCast.On ile eşleşir).")] public string key;
        [Tooltip("Sinematik atlanırsa ya da kısa oynanırsa bu olay yine de tetiklensin mi? (Sonucu kalıcı olanlar için açık.)")]
        public bool fireOnSkip;

        public ClipCaps clipCaps => ClipCaps.None;

        public override Playable CreatePlayable(PlayableGraph graph, GameObject owner)
        {
            ScriptPlayable<CinematicEventBehaviour> p = ScriptPlayable<CinematicEventBehaviour>.Create(graph);
            p.GetBehaviour().key = key;
            return p;
        }
    }
}
