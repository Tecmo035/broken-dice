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

        [Header("Tasarım ızgarası (sadece Scene penceresinde; oyunda görünmez)")]
        [SerializeField, Tooltip("Zeminin üstünde 1x1 kareler çizilsin mi? 1 kare = karakterin kapladığı alan.")] private bool showGrid = true;
        [SerializeField, Tooltip("Ana çizgi aralığı (kare). Her bu kadar karede bir çizgi daha belirgin olur.")] private int majorEvery = 5;
        [SerializeField] private Color gridColor = new Color(1f, 1f, 1f, 0.12f);
        [SerializeField] private Color majorColor = new Color(1f, 0.85f, 0.4f, 0.35f);

        private DungeonRun run;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        private bool clearedOnce; // Oda bir kez temizlendi (geliştirici panelindeki zorla temizleme ikinci kez ödül vermesin)
#endif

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
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            clearedOnce = true;
#endif

            CurrencyPickup.AttractAll();
            run.OnRoomCleared(this);
            SpawnChest();
        }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        /// <summary>Oda henüz temizlenmedi mi? (Geliştirici paneli.)</summary>
        public bool DevCanClear => run != null && !clearedOnce;

        /// <summary>Savaş akışını durdurur: bekleyen başlangıç ve dalgalar (yeni düşman doğmaz).</summary>
        public void DevStopCombat()
        {
            StopAllCoroutines();
            if (waves != null)
            {
                waves.Cleared -= OnCleared;
                waves.DevStop();
            }
        }

        /// <summary>
        /// Odayı zorla temizler: dalgalar durur, düşmanlar ödülsüz ölür, normal temizleme akışı çalışır
        /// (+1 zar, sandık, kapılar).
        /// </summary>
        public void DevForceClear()
        {
            if (!DevCanClear) return;
            DevStopCombat();
            SpawnWarning.DevCancelAll();
            foreach (EnemyController e in EnemyController.Active.ToArray()) if (e != null) e.Kill(false);
            OnCleared();
        }
#endif

        private void SpawnChest()
        {
            RoomAssets assets = RoomAssets.Instance;
            bool eliteChest = kind == RoomKind.Elite;
            if ((Reward == RoomReward.None && !eliteChest) || assets == null || assets.chestPrefab == null)
            {
                run.OpenExits(this);
                return;
            }

            Transform point = chestPoint != null ? chestPoint : transform;
            RewardChest chest = Instantiate(assets.chestPrefab, point.position, point.rotation, transform);

            // Elit odanın sandığı sadece Kırıntı verir, normal sandıktan fazla
            if (kind == RoomKind.Elite)
            {
                chest.transform.localScale *= 1.3f;
                chest.Setup(RoomReward.Currency, () => run.OpenExits(this), assets.eliteChestAmount);
                return;
            }
            chest.Setup(Reward, () => run.OpenExits(this));
        }

#if UNITY_EDITOR
        /// <summary>
        /// Harita tasarımı için ızgara: zeminin üstünde 1x1 birimlik kareler (karakter 1 kare kaplar).
        /// Sadece editörde çizilir; oyunda ve çıktıda hiç görünmez. Kapatmak için Show Grid kutusunu kaldır.
        /// </summary>
        private void OnDrawGizmos()
        {
            if (!showGrid) return;
            Transform floor = transform.Find("Geometry/Floor");
            Collider col = floor != null ? floor.GetComponent<Collider>() : null;
            if (col == null) return;

            Bounds b = col.bounds;
            float y = b.max.y + 0.02f;
            int minX = Mathf.FloorToInt(b.min.x), maxX = Mathf.CeilToInt(b.max.x);
            int minZ = Mathf.FloorToInt(b.min.z), maxZ = Mathf.CeilToInt(b.max.z);
            int origin = Mathf.RoundToInt(transform.position.x);
            int originZ = Mathf.RoundToInt(transform.position.z);
            int major = Mathf.Max(1, majorEvery);

            for (int x = minX; x <= maxX; x++)
            {
                Gizmos.color = (x - origin) % major == 0 ? majorColor : gridColor;
                Gizmos.DrawLine(new Vector3(x, y, minZ), new Vector3(x, y, maxZ));
            }
            for (int z = minZ; z <= maxZ; z++)
            {
                Gizmos.color = (z - originZ) % major == 0 ? majorColor : gridColor;
                Gizmos.DrawLine(new Vector3(minX, y, z), new Vector3(maxX, y, z));
            }

            // Ölçek referansı: girişte karakterin kapladığı 1x1 kare
            if (entryPoint != null)
            {
                Vector3 e = entryPoint.position;
                Gizmos.color = new Color(0.3f, 0.7f, 1f, 0.8f);
                Gizmos.DrawWireCube(new Vector3(Mathf.Floor(e.x) + 0.5f, y + 1f, Mathf.Floor(e.z) + 0.5f), new Vector3(1f, 2f, 1f));
            }
        }
#endif
    }
}
