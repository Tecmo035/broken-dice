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
        public static void Spawn(GameObject prefab, Vector3 position, float delay, Action<EnemyController> onSpawned)
        {
            GameObject go = new GameObject("[SpawnWarning]");
            SpawnWarning warning = go.AddComponent<SpawnWarning>();
            warning.StartCoroutine(warning.Run(prefab, position, delay, onSpawned));
        }

        private IEnumerator Run(GameObject prefab, Vector3 position, float delay, Action<EnemyController> onSpawned)
        {
            if (prefab == null || !NavMesh.SamplePosition(position, out NavMeshHit hit, 3f, NavMesh.AllAreas))
            {
                onSpawned?.Invoke(null);
                Destroy(gameObject);
                yield break;
            }

            Vector3 spawnPosition = hit.position;
            Telegraph circle = Telegraph.Circle(spawnPosition, 0.9f, delay);
            yield return new WaitForSeconds(delay);
            if (circle != null) circle.Finish();

            Quaternion rotation = Quaternion.Euler(0f, UnityEngine.Random.Range(0f, 360f), 0f);
            GameObject enemy = Instantiate(prefab, spawnPosition, rotation);
            onSpawned?.Invoke(enemy.GetComponent<EnemyController>());
            Destroy(gameObject);
        }
    }
}
