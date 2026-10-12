using UnityEngine;

namespace BrokenDice.Combat
{
    // Zarın düşmanla etkileşimini değiştiren kancalar.
    // Düşmana eklenen bir bileşen bu arayüzlerden birini uygularsa ThrownDie otomatik olarak dikkate alır.
    // Örnekler: Kalkanlı Gardiyan (IDieContactHandler), Zırhlı / Sayı Laneti (IDieDamageModifier), Zar Yutan (IDieHoldHandler).

    /// <summary>Zar düşmana değdiği anda ne olacağı.</summary>
    public enum DieContactResult
    {
        Accept,   // Zar düşmanın üstünde dönmeye başlar (normal)
        Deflect,  // Zar sonuç atmadan geri seker
    }

    /// <summary>Zar değdiği anda çağrılır (örn. kalkan önden gelen zarı sektirir).</summary>
    public interface IDieContactHandler
    {
        DieContactResult OnDieContact(Vector3 dieDirection);
    }

    /// <summary>Zar sonucu geldikten sonra hasarı değiştirir. Hasar 0'a inerse label ekranda gösterilir (örn. "SEKTİ").</summary>
    public interface IDieDamageModifier
    {
        void ModifyDieDamage(int roll, int faces, ref int damage, ref string label);
    }

    /// <summary>Sonuçtan sonra zarı bir süre tutar (0 = tutmaz).</summary>
    public interface IDieHoldHandler
    {
        float GetHoldTime();
    }
}
