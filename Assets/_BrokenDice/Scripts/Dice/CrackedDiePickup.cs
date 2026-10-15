using BrokenDice.Combat;
using UnityEngine;

namespace BrokenDice.Dice
{
    /// <summary>
    /// Oyuncu vurulunca yere düşen çatlak zar.
    /// Süresi dolmadan üstünden geçilirse zar geri gelir; dolarsa kaybolur. Yerdeki zar cana sayılmaz.
    /// </summary>
    public class CrackedDiePickup : MonoBehaviour
    {
        [SerializeField, Tooltip("Toplama mesafesi (yatay).")] private float pickupRadius = 1.3f;
        [SerializeField, Tooltip("Son kaç saniyede yanıp sönsün.")] private float blinkTime = 1f;
        [SerializeField, Tooltip("Fırlama süresi; bu sürede toplanamaz.")] private float flightTime = 0.45f;
        [SerializeField] private Transform visual;

        private DiceHand owner;
        private float lifetime;
        private float remaining;
        private bool finished;
        private Vector3 restPosition;
        private Vector3 startPosition;
        private float age;

        /// <summary>Kalan sürenin oranı (1 = yeni düştü, 0 = kayboluyor). HUD kullanır.</summary>
        public float Remaining01 => lifetime > 0f ? Mathf.Clamp01(remaining / lifetime) : 0f;

        /// <summary>Çatlayan zarın yüz sayısı (toplanınca aynı zar geri gelir).</summary>
        public int Faces { get; private set; } = 6;

        public void Init(DiceHand hand, Vector3 from, Vector3 to, float duration, int faces = 6)
        {
            owner = hand;
            Faces = faces;
            lifetime = remaining = duration;
            startPosition = from;
            restPosition = FindGround(to);
            transform.position = from;
            age = 0f;
        }

        private void Update()
        {
            if (finished) return;

            age += Time.deltaTime;

            // Önce kavis çizerek düşeceği yere uçar; uçarken toplanamaz ve süresi işlemez
            if (age < flightTime)
            {
                float t = age / flightTime;
                Vector3 p = Vector3.Lerp(startPosition, restPosition, t);
                p.y += Mathf.Sin(t * Mathf.PI) * 1.5f;
                transform.position = p;
                if (visual != null) visual.Rotate(540f * Time.deltaTime, 360f * Time.deltaTime, 0f, Space.Self);
                return;
            }
            transform.position = restPosition;

            remaining -= Time.deltaTime;

            // Hafif süzülme ve son saniyede yanıp sönme
            if (visual != null)
            {
                visual.position = restPosition + Vector3.up * (Mathf.Sin(Time.time * 4f) * 0.05f);
                visual.gameObject.SetActive(remaining > blinkTime || Mathf.Repeat(Time.time * 10f, 1f) > 0.4f);
            }

            if (owner != null && owner.IsAlive)
            {
                Vector3 a = owner.transform.position; a.y = 0f;
                Vector3 b = restPosition; b.y = 0f;
                if (Vector3.Distance(a, b) <= pickupRadius)
                {
                    finished = true;
                    owner.RestoreFromPickup(this);
                    Destroy(gameObject);
                    return;
                }
            }

            if (remaining <= 0f)
            {
                finished = true;
                if (owner != null) owner.PickupExpired(this);
                Destroy(gameObject);
            }
        }

        /// <summary>Zarın düşeceği zemin noktasını bulur (düşman ve oyuncu collider'larını yok sayar).</summary>
        private static Vector3 FindGround(Vector3 position)
        {
            RaycastHit[] hits = Physics.RaycastAll(position + Vector3.up * 2f, Vector3.down, 10f, ~0, QueryTriggerInteraction.Ignore);
            float bestDistance = float.MaxValue;
            float groundY = 0f;

            foreach (RaycastHit hit in hits)
            {
                if (hit.collider is CharacterController) continue;
                if (hit.collider.GetComponentInParent<IDamageable>() != null) continue;
                if (hit.distance < bestDistance)
                {
                    bestDistance = hit.distance;
                    groundY = hit.point.y;
                }
            }

            return new Vector3(position.x, groundY + 0.2f, position.z);
        }
    }
}
