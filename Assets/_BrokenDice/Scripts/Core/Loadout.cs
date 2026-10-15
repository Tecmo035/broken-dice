using System;
using System.Collections.Generic;
using BrokenDice.Boons;

namespace BrokenDice.Core
{
    /// <summary>
    /// Oyuncunun Sığınak'ta kalıcı olarak satın aldığı her şey:
    /// - Zarlar: her zarın kendi yüz sayısı vardır (d6, d8, d10...). Zar sayısı = maksimum zar (can).
    /// - Kalıcı eşyalar: sahip olunanlar ve zindana takılı girilenler (6 yuva).
    /// Zindan içinde değişmez; DiceHand ve BoonInventory zindan başında buradan okur.
    /// </summary>
    public static class Loadout
    {
        public const int StartingDice = 3;
        public const int AbsoluteMaxDice = 6;
        public const int StartingFaces = 6;
        /// <summary>Zar Ustası her yükseltmede yüzü bu kadar artırır (d6 → d8 → d10...).</summary>
        public const int FaceStep = 2;

        /// <summary>Her zarın yüz sayısı. Uzunluğu maksimum zar sayısıdır.</summary>
        public static readonly List<int> DieFaces = new List<int> { StartingFaces, StartingFaces, StartingFaces };

        public static readonly List<RelicDefinition> OwnedRelics = new List<RelicDefinition>();
        public static readonly List<RelicDefinition> EquippedRelics = new List<RelicDefinition>();

        public static int MaxDice => DieFaces.Count;

        /// <summary>Herhangi bir değişiklikte (Sığınak ekranları ve oyuncu kendini yeniler).</summary>
        public static event Action Changed;

        // ---------------------------------------------------------------- Zar

        /// <summary>Yeni bir d6 zar ekler. Tavandaysa false.</summary>
        public static bool AddDie()
        {
            if (DieFaces.Count >= AbsoluteMaxDice) return false;
            DieFaces.Add(StartingFaces);
            Changed?.Invoke();
            return true;
        }

        /// <summary>Seçilen zarın yüzünü +2 artırır.</summary>
        public static bool UpgradeFace(int index, int maxFaces)
        {
            if (index < 0 || index >= DieFaces.Count || DieFaces[index] + FaceStep > maxFaces) return false;
            DieFaces[index] += FaceStep;
            Changed?.Invoke();
            return true;
        }

        // ---------------------------------------------------------------- Eşya

        public static bool Owns(RelicDefinition relic) => relic != null && OwnedRelics.Contains(relic);
        public static bool IsEquipped(RelicDefinition relic) => relic != null && EquippedRelics.Contains(relic);

        public static bool Buy(RelicDefinition relic)
        {
            if (relic == null || Owns(relic)) return false;
            OwnedRelics.Add(relic);
            Changed?.Invoke();
            return true;
        }

        /// <summary>Takılıysa çıkarır, değilse takar. Yuvalar doluysa false.</summary>
        public static bool ToggleEquip(RelicDefinition relic, int slots)
        {
            if (!Owns(relic)) return false;
            if (EquippedRelics.Remove(relic))
            {
                Changed?.Invoke();
                return true;
            }
            if (EquippedRelics.Count >= slots) return false;
            EquippedRelics.Add(relic);
            Changed?.Invoke();
            return true;
        }

        // ---------------------------------------------------------------- Kayıt

        public static void Load(IEnumerable<int> faces, IEnumerable<RelicDefinition> owned, IEnumerable<RelicDefinition> equipped)
        {
            DieFaces.Clear();
            if (faces != null) foreach (int f in faces) if (DieFaces.Count < AbsoluteMaxDice) DieFaces.Add(Math.Max(StartingFaces, f));
            while (DieFaces.Count < StartingDice) DieFaces.Add(StartingFaces);

            OwnedRelics.Clear();
            if (owned != null) foreach (RelicDefinition r in owned) if (r != null && !OwnedRelics.Contains(r)) OwnedRelics.Add(r);

            EquippedRelics.Clear();
            if (equipped != null) foreach (RelicDefinition r in equipped) if (r != null && OwnedRelics.Contains(r) && !EquippedRelics.Contains(r)) EquippedRelics.Add(r);

            Changed?.Invoke();
        }

        public static void Reset() => Load(null, null, null);
    }
}
