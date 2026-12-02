using System;
using System.ComponentModel;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.Timeline;

namespace BrokenDice.Cinematics
{
    /// <summary>
    /// Bir sahne oyuncusunu (boss, Zar Ustası…) hareket ettiren iz. İzin adı rolüdür ("Boss", "Ek1");
    /// CinematicPlayer bağlamayı rol adıyla yapar. Model gelince aynı role bir Animation Track de eklenebilir.
    /// </summary>
    [TrackColor(0.95f, 0.72f, 0.2f)]
    [TrackBindingType(typeof(Transform))]
    [TrackClipType(typeof(ActorMoveClip))]
    [DisplayName("Broken Dice/Oyuncu Hareketi")]
    public class ActorMoveTrack : TrackAsset { }
}
