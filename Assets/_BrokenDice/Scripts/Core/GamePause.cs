using System.Collections.Generic;
using BrokenDice.Player;
using UnityEngine;

namespace BrokenDice.Core
{
    /// <summary>
    /// Oyunu duraklatmanın tek sahibi (Lütuf seçimi, menüler). Birden fazla ekran aynı anda isteyebilir;
    /// hepsi bırakınca oyun devam eder. Duraklatınca zaman durur ve oyuncu girdisi kilitlenir.
    /// </summary>
    public static class GamePause
    {
        private static readonly HashSet<object> owners = new HashSet<object>();

        public static bool IsPaused => owners.Count > 0;

        /// <summary>Son duraklatma/devam karesi (aynı tuşa basış iki menüyü birden açıp kapatmasın).</summary>
        public static int LastChangeFrame { get; private set; } = -1;

        public static void Pause(object owner)
        {
            if (owner == null || !owners.Add(owner)) return;
            LastChangeFrame = Time.frameCount;
            if (owners.Count > 1) return;
            Time.timeScale = 0f;
            if (PlayerRoot.Instance != null) PlayerRoot.Instance.Input.Locked = true;
        }

        public static void Resume(object owner)
        {
            if (owner == null || !owners.Remove(owner)) return;
            LastChangeFrame = Time.frameCount;
            if (owners.Count > 0) return;
            Time.timeScale = 1f;
            PlayerRoot player = PlayerRoot.Instance;
            if (player != null && player.Dice.IsAlive) player.Input.Locked = false;
        }

        /// <summary>Sahne değişirken takılı kalmasın.</summary>
        public static void Clear()
        {
            owners.Clear();
            Time.timeScale = 1f;
        }
    }
}
