using UnityEngine;

namespace BrokenDice.Sanctuary
{
    /// <summary>Sığınak'taki dost karakterin görevi (hangi ekranı açtığı).</summary>
    public enum SanctuaryRole
    {
        Merchant = 0,   // Tüccar: kalıcı eşyalar
        Trainer = 1,    // Eğitmen: statlar
        DiceMaster = 2, // Zar Ustası: yüz yükseltme
        FacePowers = 3, // Tanrının Zarı: Yüz Gücü seçimi
    }

    /// <summary>Sığınak'taki dost karakter. Yanına gidip etkileşim tuşuna basınca görevinin ekranı açılır.</summary>
    public class SanctuaryNpc : SanctuaryInteractable
    {
        [SerializeField] private SanctuaryRole role = SanctuaryRole.Merchant;
        [SerializeField, Tooltip("Oyuncu yaklaşınca ona dönsün mü?")] private bool facePlayer = true;

        public SanctuaryRole Role => role;

        private void Awake()
        {
            // Zindanda henüz bulunmamış NPC Sığınak'ta görünmez (Eğitmen 1-3'te, Tüccar 1-5'te bulunur)
            if (!BrokenDice.Core.GameProgress.IsNpcAvailable(role.ToString())) gameObject.SetActive(false);
        }

        private void Update()
        {
            if (!facePlayer || BrokenDice.Player.PlayerRoot.Instance == null) return;
            Vector3 to = BrokenDice.Player.PlayerRoot.Instance.transform.position - transform.position;
            to.y = 0f;
            if (to.sqrMagnitude > 0.01f && to.sqrMagnitude < 64f)
            {
                transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(to), 1f - Mathf.Exp(-6f * Time.deltaTime));
            }
        }

        public override void Interact(BrokenDice.UI.SanctuaryHub hub)
        {
            if (hub != null) hub.OpenScreen(role);
        }
    }
}
