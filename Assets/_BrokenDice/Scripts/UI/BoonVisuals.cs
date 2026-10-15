using BrokenDice.Core;
using UnityEngine;

namespace BrokenDice.UI
{
    /// <summary>Lütufların gri kutu modundaki renkleri (ikon yokken stat rengi kullanılır).</summary>
    public static class BoonVisuals
    {
        public static Color ColorFor(StatType stat)
        {
            switch (stat)
            {
                case StatType.Strength: return new Color(0.9f, 0.32f, 0.25f);
                case StatType.Agility: return new Color(0.35f, 0.8f, 0.45f);
                case StatType.Intellect: return new Color(0.4f, 0.6f, 1f);
                case StatType.Vitality: return new Color(1f, 0.6f, 0.25f);
                default: return new Color(0.95f, 0.76f, 0.31f);
            }
        }
    }
}
