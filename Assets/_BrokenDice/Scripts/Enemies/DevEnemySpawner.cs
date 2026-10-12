using System.Collections.Generic;
using BrokenDice.Player;
using UnityEngine;
using UnityEngine.AI;

namespace BrokenDice.Enemies
{
    /// <summary>
    /// SADECE TEST İÇİN: sahnede hep belli sayıda düşman tutar, ölen yerine yenisini doğurur.
    /// Gerçek odalarda dalga sistemi (Aşama 4) kullanılacak.
    /// </summary>
    public class DevEnemySpawner : MonoBehaviour
    {
        [SerializeField] private GameObject enemyPrefab;
        [SerializeField, Tooltip("Aynı anda kaç düşman olsun.")] private int aliveCount = 3;
        [SerializeField, Tooltip("Ölen düşmanın yerine yenisi kaç saniye sonra gelsin.")] private float respawnDelay = 2f;
        [SerializeField, Tooltip("Oyuncuya bundan yakın noktada doğmasın.")] private float minDistanceToPlayer = 6f;
        [SerializeField, Tooltip("Doğma noktaları. Boşsa bu nesnenin çocukları kullanılır.")] private Transform[] spawnPoints;

        private readonly List<GameObject> alive = new List<GameObject>();
        private float timer;

        private void Start()
        {
            if (spawnPoints == null || spawnPoints.Length == 0)
            {
                spawnPoints = new Transform[transform.childCount];
                for (int i = 0; i < transform.childCount; i++) spawnPoints[i] = transform.GetChild(i);
            }

            for (int i = 0; i < aliveCount; i++) Spawn();
        }

        private void Update()
        {
            alive.RemoveAll(e => e == null);

            if (alive.Count >= aliveCount)
            {
                timer = respawnDelay;
                return;
            }

            timer -= Time.deltaTime;
            if (timer <= 0f)
            {
                Spawn();
                timer = respawnDelay;
            }
        }

        private void Spawn()
        {
            if (enemyPrefab == null || spawnPoints.Length == 0) return;

            Transform point = PickPoint();
            if (!NavMesh.SamplePosition(point.position, out NavMeshHit hit, 3f, NavMesh.AllAreas)) return;

            GameObject enemy = Instantiate(enemyPrefab, hit.position, point.rotation);
            alive.Add(enemy);
        }

        private Transform PickPoint()
        {
            PlayerRoot player = PlayerRoot.Instance;
            for (int attempt = 0; attempt < 8; attempt++)
            {
                Transform p = spawnPoints[Random.Range(0, spawnPoints.Length)];
                if (player == null || Vector3.Distance(p.position, player.transform.position) >= minDistanceToPlayer) return p;
            }
            return spawnPoints[Random.Range(0, spawnPoints.Length)];
        }
    }
}
