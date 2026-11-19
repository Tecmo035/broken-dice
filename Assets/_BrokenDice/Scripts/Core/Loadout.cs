using System;
using System.Collections.Generic;
using BrokenDice.Boons;

namespace BrokenDice.Core
{
    /// <summary>
    /// Oyuncunun Sığınak'ta kalıcı olarak kazandığı her şey:
    /// - Zarlar: her zarın kendi yüz sayısı vardır (d4, d6, d8, d10, d12, d20). Zar sayısı = maksimum zar (can).
    /// - Kalıcı eşyalar: sahip olunanlar ve zindana takılı girilenler (6 yuva).
    /// Zindan içinde değişmez; DiceHand ve BoonInventory zindan başında buradan okur.
    /// </summary>
    public static class Loadout
    {
        public const int StartingDice = 1;
        public const int AbsoluteMaxDice = 5;
        public const int StartingFaces = 4;

        /// <summary>
        /// Oyunun desteklediği yüz sayıları, küçükten büyüğe. Tek kaynak: Zar Ustası yükseltmeleri,
        /// geliştirici paneli ve kayıt düzeltmesi bu sırayı kullanır. Son eleman yüz tavanıdır (d20).
        /// Değiştirmeyin (dizi okunur kabul edilir).
        /// </summary>
        public static readonly int[] FaceSequence = { 4, 6, 8, 10, 12, 20 };

        /// <summary>Her zarın yüz sayısı. Uzunluğu maksimum zar sayısıdır.</summary>
        public static readonly List<int> DieFaces = new List<int> { StartingFaces };

        public static readonly List<RelicDefinition> OwnedRelics = new List<RelicDefinition>();
        public static readonly List<RelicDefinition> EquippedRelics = new List<RelicDefinition>();

        public static int MaxDice => DieFaces.Count;

        /// <summary>Herhangi bir değişiklikte (Sığınak ekranları ve oyuncu kendini yeniler).</summary>
        public static event Action Changed;

        // ---------------------------------------------------------------- Yüz sırası

        /// <summary>
        /// Yüzü sıradaki en yakın küçük-eşit değere oturtur (d14/d16/d18 → d12, d7 → d6, 25 → 20).
        /// İlk elemandan küçükse ilk eleman (d4).
        /// </summary>
        public static int SnapFace(int faces)
        {
            int result = FaceSequence[0];
            foreach (int f in FaceSequence) if (f <= faces) result = f;
            return result;
        }

        /// <summary>Yüzün sıradaki indeksi (önce SnapFace uygulanır). d4 = 0 ... d20 = 5.</summary>
        public static int FaceIndex(int faces) => Array.IndexOf(FaceSequence, SnapFace(faces));

        /// <summary>Bir sonraki yüz (önce SnapFace uygulanır). Tavandaysa (d20) -1.</summary>
        public static int NextFace(int faces)
        {
            int index = FaceIndex(faces);
            return index + 1 < FaceSequence.Length ? FaceSequence[index + 1] : -1;
        }

        // ---------------------------------------------------------------- Zar

        /// <summary>
        /// Kalıcı zar eklemenin TEK yolu. Yüz SnapFace'ten geçer. Tavandaysa (AbsoluteMaxDice) false.
        /// Dayanıklılık eşikleri ve ileride hikâye zarları (1-1 sonu, Zar Ustası 1-9) bunu kullanır.
        /// Kaydetmez: kaydetmek çağıranın işidir.
        /// </summary>
        /// <param name="faces">Yeni zarın yüz sayısı.</param>
        /// <param name="source">Zarın kaynağı (log için, örn. "Dayanıklılık 10").</param>
        public static bool GrantPermanentDie(int faces, string source)
        {
            if (DieFaces.Count >= AbsoluteMaxDice)
            {
                UnityEngine.Debug.Log($"[Broken Dice] Kalıcı zar verilemedi ({source}): zar tavanı {AbsoluteMaxDice}.");
                return false;
            }
            int snapped = SnapFace(faces);
            DieFaces.Add(snapped);
            UnityEngine.Debug.Log($"[Broken Dice] Kalıcı zar kazanıldı ({source}): d{snapped}. Zar sayısı {DieFaces.Count}/{AbsoluteMaxDice}.");
            Changed?.Invoke();
            return true;
        }

        /// <summary>Seçilen zarın yüzünü sıradaki yüze çıkarır (d4 → d6 → ... → d12 → d20). Tavandaysa false.</summary>
        public static bool UpgradeFace(int index)
        {
            if (index < 0 || index >= DieFaces.Count) return false;
            int next = NextFace(DieFaces[index]);
            if (next < 0) return false;
            DieFaces[index] = next;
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

        /// <summary>
        /// Kayıttan yükler ve düzeltir: tavanı aşan zarlar atılır (ilk AbsoluteMaxDice tutulur),
        /// her yüz sıraya oturtulur (SnapFace, örn. d14 → d12), en az StartingDice zar kalır.
        /// </summary>
        public static void Load(IEnumerable<int> faces, IEnumerable<RelicDefinition> owned, IEnumerable<RelicDefinition> equipped)
        {
            DieFaces.Clear();
            if (faces != null) foreach (int f in faces) if (DieFaces.Count < AbsoluteMaxDice) DieFaces.Add(SnapFace(f));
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
