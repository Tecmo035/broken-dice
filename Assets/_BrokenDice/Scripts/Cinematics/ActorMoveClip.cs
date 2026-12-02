using System;
using System.ComponentModel;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.Timeline;

namespace BrokenDice.Cinematics
{
    [Serializable]
    public class ActorMoveClip : PlayableAsset, ITimelineClipAsset
    {
        public ActorMotion motion = ActorMotion.Ziplama;
        [Tooltip("Hareketin şiddeti (türüne göre: yükseklik, oran, tur, genlik).")] public float amount = 1f;
        [Tooltip("Kaydırma: kamera yönüne göre ofset (x sağ, y yukarı, z ileri).")] public Vector3 offset;
        [Tooltip("NoktayaGitme: CinematicCast'teki nokta adı.")] public string anchor;

        public ClipCaps clipCaps => ClipCaps.None;

        public override Playable CreatePlayable(PlayableGraph graph, GameObject owner)
        {
            ScriptPlayable<ActorMoveBehaviour> p = ScriptPlayable<ActorMoveBehaviour>.Create(graph);
            ActorMoveBehaviour b = p.GetBehaviour();
            b.motion = motion;
            b.amount = amount;
            b.offset = offset;
            b.anchor = anchor;
            b.source = this;
            return p;
        }

        /// <summary>Hiç oynamadan geçilen klibin son durumunu doğrudan uygular (atlama ve kısa oynatma).</summary>
        public void ApplyFinal(Transform t)
        {
            if (t == null) return;
            if (motion == ActorMotion.Kaydirma) t.position += ActorMoveBehaviour.CameraRelative(offset);
            else if (motion == ActorMotion.NoktayaGitme && CinematicPlayer.TryGetAnchor(anchor, out Vector3 a)) t.position = a;
        }
    }
}
