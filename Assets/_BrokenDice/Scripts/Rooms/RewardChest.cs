using System;
using BrokenDice.Player;
using UnityEngine;

namespace BrokenDice.Rooms
{
    /// <summary>
    /// Oda temizlenince çıkan Kader Sandığı. Rengi içindeki ödülü gösterir; oyuncu dokununca açılır.
    /// Açılınca odanın çıkış kapıları açılır.
    /// </summary>
    public class RewardChest : MonoBehaviour
    {
        [SerializeField, Tooltip("Ödül rengini alacak parçalar.")] private Renderer[] tintRenderers;
        [SerializeField, Tooltip("Açılınca dönecek kapak menteşesi.")] private Transform lidPivot;
        [SerializeField] private float openRadius = 1.6f;
        [SerializeField] private float appearTime = 0.35f;

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");

        private RoomReward reward;
        private Action onOpened;
        private int currencyOverride;
        private bool opened;
        private float age;
        private float openAnim;
        private Vector3 baseScale;

        /// <param name="currencyAmount">0'dan büyükse Kırıntı sandığı bu kadar verir (elit oda sandığı).</param>
        public void Setup(RoomReward chestReward, Action opened, int currencyAmount = 0)
        {
            reward = chestReward;
            currencyOverride = currencyAmount;
            onOpened = opened;
            baseScale = transform.localScale;
            transform.localScale = Vector3.zero;

            RoomAssets assets = RoomAssets.Instance;
            Color color = assets != null ? assets.ColorFor(reward) : Color.white;
            MaterialPropertyBlock block = new MaterialPropertyBlock();
            foreach (Renderer r in tintRenderers)
            {
                if (r == null) continue;
                r.GetPropertyBlock(block);
                block.SetColor(BaseColorId, color);
                block.SetColor(EmissionId, color * 0.6f);
                r.SetPropertyBlock(block);
            }
        }

        private void Update()
        {
            age += Time.deltaTime;

            // Belirme animasyonu
            float t = Mathf.Clamp01(age / appearTime);
            float pop = 1f + Mathf.Sin(t * Mathf.PI) * 0.25f;
            transform.localScale = baseScale * (t * pop);

            if (opened)
            {
                openAnim = Mathf.MoveTowards(openAnim, 1f, Time.deltaTime / 0.3f);
                if (lidPivot != null) lidPivot.localRotation = Quaternion.Euler(-110f * openAnim, 0f, 0f);
                return;
            }

            PlayerRoot player = PlayerRoot.Instance;
            if (player == null || t < 1f) return;

            Vector3 a = player.transform.position; a.y = 0f;
            Vector3 b = transform.position; b.y = 0f;
            if (Vector3.Distance(a, b) <= openRadius) Open();
        }

        private void Open()
        {
            opened = true;
            BrokenDice.Audio.SoundManager.Play(BrokenDice.Audio.SoundId.SandikAcma, transform.position);
            RewardGiver.Give(reward, transform.position, currencyOverride);
            onOpened?.Invoke();
        }
    }
}
