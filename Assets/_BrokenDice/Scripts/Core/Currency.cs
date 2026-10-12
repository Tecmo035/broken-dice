using System;

namespace BrokenDice.Core
{
    /// <summary>
    /// Kader Kırıntısı: oyunun tek kaynağı (hem para hem deneyim).
    /// Kural: asla azalmaz, ölünce kaybolmaz; sadece Sığınak'ta harcanır.
    /// Şimdilik oturum boyunca tutulur; kalıcı kayıt (JSON) Aşama 8'de bağlanacak.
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
            return true;
        }

        /// <summary>Kayıttan yükleme için (Aşama 8).</summary>
        public static void Load(int value)
        {
            Amount = Math.Max(0, value);
            Changed?.Invoke(Amount, 0);
        }
    }
}
