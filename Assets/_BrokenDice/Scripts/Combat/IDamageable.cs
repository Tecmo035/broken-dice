namespace BrokenDice.Combat
{
    /// <summary>
    /// Hasar alabilen her şeyin ortak arayüzü. Zar ve mermiler hedefi bu arayüzle tanır;
    /// böylece özel tag ya da layer gerekmez.
    /// </summary>
    public interface IDamageable
    {
        /// <summary>Hedef hâlâ hayatta mı?</summary>
        bool IsAlive { get; }

        /// <summary>Hasarı uygular. Hasar gerçekten işlendiyse true döner.</summary>
        bool TakeDamage(DamageInfo info);
    }
}
