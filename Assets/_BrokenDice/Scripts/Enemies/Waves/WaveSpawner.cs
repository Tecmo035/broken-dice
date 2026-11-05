using System;
using System.Collections;
using System.Collections.Generic;
using BrokenDice.Player;
using BrokenDice.UI;
using UnityEngine;

namespace BrokenDice.Enemies
{
    /// <summary>
    /// Bir karşılaşmanın dalgalarını sırayla doğurur. Son dalga da temizlenince Cleared olayı çağrılır
    /// (Aşama 5'te oda kapıları, +1 zar ve sandık buna bağlanacak).
    /// Doğma noktaları: bu nesnenin çocukları ya da spawnPoints listesi.
    /// </summary>
    public class WaveSpawner : MonoBehaviour
    {
        [SerializeField] private EncounterDefinition encounter;
        [SerializeField, Tooltip("Sahne başlayınca kendiliğinden başlasın mı? (Odalarda kapıdan girince başlatılacak.)")] private bool autoStart = true;
        [SerializeField, Tooltip("SADECE TEST: bitince birkaç saniye sonra baştan başlar.")] private bool loopForTesting = false;
        [SerializeField, Tooltip("Düşman doğmadan önceki uyarı süresi.")] private float spawnWarningTime = 0.8f;
        [SerializeField, Tooltip("Oyuncuya bundan yakın noktada doğmasın.")] private float minDistanceToPlayer = 5f;
        [SerializeField] private Transform[] spawnPoints;

        /// <summary>Bir dalga başlayınca (dalga numarası, 0'dan).</summary>
        public event Action<int> WaveStarted;
        /// <summary>Tüm dalgalar temizlenince.</summary>
        public event Action Cleared;

        public bool IsRunning { get; private set; }
        public bool IsCleared { get; private set; }
        public int CurrentWave { get; private set; } = -1;

        /// <summary>Bu odada savaşılacak dalga var mı?</summary>
        public bool HasEncounter => encounter != null && encounter.waves != null && encounter.waves.Length > 0;

        private int pendingSpawns;

        private void Start()
        {
            if (spawnPoints == null || spawnPoints.Length == 0)
            {
                spawnPoints = new Transform[transform.childCount];
                for (int i = 0; i < transform.childCount; i++) spawnPoints[i] = transform.GetChild(i);
            }

            if (autoStart) Begin();
        }

        /// <summary>Karşılaşmayı başlatır.</summary>
        public void Begin()
        {
            if (IsRunning || encounter == null || encounter.waves == null || encounter.waves.Length == 0) return;
            StartCoroutine(Run());
        }

        private IEnumerator Run()
        {
            IsRunning = true;

            do
            {
                IsCleared = false;
                int total = encounter.waves.Length;

                for (int i = 0; i < total; i++)
                {
                    EncounterDefinition.Wave wave = encounter.waves[i];
                    yield return new WaitForSeconds(wave.delayBefore);

                    CurrentWave = i;
                    WaveStarted?.Invoke(i);
                    Announce(total > 1 ? $"DALGA {i + 1}/{total}" : "SAVAŞ");
                    SpawnWave(wave);

                    // Son dalgada herkes ölmeli; diğerlerinde eşik kadar düşman kalınca sıradaki gelir
                    int threshold = i == total - 1 ? 0 : Mathf.Max(0, wave.nextWaveWhenAliveAtMost);
                    while (pendingSpawns > 0 || EnemyController.Active.Count > threshold) yield return null;
                }

                // Çağrılan ve bölünerek doğan yaratıklar dahil herkes ölene kadar bekle
                while (pendingSpawns > 0 || SpawnWarning.Pending > 0 || EnemyController.Active.Count > 0) yield return null;

                IsCleared = true;
                // Son düşman ölünce kısa ağır çekim: oda bitirme anı ödül gibi hissedilsin
                BrokenDice.Combat.SlowMotion.Play(0.2f, 0.7f);
                Announce("TEMİZLENDİ");
                Cleared?.Invoke();

                if (loopForTesting) yield return new WaitForSeconds(3f);
            }
            while (loopForTesting);

            IsRunning = false;
        }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        /// <summary>Bu odanın karşılaşması (geliştirici paneli düşman ve elit listesini buradan toplar).</summary>
        public EncounterDefinition Encounter => encounter;

