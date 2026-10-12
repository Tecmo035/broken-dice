using System.Collections;
using BrokenDice.Core;
using BrokenDice.Enemies;
using UnityEngine;

namespace BrokenDice.Rooms
{
    /// <summary>
    /// Bir odanın akışı: giriş → kapılar kilitli → dalgalar → temizlendi (+1 zar) → sandık → kapılar açılır.
    /// Her oda bir prefabdır; zindan (DungeonRun) odaları sırayla yükler.
    /// Oda şablonu: EntryPoint, ChestPoint, WaveSpawner (çocukları doğma noktası), RoomExit'ler.
    /// </summary>
    public class Room : MonoBehaviour
    {
        [SerializeField] private RoomKind kind = RoomKind.Normal;
        [SerializeField, Tooltip("Oyuncunun odaya girdiği nokta (ileri yönü odanın içine baksın).")] private Transform entryPoint;
        [SerializeField, Tooltip("Sandığın çıkacağı nokta.")] private Transform chestPoint;
        [SerializeField] private WaveSpawner waves;
        [SerializeField, Tooltip("Çıkış kapıları. Tek kapı gereken durumlarda (elit/bitiş) ilki kullanılır.")] private RoomExit[] exits;
        [SerializeField, Tooltip("Girişten sonra savaşın başlaması için bekleme.")] private float startDelay = 0.8f;

        private DungeonRun run;

        public RoomKind Kind => kind;
        public Transform EntryPoint => entryPoint != null ? entryPoint : transform;
        public RoomExit[] Exits => exits;
        public RoomReward Reward { get; private set; }

        /// <summary>DungeonRun oyuncuyu girişe yerleştirdikten sonra çağırır.</summary>
        public void Enter(DungeonRun owner, RoomReward reward)
        {
            run = owner;
            Reward = reward;
            foreach (RoomExit exit in exits) if (exit != null) exit.Lock();
            StartCoroutine(BeginCombat());
        }

        private IEnumerator BeginCombat()
        {
            yield return new WaitForSeconds(startDelay);

            if (waves != null && waves.HasEncounter)
            {
                waves.Cleared += OnCleared;
                waves.Begin();
            }
            else
            {
                OnCleared();
            }
        }

        private void OnCleared()
        {
            if (waves != null) waves.Cleared -= OnCleared;

            CurrencyPickup.AttractAll();
            run.OnRoomCleared(this);
            SpawnChest();
        }

        private void SpawnChest()
        {
            RoomAssets assets = RoomAssets.Instance;
            if (Reward == RoomReward.None || assets == null || assets.chestPrefab == null)
            {
                run.OpenExits(this);
                return;
            }

            Transform point = chestPoint != null ? chestPoint : transform;
            RewardChest chest = Instantiate(assets.chestPrefab, point.position, point.rotation, transform);
            chest.Setup(Reward, () => run.OpenExits(this));
        }
    }
}
