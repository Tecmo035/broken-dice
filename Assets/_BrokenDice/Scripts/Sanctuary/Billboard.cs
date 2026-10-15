using UnityEngine;

namespace BrokenDice.Sanctuary
{
    /// <summary>Dünyadaki yazıların (karakter adları) her zaman kameraya bakmasını sağlar. İsteğe bağlı yavaş dönüş ve süzülme.</summary>
    public class Billboard : MonoBehaviour
    {
        [SerializeField, Tooltip("Açıkken kameraya bakar; kapalıyken sadece döner (örn. tanrının zarı).")] private bool faceCamera = true;
        [SerializeField, Tooltip("Kendi ekseninde dönüş (derece/sn).")] private Vector3 spin = Vector3.zero;
        [SerializeField, Tooltip("Yukarı aşağı süzülme miktarı.")] private float bobAmount = 0f;
        [SerializeField] private float bobSpeed = 1.5f;

        private Vector3 basePosition;

        private void Start() => basePosition = transform.localPosition;

        private void LateUpdate()
        {
            if (faceCamera && Camera.main != null)
            {
                transform.rotation = Camera.main.transform.rotation;
            }
            else if (spin != Vector3.zero)
            {
                transform.Rotate(spin * Time.deltaTime, Space.Self);
            }

            if (bobAmount > 0f) transform.localPosition = basePosition + Vector3.up * (Mathf.Sin(Time.time * bobSpeed) * bobAmount);
        }
    }
}
