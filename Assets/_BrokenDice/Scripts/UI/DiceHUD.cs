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
        private readonly List<int> inHand = new List<int>();
        private readonly List<int> inAir = new List<int>();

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

            int index = 0;

            // Her zar kendi yüz sayısıyla gösterilir (eldekiler büyükten küçüğe, sonra havadakiler)
            inHand.Clear();
            inAir.Clear();
            foreach (ThrownDie d in hand.Dice)
            {
                if (d == null) continue;
                if (d.State == DieState.InHand) inHand.Add(d.Faces);
                else inAir.Add(d.Faces);
            }
            inHand.Sort((a, b) => b.CompareTo(a));

            foreach (int f in inHand) icons[index++].Set(DiceIconState.InHand, 0f, f);
            foreach (int f in inAir) icons[index++].Set(DiceIconState.InAir, 0f, f);
            for (int i = 0; i < cracked.Count; i++) icons[index++].Set(DiceIconState.Cracked, cracked[i] != null ? cracked[i].Remaining01 : 0f, cracked[i] != null ? cracked[i].Faces : 6);
            while (index < icons.Count) icons[index++].Set(DiceIconState.Empty, 0f, 6);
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
