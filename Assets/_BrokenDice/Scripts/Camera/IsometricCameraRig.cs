using UnityEngine;

namespace BrokenDice.CameraSystem
{
    /// <summary>
    /// Hedefi sabit bir açıdan takip eden izometrik (ortografik) kamera.
    /// Açı hiç değişmez; sadece konum hedefi yumuşakça izler. Ekran sarsıntısı da buradan verilir.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public class IsometricCameraRig : MonoBehaviour
    {
        [Header("Hedef")]
        [SerializeField, Tooltip("Takip edilecek nesne (oyuncu).")]
        private Transform target;

        [Header("Açı")]
        [SerializeField, Tooltip("Aşağı bakış açısı (derece). 90 tam tepeden bakıştır.")]
        private float pitch = 50f;

        [SerializeField, Tooltip("Yatay dönüş açısı (derece). 45 klasik izometrik görünümdür.")]
        private float yaw = 45f;

        [Header("Uzaklık ve Yakınlık")]
        [SerializeField, Tooltip("Hedeften uzaklık. Ortografik kamerada görüntüyü büyütmez, nesnelerin kesilmesini önler.")]
        private float distance = 30f;

        [SerializeField, Tooltip("Ortografik boyut. Küçüldükçe görüntü yakınlaşır.")]
        private float orthographicSize = 9f;

        [Header("Takip")]
        [SerializeField, Tooltip("Takip yumuşaklığı (saniye). 0 = anında.")]
        private float smoothTime = 0.12f;

        [Header("Sarsıntı")]
        [SerializeField, Tooltip("Sarsıntının titreşim sıklığı.")]
        private float shakeFrequency = 28f;

        /// <summary>Sahnedeki ana izometrik kamera.</summary>
        public static IsometricCameraRig Main { get; private set; }

        private Camera cam;
        private Vector3 followPosition;   // Sarsıntı eklenmemiş takip konumu
        private Vector3 followVelocity;
        private float shakeStrength;
        private float shakeDuration;
        private float shakeTimeLeft;

        // Geçici odak (ör. demo sonunda sunağa dönüş): hedef, yumuşaklık ve yakınlık geçici olarak değişir
        private Transform focusTarget;
        private float focusSmoothTime;
        private float focusOrthoSize;
        private float currentOrthoSize = -1f;
        private float orthoVelocity;

        private void Awake()
        {
            Main = this;
            cam = GetComponent<Camera>();
            SnapToTarget();
        }

        private void OnDestroy()
        {
            if (Main == this) Main = null;
        }

        private void LateUpdate()
        {
            if (target == null) return;

            ApplyLens();
            float smooth = focusTarget != null ? focusSmoothTime : smoothTime;
            followPosition = Vector3.SmoothDamp(followPosition, GetDesiredPosition(), ref followVelocity, smooth);
            transform.position = followPosition + GetShakeOffset();
        }

        /// <summary>Takip edilecek hedefi değiştirir.</summary>
        public void SetTarget(Transform newTarget)
        {
            target = newTarget;
        }

        /// <summary>
        /// Kamerayı geçici olarak başka bir noktaya yavaşça götürür (oyuncu takibi bırakılır).
        /// orthoSize ≤ 0 ise yakınlık değişmez. Bitince <see cref="ClearFocus"/> çağrılmalı.
        /// </summary>
        public void SetFocus(Transform focus, float focusSmooth, float orthoSize)
        {
            focusTarget = focus;
            focusSmoothTime = Mathf.Max(0.01f, focusSmooth);
            focusOrthoSize = orthoSize;
        }

        /// <summary>Geçici odağı bırakır; kamera yumuşakça oyuncuya ve normal yakınlığa döner.</summary>
        public void ClearFocus(float returnSmooth = 0.6f)
        {
            if (focusTarget == null) return;
            focusTarget = null;
            focusOrthoSize = -1f;
            focusSmoothTime = Mathf.Max(0.01f, returnSmooth);
        }

        /// <summary>Kamerayı yumuşatma olmadan hedefin üstüne yerleştirir (sahne kurulumu, ışınlanma).</summary>
        public void SnapToTarget()
        {
            ApplyLens();
            if (target == null) return;

            followPosition = GetDesiredPosition();
            followVelocity = Vector3.zero;
            transform.position = followPosition;
        }

        /// <summary>Ekranı sarsar. Daha güçlü bir sarsıntı zayıf olanın yerine geçer.</summary>
        public void Shake(float strength, float duration)
        {
            // Ayarlar: ekran sarsıntısı kapalı / yarım / tam
            strength *= BrokenDice.Core.GameSettings.ShakeFactor;
            if (strength <= 0f) return;
            float remaining = shakeDuration > 0f ? shakeStrength * (shakeTimeLeft / shakeDuration) : 0f;
            if (strength < remaining) return;

            shakeStrength = strength;
            shakeDuration = Mathf.Max(0.01f, duration);
            shakeTimeLeft = shakeDuration;
        }

        private Vector3 GetShakeOffset()
        {
            if (shakeTimeLeft <= 0f) return Vector3.zero;

            // Sarsıntı gerçek zamanla işler; zaman yavaşlaması (hit-stop) sırasında da devam eder
            shakeTimeLeft -= Time.unscaledDeltaTime;
            float fade = Mathf.Clamp01(shakeTimeLeft / shakeDuration);
            float t = Time.unscaledTime * shakeFrequency;

            float x = (Mathf.PerlinNoise(t, 0.37f) - 0.5f) * 2f;
            float y = (Mathf.PerlinNoise(0.71f, t) - 0.5f) * 2f;
            return (transform.right * x + transform.up * y) * shakeStrength * fade;
        }

        private void ApplyLens()
        {
            // Editörde Awake çalışmadan çağrılabildiği için kamerayı burada da bul
            if (cam == null) cam = GetComponent<Camera>();

            transform.rotation = Quaternion.Euler(pitch, yaw, 0f);
            cam.orthographic = true;

            // Odak varken yakınlık yavaşça değişir; odak bitince normale döner
            float wanted = focusTarget != null && focusOrthoSize > 0f ? focusOrthoSize : orthographicSize;
            if (currentOrthoSize < 0f || !Application.isPlaying) currentOrthoSize = wanted;
            else currentOrthoSize = Mathf.SmoothDamp(currentOrthoSize, wanted, ref orthoVelocity, Mathf.Max(0.05f, focusSmoothTime));
            cam.orthographicSize = currentOrthoSize;
        }

        private Vector3 GetDesiredPosition()
        {
            Transform t = focusTarget != null ? focusTarget : target;
            return t.position - transform.rotation * Vector3.forward * distance;
        }
    }
}
