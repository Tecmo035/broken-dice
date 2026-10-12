using UnityEngine;

namespace BrokenDice.Player
{
    /// <summary>
    /// Fare imlecinin zemindeki karşılığını hesaplar ve oyuncuyu o yöne çevirir.
    /// Fizik raycast yerine matematiksel bir düzlem kullanılır; böylece duvarlar ve düşmanlar nişanı bozmaz.
    /// </summary>
    [DefaultExecutionOrder(-50)]
    [RequireComponent(typeof(PlayerInputReader))]
    public class PlayerAim : MonoBehaviour
    {
        [SerializeField, Tooltip("Nişan ışını için kamera. Boş bırakılırsa ana kamera kullanılır.")]
        private Camera aimCamera;

        [SerializeField, Tooltip("Nişan yönüne dönme hızı (derece/saniye).")]
        private float turnSpeed = 900f;

        /// <summary>Farenin zemin üzerinde gösterdiği nokta.</summary>
        public Vector3 AimPoint { get; private set; }

        /// <summary>Oyuncudan nişan noktasına giden yatay, normalize yön.</summary>
        public Vector3 AimDirection { get; private set; } = Vector3.forward;

        private PlayerInputReader input;

        private void Awake()
        {
            input = GetComponent<PlayerInputReader>();
            if (aimCamera == null) aimCamera = Camera.main;
        }

        private void Update()
        {
            if (aimCamera == null)
            {
                aimCamera = Camera.main;
                if (aimCamera == null) return;
            }

            UpdateAim();
            RotateTowardsAim();
        }

        private void UpdateAim()
        {
            Ray ray = aimCamera.ScreenPointToRay(input.PointerPosition);

            // Oyuncunun ayak hizasından geçen yatay düzlem
            Plane ground = new Plane(Vector3.up, new Vector3(0f, transform.position.y, 0f));
            if (!ground.Raycast(ray, out float distance)) return;

            AimPoint = ray.GetPoint(distance);

            Vector3 toAim = AimPoint - transform.position;
            toAim.y = 0f;

            // İmleç tam oyuncunun üstündeyse önceki yönü koru
            if (toAim.sqrMagnitude > 0.0001f)
            {
                AimDirection = toAim.normalized;
            }
        }

        private void RotateTowardsAim()
        {
            if (input.Locked) return;

            Quaternion target = Quaternion.LookRotation(AimDirection, Vector3.up);
            transform.rotation = Quaternion.RotateTowards(transform.rotation, target, turnSpeed * Time.deltaTime);
        }
    }
}