        /// <summary>Geliştirici paneli: dalgaları durdurur ve temizlenmiş sayar (Cleared olayı çağrılmaz).</summary>
        public void DevStop()
        {
            StopAllCoroutines();
            IsRunning = false;
            IsCleared = true;
            pendingSpawns = 0;
        }
#endif

        private void SpawnWave(EncounterDefinition.Wave wave)
        {
            if (wave.entries == null) return;

            List<Transform> points = new List<Transform>(spawnPoints);
            Shuffle(points);
            int pointIndex = 0;

            DifficultySettings difficulty = DifficultySettings.Current;

            foreach (EncounterDefinition.WaveEntry entry in wave.entries)
            {
                if (entry == null || entry.enemyPrefab == null) continue;

                // Zorluk düşman sayısını artırabilir (kesirli kısım ihtimal olarak eklenir)
                float scaled = entry.count * difficulty.enemyCountMultiplier;
                int count = Mathf.Max(1, Mathf.FloorToInt(scaled) + (UnityEngine.Random.value < scaled % 1f ? 1 : 0));
                // Boss sayısı zorlukla çoğalmaz
                EnemyController template = entry.enemyPrefab.GetComponent<EnemyController>();
                if (template != null && template.Definition != null && template.Definition.isBoss) count = Mathf.Max(1, entry.count);

                for (int n = 0; n < count; n++)
                {
                    Vector3 position = PickPosition(points, ref pointIndex);
                    float eliteChance = Mathf.Clamp01(wave.eliteChance + difficulty.eliteChanceBonus);
                    pendingSpawns++;

                    SpawnWarning.Spawn(entry.enemyPrefab, position, spawnWarningTime, enemy =>
                    {
                        pendingSpawns--;
                        if (enemy == null) return;
                        enemy.ApplyDifficulty(difficulty.enemyHealthMultiplier, difficulty.enemySpeedMultiplier);
                        if (UnityEngine.Random.value < eliteChance) MakeElite(enemy);
                    });
                }
            }
        }

        private Vector3 PickPosition(List<Transform> points, ref int index)
        {
            PlayerRoot player = PlayerRoot.Instance;

            for (int attempt = 0; attempt < points.Count; attempt++)
            {
                Transform p = points[index % points.Count];
                index++;
                if (player == null || Vector3.Distance(p.position, player.transform.position) >= minDistanceToPlayer)
                {
                    // Aynı noktadan çıkanlar üst üste binmesin
                    Vector2 jitter = UnityEngine.Random.insideUnitCircle * 1.2f;
                    return p.position + new Vector3(jitter.x, 0f, jitter.y);
                }
            }

            return points.Count > 0 ? points[index++ % points.Count].position : transform.position;
        }

        private void MakeElite(EnemyController enemy)
        {
            List<EliteAffix> pool = new List<EliteAffix>();
            if (encounter.elitePool != null) foreach (EliteAffix a in encounter.elitePool) if (a != null) pool.Add(a);
            Shuffle(pool);

            int count = Mathf.Min(pool.Count, UnityEngine.Random.Range(1, encounter.maxAffixesPerElite + 1));
            enemy.MakeElite(pool.GetRange(0, count), encounter.eliteTint);
        }

        private void Announce(string text)
        {
            PlayerRoot player = PlayerRoot.Instance;
            if (player != null) DamageNumbers.Show(player.transform.position + Vector3.up * 3f, text, UITextKey.Title, 0.6f, 40f);
        }

        private static void Shuffle<T>(IList<T> list)
        {
            for (int i = list.Count - 1; i > 0; i--)
            {
                int j = UnityEngine.Random.Range(0, i + 1);
                (list[i], list[j]) = (list[j], list[i]);
            }
        }
    }
}
