using System;
using System.ComponentModel;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.Timeline;

namespace BrokenDice.Cinematics
{
    /// <summary>Basit dönüşüm hareketleri (model ve animasyon gelene kadar gri kutu oyunculuğu).</summary>
    public enum ActorMotion
    {
        Ziplama,        // Yerinden zıplar, aynı yere iner (miktar: yükseklik)
        Sisme,          // Kısa şişip söner (miktar: oran)
        Donme,          // Kendi ekseninde döner (miktar: tur)
        Titreme,        // Yerinde titrer (miktar: genlik)
        Kaydirma,       // Kamera yönüne göre ofset kadar kayar ve orada kalır (miktar: yay yüksekliği)
        NoktayaGitme    // Adı verilen noktaya yay çizerek gider ve orada kalır (miktar: yay yüksekliği)
    }

    public class ActorMoveBehaviour : PlayableBehaviour
    {
        public ActorMotion motion;
        public float amount;
        public Vector3 offset;
        public string anchor;
        public ActorMoveClip source;

        private bool started;
        private Transform target;
        private Vector3 startPos, endPos, startScale;
        private Quaternion startRot;

        public override void ProcessFrame(Playable playable, FrameData info, object playerData)
        {
            Transform t = playerData as Transform;
            if (t == null) return;
            if (!started)
            {
                started = true;
                CinematicPlayer.MarkClipStarted(source);
                target = t;
                startPos = t.position;
                startScale = t.localScale;
                startRot = t.rotation;
                endPos = startPos;
                if (motion == ActorMotion.Kaydirma) endPos = startPos + CameraRelative(offset);
                else if (motion == ActorMotion.NoktayaGitme && CinematicPlayer.TryGetAnchor(anchor, out Vector3 a)) endPos = a;
            }
            double d = playable.GetDuration();
            Apply(d > 0 ? Mathf.Clamp01((float)(playable.GetTime() / d)) : 1f);
        }

        public override void OnBehaviourPause(Playable playable, FrameData info)
        {
            // Klip bitti ya da sinematik atlandı: son duruma oturt
            if (started && target != null) Apply(1f);
            started = false;
        }

        private void Apply(float p)
        {
            float s = p * p * (3f - 2f * p);
            switch (motion)
            {
                case ActorMotion.Ziplama:
                    target.position = startPos + Vector3.up * amount * 4f * p * (1f - p);
                    break;
                case ActorMotion.Sisme:
                    target.localScale = startScale * (1f + amount * Mathf.Sin(p * Mathf.PI));
                    break;
                case ActorMotion.Donme:
                    target.rotation = startRot * Quaternion.Euler(0f, 360f * amount * s, 0f);
                    break;
                case ActorMotion.Titreme:
                    float k = p >= 1f ? 0f : amount * (1f - p * 0.5f);
                    float tt = p * 40f;
                    target.position = startPos + new Vector3(Mathf.PerlinNoise(tt, 0.3f) - 0.5f, 0f, Mathf.PerlinNoise(0.7f, tt) - 0.5f) * 2f * k;
                    break;
                case ActorMotion.Kaydirma:
                case ActorMotion.NoktayaGitme:
                    target.position = Vector3.Lerp(startPos, endPos, s) + Vector3.up * amount * Mathf.Sin(p * Mathf.PI);
                    break;
            }
        }

        /// <summary>Kamera yönüne göre (x sağ, z ileri) ofseti dünya ofsetine çevirir.</summary>
        public static Vector3 CameraRelative(Vector3 o)
        {
            Quaternion yaw = Quaternion.Euler(0f, CinematicPlayer.CameraYaw, 0f);
            return yaw * new Vector3(o.x, 0f, o.z) + Vector3.up * o.y;
        }
    }

    public class CinematicEventBehaviour : PlayableBehaviour
    {
        public string key;

        public override void OnBehaviourPlay(Playable playable, FrameData info)
        {
            if (Application.isPlaying) CinematicPlayer.FireEvent(key);
        }
    }
}
