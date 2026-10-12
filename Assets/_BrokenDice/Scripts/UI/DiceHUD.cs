using System.Collections.Generic;
using BrokenDice.Dice;
using BrokenDice.Player;
using UnityEngine;

namespace BrokenDice.UI
{
    /// <summary>
    /// Ekranın sol üstündeki zar göstergesi (zar = can).
    /// Sıra: eldeki zarlar → havadakiler → yerdeki çatlaklar (süre barıyla) → boş yuvalar.
    /// </summary>
    public class DiceHUD : MonoBehaviour
    {
        [SerializeField] private DiceIconView iconPrefab;
        [SerializeField, Tooltip("İkonların dizileceği yer (Horizontal Layout Group).")] private RectTransform container;

        private readonly List<DiceIconView> icons = new List<DiceIconView>();
        private DiceHand hand;

        private void Update()
        {
            if (hand == null)
            {
                if (PlayerRoot.Instance == null) return;
                hand = PlayerRoot.Instance.Dice;
            }

            IReadOnlyList<CrackedDiePickup> cracked = hand.CrackedDice;
            int slots = Mathf.Max(hand.MaxDice, hand.Life + cracked.Count);
            EnsureIcons(slots);

            int inHand = hand.InHandCount;
            int inAir = hand.InAirCount;
            int index = 0;

            for (int i = 0; i < inHand; i++) icons[index++].Set(DiceIconState.InHand, 0f, hand.Faces);
            for (int i = 0; i < inAir; i++) icons[index++].Set(DiceIconState.InAir, 0f, hand.Faces);
            for (int i = 0; i < cracked.Count; i++) icons[index++].Set(DiceIconState.Cracked, cracked[i] != null ? cracked[i].Remaining01 : 0f, hand.Faces);
            while (index < icons.Count) icons[index++].Set(DiceIconState.Empty, 0f, hand.Faces);
        }

        private void EnsureIcons(int count)
        {
            if (iconPrefab == null) return;
            RectTransform parent = container != null ? container : (RectTransform)transform;

            while (icons.Count < count) icons.Add(Instantiate(iconPrefab, parent));
            while (icons.Count > count)
            {
                Destroy(icons[icons.Count - 1].gameObject);
                icons.RemoveAt(icons.Count - 1);
            }
        }
    }
}
