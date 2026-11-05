using System;
using System.Collections;
using UnityEngine;
using UnityEngine.AI;

namespace BrokenDice.Enemies
{
    /// <summary>
    /// Düşmanı yerde kısa bir uyarı çemberinden sonra doğurur. Oyuncu düşmanın nereden geleceğini görür,
    /// düşman dibinde aniden belirmez.
    /// </summary>
    public class SpawnWarning : MonoBehaviour
    {
        private bool completed;

        private void Complete()
        {
            if (completed) return;
            completed = true;
            Pending = Mathf.Max(0, Pending - 1);
        }

        // Sahne değişirken yarıda kalan uyarı sayacı bozmasın
        private void OnDestroy()
        {
            Complete();
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            Live.Remove(this);
#endif
        }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        /// <summary>Süren uyarılar (geliştirici paneli iptal edebilsin diye).</summary>
        private static readonly System.Collections.Generic.List<SpawnWarning> Live = new System.Collections.Generic.List<SpawnWarning>();

        /// <summary>Geliştirici paneli: süren bütün uyarıları iptal eder, düşmanlar doğmaz.</summary>
        public static void DevCancelAll()
        {
            foreach (SpawnWarning w in Live.ToArray())
            {
                if (w == null) continue;
                if (w.devCircle != null) w.devCircle.Finish(); // Yerdeki uyarı çemberi de kalkar
                Destroy(w.gameObject);
            }
            Live.Clear();
        }

        private Telegraph devCircle;
#endif

        /// <summary>Henüz doğmamış (uyarısı süren) düşman sayısı. Oda temizliği bunları da bekler.</summary>
        public static int Pending { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => Pending = 0;

        public static void Spawn(GameObject prefab, Vector3 position, float delay, Action<EnemyController> onSpawned)
        {
            Pending++;
            GameObject go = new GameObject("[SpawnWarning]");
            SpawnWarning warning = go.AddComponent<SpawnWarning>();
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            Live.Add(warning);
#endif
            warning.StartCoroutine(warning.Run(prefab, position, delay, onSpawned));
        }

        private IEnumerator Run(GameObject prefab, Vector3 position, float delay, Action<EnemyController> onSpawned)
        {
            if (prefab == null || !TryFindGround(position, out Vector3 spawnPosition))
            {
                Complete();
                onSpawned?.Invoke(null);
                Destroy(gameObject);
                yield break;
            }

            Telegraph circle = Telegraph.Circle(spawnPosition, 0.9f, delay);
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            devCircle = circle;
#endif
            yield return new WaitForSeconds(delay);
            if (circle != null) circle.Finish();

            Quaternion rotation = Quaternion.Euler(0f, UnityEngine.Random.Range(0f, 360f), 0f);
            GameObject enemy = Instantiate(prefab, spawnPosition, rotation);
            Complete();
            onSpawned?.Invoke(enemy.GetComponent<EnemyController>());
            Destroy(gameObject);
        }

        /// <summary>
        /// İstenen noktaya yakın, zemin hizasında ve engel içinde olmayan bir doğma noktası bulur.
        /// Nokta bir kutunun içine denk gelirse çevresinde halka halka arar.
        /// </summary>
        private static bool TryFindGround(Vector3 position, out Vector3 result)
        {
            result = position;
            float[] radii = { 0f, 1f, 2f, 3f, 4.5f };
            foreach (float r in radii)
            {
                int samples = r <= 0f ? 1 : 10;
                float startAngle = UnityEngine.Random.Range(0f, 360f);
                for (int i = 0; i < samples; i++)
                {
                    float a = (startAngle + i * 360f / samples) * Mathf.Deg2Rad;
                    Vector3 candidate = position + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * r;
                    if (!NavMesh.SamplePosition(candidate, out NavMeshHit hit, 1f, NavMesh.AllAreas)) continue;

                    // Zemin hizasında olmalı (kutu tepesi değil) ve gövde bir engelle çakışmamalı
                    if (Mathf.Abs(hit.position.y - position.y) > 0.4f) continue;
                    if (IsBlocked(hit.position)) continue;

                    result = hit.position;
                    return true;
                }
            }
            return false;
        }

        private static readonly Collider[] Overlaps = new Collider[16];

        private static bool IsBlocked(Vector3 ground)
        {
            Vector3 bottom = ground + Vector3.up * 0.55f;
            Vector3 top = ground + Vector3.up * 1.5f;
            int count = Physics.OverlapCapsuleNonAlloc(bottom, top, 0.45f, Overlaps, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                Collider c = Overlaps[i];
                if (c == null) continue;
                // Düşmanlar ve oyuncu engel sayılmaz (kalabalıkta yine doğabilsin)
                if (c.GetComponentInParent<EnemyController>() != null) continue;
                if (c is CharacterController || c.GetComponentInParent<BrokenDice.Player.PlayerRoot>() != null) continue;
                return true;
            }
            return false;
        }
    }
}
