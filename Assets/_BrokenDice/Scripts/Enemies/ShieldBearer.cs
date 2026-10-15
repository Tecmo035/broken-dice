using BrokenDice.Combat;
using BrokenDice.UI;
using UnityEngine;

namespace BrokenDice.Enemies
{
    /// <summary>
    /// Kalkan: önden gelen zarı sonuç atmadan sektirir ("ENGELLENDİ").
    /// Kalkanlı düşman yavaş döner; yanından ya da arkasından vurmak gerekir.
    /// Saldırıdan sonraki toparlanma anında kalkanını indirir: o an önden de vurulabilir.
    /// </summary>
    [RequireComponent(typeof(EnemyController))]
    public class ShieldBearer : MonoBehaviour, IDieContactHandler
    {
        [SerializeField, Tooltip("Kalkan görseli (indirilince aşağı iner).")] private Transform shield;
        [SerializeField, Tooltip("Kalkanın koruduğu açı (önden, derece).")] private float shieldAngle = 140f;
        [SerializeField, Tooltip("Saldırıdan sonraki toparlanmada kalkan insin mi? (vurma penceresi)")] private bool lowerWhileRecovering = true;
        [SerializeField, Tooltip("İnik kalkanın aşağı kayma miktarı.")] private float loweredOffset = 0.7f;

        private EnemyController controller;
        private Vector3 raisedPosition;
        private Quaternion raisedRotation;

        /// <summary>Kalkan şu an kalkık mı?</summary>
        public bool IsRaised => controller != null && !controller.IsDead && !(lowerWhileRecovering && controller.IsRecovering);

        private void Awake()
        {
            controller = GetComponent<EnemyController>();
            if (shield != null)
            {
                raisedPosition = shield.localPosition;
                raisedRotation = shield.localRotation;
            }
        }

        public DieContactResult OnDieContact(Vector3 dieDirection)
        {
            if (!IsRaised) return DieContactResult.Accept;
            Vector3 fromDie = -dieDirection;
            fromDie.y = 0f;
            return Vector3.Angle(transform.forward, fromDie) <= shieldAngle * 0.5f ? DieContactResult.Deflect : DieContactResult.Accept;
        }

        private void Update()
        {
            if (shield == null) return;
            // Kalkan inip kalkarken yumuşak geçiş (oyuncu vurma penceresini görsün)
            bool raised = IsRaised;
            Vector3 targetPos = raised ? raisedPosition : raisedPosition + Vector3.down * loweredOffset;
            Quaternion targetRot = raised ? raisedRotation : raisedRotation * Quaternion.Euler(35f, 0f, 0f);
            float k = 1f - Mathf.Exp(-14f * Time.deltaTime);
            shield.localPosition = Vector3.Lerp(shield.localPosition, targetPos, k);
            shield.localRotation = Quaternion.Slerp(shield.localRotation, targetRot, k);
        }
    }
}
