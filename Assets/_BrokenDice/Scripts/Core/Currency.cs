using System;

namespace BrokenDice.Core
{
    /// <summary>
    /// Kader Kırıntısı: oyunun tek kaynağı (hem para hem deneyim).
    /// Kural: asla azalmaz, ölünce kaybolmaz; sadece Sığınak'ta harcanır.
    /// SaveSystem ile diske kaydedilir.
    /// </summary>
    public static class Currency
    {
        /// <summary>Şu anki miktar.</summary>
        public static int Amount { get; private set; }

        /// <summary>Miktar değişince (yeni miktar, değişim) çağrılır.</summary>
        public static event Action<int, int> Changed;

        /// <summary>Kırıntı ekler.</summary>
        public static void Add(int value)
        {
            if (value <= 0) return;
            Amount += value;
            Changed?.Invoke(Amount, value);
        }

        /// <summary>Sığınak'ta harcama. Yetmiyorsa false döner.</summary>
        public static bool TrySpend(int value)
        {
            if (value <= 0 || Amount < value) return false;
            Amount -= value;
            Changed?.Invoke(Amount, -value);
            // Kırıntı harcandı: Sığınak alışverişlerinin tek ortak noktası
            BrokenDice.Audio.SoundManager.Play(BrokenDice.Audio.SoundId.SatinAlma);
            return true;
        }

        /// <summary>Kayıttan yükleme.</summary>
        public static void Load(int value)
        {
            Amount = Math.Max(0, value);
            Changed?.Invoke(Amount, 0);
        }
    }
}
