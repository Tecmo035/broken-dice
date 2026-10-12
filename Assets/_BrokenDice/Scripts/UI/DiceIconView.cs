using TMPro;
using UnityEngine;

namespace BrokenDice.UI
{
    /// <summary>Zar göstergesindeki bir yuvanın durumu.</summary>
    public enum DiceIconState
    {
        Empty,      // Boş yuva (maksimuma kadar)
        InHand,     // Elde, atılmaya hazır
        InAir,      // Havada (cana sayılır)
        Cracked,    // Çatlak, yerde bekliyor (cana sayılmaz, süre barı görünür)
    }

    /// <summary>
    /// Zar göstergesindeki tek bir ikon. Duruma göre tema anahtarını değiştirir;
    /// böylece her durumun görseli UITheme'den ayrı ayrı atanabilir.
    /// </summary>
    public class DiceIconView : MonoBehaviour
    {
        [SerializeField, Tooltip("Arka plandaki yuva.")] private ThemedImage slot;
        [SerializeField, Tooltip("Zarın kendisi (duruma göre görseli değişir).")] private ThemedImage die;
        [SerializeField, Tooltip("Çatlak zarın kalan süresi (sağ anchor ile küçülür).")] private RectTransform crackTimer;
        [SerializeField, Tooltip("Zarın yüz sayısı (örn. d6). İsteğe bağlı.")] private TMP_Text facesLabel;
        [SerializeField, Tooltip("Havadaki zarın küçülme oranı.")] private float inAirScale = 0.8f;

        private DiceIconState current = (DiceIconState)(-1);

        public void Set(DiceIconState state, float crackRemaining01, int faces)
        {
            if (state != current)
            {
                current = state;

                if (die != null)
                {
                    die.gameObject.SetActive(state != DiceIconState.Empty);
                    die.Key = state switch
                    {
                        DiceIconState.InHand => UIImageKey.DiceInHand,
                        DiceIconState.InAir => UIImageKey.DiceInAir,
                        DiceIconState.Cracked => UIImageKey.DiceCracked,
                        _ => die.Key,
                    };
                    die.transform.localScale = Vector3.one * (state == DiceIconState.InAir ? inAirScale : 1f);
                }

                if (crackTimer != null) crackTimer.gameObject.SetActive(state == DiceIconState.Cracked);
                if (facesLabel != null) facesLabel.gameObject.SetActive(state == DiceIconState.InHand);
            }

            if (state == DiceIconState.Cracked) UIWorldUtility.SetFill(crackTimer, crackRemaining01);
            if (facesLabel != null && state == DiceIconState.InHand) facesLabel.text = "d" + faces;
        }
    }
}
