using System.Collections.Generic;
using UnityEngine;

namespace BrokenDice.Sanctuary
{
    /// <summary>
    /// Sığınak'ta oyuncunun yanına gidip etkileşim tuşuyla (E / kolda X) kullandığı her şeyin tabanı.
    /// En yakın olanın ipucu ekranın altında görünür (SanctuaryHub).
    /// </summary>
    public abstract class SanctuaryInteractable : MonoBehaviour
    {
        public static readonly List<SanctuaryInteractable> Active = new List<SanctuaryInteractable>();

        [SerializeField, Tooltip("Ekranda görünen ad.")] protected string displayName = "Karakter";
        [SerializeField, Tooltip("İpucundaki eylem (örn. Konuş).")] protected string actionVerb = "Konuş";
        [SerializeField, Tooltip("Etkileşim mesafesi (yatay).")] private float radius = 2.6f;

        public string DisplayName => displayName;
        public virtual string Prompt => $"{actionVerb} · {displayName}";
        public float Radius => radius;

        protected virtual void OnEnable() => Active.Add(this);
        protected virtual void OnDisable() => Active.Remove(this);

        /// <summary>Etkileşim tuşuna basıldı.</summary>
        public abstract void Interact(BrokenDice.UI.SanctuaryHub hub);
    }
}
