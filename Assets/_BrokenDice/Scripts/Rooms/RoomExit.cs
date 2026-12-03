using System;
using BrokenDice.Player;
using UnityEngine;

namespace BrokenDice.Rooms
{
    /// <summary>
    /// Odanın çıkış kapısı. Savaş sırasında kilitli (duvar), oda bitince açılır ve üstünde kader işareti parlar.
    /// Oyuncu kapıdan geçince sıradaki odaya gidilir.
    /// </summary>
    public class RoomExit : MonoBehaviour
    {
        [SerializeField, Tooltip("Kilitliyken kapıyı kapatan duvar parçası.")] private GameObject blocker;
        [SerializeField, Tooltip("Kapının üstünde parlayan kader işareti.")] private Renderer sign;
        [SerializeField, Tooltip("Geçiş çizgisinin yeri; oyuncu bu noktanın z'sini kapı genişliği içinde geçince geçmiş sayılır.")] private Transform passPoint;
        [SerializeField, Tooltip("Geçiş çizgisinin yarı genişliği (kapı boşluğu 4 birim → 2).")] private float passHalfWidth = 2f;

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");

        private Action<RoomExit> onPassed;
        private bool used;
        private Vector3 signBase;

        public bool IsOpen { get; private set; }
        public RoomReward Reward { get; private set; }
        public ExitKind Kind { get; private set; }

        private void Awake()
        {
            if (sign != null) signBase = sign.transform.localPosition;
        }

        /// <summary>Kapıyı kapatır (savaş başında).</summary>
        public void Lock()
        {
            IsOpen = false;
            used = false;
            if (blocker != null) blocker.SetActive(true);
            if (sign != null) sign.gameObject.SetActive(false);
        }

        /// <summary>Kapıyı verilen hedef ve ödülle açar.</summary>
        public void Open(ExitKind kind, RoomReward reward, Action<RoomExit> passed)
        {
            Kind = kind;
            Reward = reward;
            onPassed = passed;
            IsOpen = true;
            BrokenDice.Audio.SoundManager.Play(BrokenDice.Audio.SoundId.KapiAcilma, transform.position);
            used = false;

            if (blocker != null) blocker.SetActive(false);
            if (sign == null) return;

            sign.gameObject.SetActive(true);
            RoomAssets assets = RoomAssets.Instance;
            Color color = Color.white;
            if (assets != null)
            {
                color = kind == ExitKind.Elite ? assets.eliteColor
                      : kind == ExitKind.Boss ? assets.bossColor
                      : kind == ExitKind.Finish ? assets.finishColor
                      : assets.ColorFor(reward);
            }

            MaterialPropertyBlock block = new MaterialPropertyBlock();
            sign.GetPropertyBlock(block);
            block.SetColor(BaseColorId, color);
            block.SetColor(EmissionId, color * 1.5f);
            sign.SetPropertyBlock(block);
        }

        private void Update()
        {
            if (!IsOpen) return;

            // İşaret süzülür ve döner
            if (sign != null)
            {
                sign.transform.localPosition = signBase + Vector3.up * (Mathf.Sin(Time.time * 2.5f) * 0.12f);
                sign.transform.Rotate(0f, 90f * Time.deltaTime, 0f, Space.World);
            }

            if (used) return;
            PlayerRoot player = PlayerRoot.Instance;
            if (player == null || passPoint == null) return;

            // Mesafe dairesi yerine kapı yerel uzayında çizgiyi geçme kontrolü (kenardan geçiş veya yüksek hızda kaçırmayı önler)
            Vector3 localPlayer = transform.InverseTransformPoint(player.transform.position);
            float passZ = transform.InverseTransformPoint(passPoint.position).z;
            if (localPlayer.z >= passZ && Mathf.Abs(localPlayer.x) <= passHalfWidth)
            {
                used = true;
                onPassed?.Invoke(this);
            }
        }
    }
}
