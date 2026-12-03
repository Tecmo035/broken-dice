using System.Collections.Generic;
using BrokenDice.Player;
using UnityEngine;

namespace BrokenDice.Core
{
    /// <summary>
    /// Yere düşen Kader Kırıntısı. Önce etrafa saçılır, oyuncu yaklaşınca ona doğru çekilir ve toplanır.
    /// </summary>
    public class CurrencyPickup : MonoBehaviour
    {
        [SerializeField, Tooltip("Bu parçanın değeri.")]
        private int value = 1;

        [SerializeField, Tooltip("Oyuncu bu mesafeye gelince parça ona doğru uçar.")]
        private float magnetRadius = 3.5f;

        [SerializeField, Tooltip("Toplanma mesafesi.")]
        private float collectRadius = 0.7f;

        [SerializeField, Tooltip("Çekilme hızı (saniyede artar).")]
        private float flyAcceleration = 40f;

        [SerializeField, Tooltip("Saçılma süresi; bu sürede toplanamaz.")]
        private float scatterDuration = 0.35f;

        [SerializeField] private Transform visual;

        private Vector3 scatterFrom;
        private Vector3 scatterTo;
        private float age;
        private float flySpeed;
        private bool attracted;

        public int Value { get => value; set => this.value = Mathf.Max(1, value); }

        private static readonly List<CurrencyPickup> All = new List<CurrencyPickup>();

        /// <summary>Yerdeki tüm Kırıntıları oyuncuya çeker (oda temizlenince).</summary>
        public static void AttractAll()
        {
            foreach (CurrencyPickup p in All) if (p != null) p.attracted = true;
        }

        private void OnEnable() => All.Add(this);
        private void OnDisable() => All.Remove(this);

        /// <summary>Düşmandan çıkarken çağrılır: parçayı rastgele bir noktaya saçar.</summary>
        public void Scatter(Vector3 origin, float radius)
        {
            Vector2 offset = Random.insideUnitCircle * radius;
            scatterFrom = origin + Vector3.up * 0.8f;
            scatterTo = new Vector3(origin.x + offset.x, 0.3f, origin.z + offset.y);
            transform.position = scatterFrom;
            age = 0f;
        }

        private void Awake()
        {
            scatterFrom = scatterTo = transform.position;
        }

        private void Update()
        {
            age += Time.deltaTime;

            // Görsel hafifçe döner ve süzülür
            if (visual != null)
            {
                visual.Rotate(0f, 180f * Time.deltaTime, 0f, Space.World);
            }

            if (age < scatterDuration)
            {
                // Kavisli saçılma
                float t = age / scatterDuration;
                Vector3 p = Vector3.Lerp(scatterFrom, scatterTo, t);
                p.y += Mathf.Sin(t * Mathf.PI) * 0.8f;
                transform.position = p;
                return;
            }

            PlayerRoot player = PlayerRoot.Instance;
            if (player == null || !player.Dice.IsAlive) return;

            Vector3 target = player.transform.position + Vector3.up * 0.8f;
            float distance = Vector3.Distance(transform.position, target);

            if (!attracted && distance <= magnetRadius) attracted = true;

            if (attracted)
            {
                flySpeed += flyAcceleration * Time.deltaTime;
                transform.position = Vector3.MoveTowards(transform.position, target, flySpeed * Time.deltaTime);

                if (Vector3.Distance(transform.position, target) <= collectRadius)
                {
                    // Lütuflar toplanan Kırıntıyı artırabilir
                    float gain = player.Modifiers != null ? player.Modifiers.CurrencyGainMultiplier : 1f;
                    Currency.Add(Mathf.Max(1, Mathf.RoundToInt(value * gain)));
                    BrokenDice.Audio.SoundManager.Play(BrokenDice.Audio.SoundId.KirintiToplama, transform.position);
                    Destroy(gameObject);
                }
            }
            else
            {
                // Yerde beklerken hafif zıplama
                Vector3 p = transform.position;
                p.y = scatterTo.y + Mathf.Sin(age * 3f) * 0.08f;
                transform.position = p;
            }
        }
    }
}
