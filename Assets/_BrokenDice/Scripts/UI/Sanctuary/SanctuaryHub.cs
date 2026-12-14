using BrokenDice.Player;
using BrokenDice.Sanctuary;
using TMPro;
using UnityEngine;

namespace BrokenDice.UI
{
    /// <summary>
    /// Sığınak arayüzünün merkezi: en yakın karakterin/kapının ipucunu gösterir,
    /// etkileşim tuşunda (E / kolda X) onu kullanır ve NPC ekranlarını açar.
    /// </summary>
    public class SanctuaryHub : MonoBehaviour
    {
        [SerializeField] private RelicShopScreen merchantScreen;
        [SerializeField] private TrainerScreen trainerScreen;
        [SerializeField] private DiceMasterScreen diceMasterScreen;
        [SerializeField] private DungeonSelectScreen dungeonSelectScreen;
        [SerializeField] private FacePowerScreen facePowerScreen;
        [SerializeField, Tooltip("Ekranın altındaki etkileşim ipucu.")] private TMP_Text promptText;
        [SerializeField, Tooltip("İpucunun kutusu (gizlenip gösterilir).")] private GameObject promptRoot;

        public static SanctuaryHub Instance { get; private set; }

        private SanctuaryInteractable nearest;

        private void Awake() => Instance = this;

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        public void OpenScreen(SanctuaryRole role)
        {
            SanctuaryScreen screen = role switch
            {
                SanctuaryRole.Merchant => merchantScreen,
                SanctuaryRole.Trainer => trainerScreen,
                SanctuaryRole.DiceMaster => diceMasterScreen,
                SanctuaryRole.FacePowers => facePowerScreen,
                _ => null,
            };
            if (screen != null) screen.Open();
        }

        /// <summary>Zindan kapısı: yıldız haritası (bölüm seçme) açılır. Ekran yoksa doğrudan sıradaki bölüme girilir.</summary>
        public void OpenDungeonSelect(DungeonPortal portal)
        {
            if (dungeonSelectScreen == null)
            {
                portal.EnterDungeon(BrokenDice.Core.GameProgress.HighestUnlockedDungeon);
                return;
            }
            dungeonSelectScreen.Portal = portal;
            dungeonSelectScreen.Open();
        }

        private bool AnyScreenOpen =>
            (merchantScreen != null && merchantScreen.IsOpen) ||
            (trainerScreen != null && trainerScreen.IsOpen) ||
            (diceMasterScreen != null && diceMasterScreen.IsOpen) ||
            (dungeonSelectScreen != null && dungeonSelectScreen.IsOpen) ||
            (facePowerScreen != null && facePowerScreen.IsOpen);

        private void Update()
        {
            PlayerRoot player = PlayerRoot.Instance;
            nearest = null;

            if (player != null && !AnyScreenOpen && !player.Input.Locked)
            {
                Vector3 p = player.transform.position; p.y = 0f;
                float best = float.MaxValue;
                foreach (SanctuaryInteractable it in SanctuaryInteractable.Active)
                {
                    if (it == null) continue;
                    Vector3 q = it.transform.position; q.y = 0f;
                    float d = Vector3.Distance(p, q);
                    if (d <= it.Radius && d < best) { best = d; nearest = it; }
                }
            }

            bool show = nearest != null;
            if (promptRoot != null) promptRoot.SetActive(show);
            if (show && promptText != null)
            {
                string key = UIInput.UsingGamepad ? "X" : BrokenDice.Core.KeyBindings.DisplayName(BrokenDice.Core.BindAction.Etkilesim);
                promptText.text = $"<color=#f2c24f>[{key}]</color>  {nearest.Prompt}";
            }

            if (show && player.Input.InteractPressed) nearest.Interact(this);
        }
    }
}
