using UnityEngine;

namespace BrokenDice.Enemies
{
    /// <summary>
    /// Düşman ölünce tetiklenen etki (veri dosyası). Örnekler: bölünme, zehir bulutu, patlama.
    /// Somut etkiler Aşama 4c ve Orman düşmanlarıyla eklenecek.
    /// </summary>
    public abstract class EnemyDeathEffect : ScriptableObject
    {
        public abstract void Trigger(EnemyController enemy);
    }
}
