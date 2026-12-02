using System;
using System.ComponentModel;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.Timeline;

namespace BrokenDice.Cinematics
{
    /// <summary>
    /// Sinematik içinden oyun koduna olay gönderen iz (ör. "KART" giriş kartını açar, "PATLAMA" duvarı patlatır).
    /// Olayın ne yapacağını sinematiği başlatan kod CinematicCast.On ile verir.
    /// </summary>
    [TrackColor(0.85f, 0.3f, 0.25f)]
    [TrackClipType(typeof(CinematicEventClip))]
    [DisplayName("Broken Dice/Sinematik Olayı")]
    public class CinematicEventTrack : TrackAsset { }
}
