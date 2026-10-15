using Unity.AI.Navigation;
using UnityEngine;
using UnityEngine.AI;

namespace BrokenDice.Core
{
    /// <summary>
    /// Oyun başlarken NavMesh'i otomatik pişirir. Böylece odalar değiştikçe elle "Bake" yapmak gerekmez.
    /// Bu nesnenin altındaki collider'lar yürünebilir alan ve engel olarak sayılır.
    ///
    /// Önemli: Zeminden yüksek her engelin (sütun, kutu, alçak siper, duvar) üstü yürünemez işaretlenir.
    /// Aksi hâlde kutuların tepesinde küçük NavMesh adacıkları oluşur ve doğan düşmanlar oraya
    /// yerleşip kutunun içinde/üstünde sıkışır. Elle yapılan odalarda da otomatik çalışır.
    /// </summary>
    [DefaultExecutionOrder(-1000), RequireComponent(typeof(NavMeshSurface))]
    public class RuntimeNavMeshBaker : MonoBehaviour
    {
        [SerializeField, Tooltip("Üst yüzeyi zeminden bu kadar yüksek olan collider'ların üstü yürünemez sayılır.")]
        private float obstacleTopThreshold = 0.3f;

        private void Awake()
        {
            MarkObstacleTopsUnwalkable();
            GetComponent<NavMeshSurface>().BuildNavMesh();
        }

        private void MarkObstacleTopsUnwalkable()
        {
            int notWalkable = NavMesh.GetAreaFromName("Not Walkable");
            if (notWalkable < 0) notWalkable = 1;
            float groundTop = transform.position.y + obstacleTopThreshold;

            foreach (Collider col in GetComponentsInChildren<Collider>())
            {
                if (col == null || col.isTrigger || col.bounds.max.y <= groundTop) continue;
                // Kendi ayarı olan nesnelere (örn. patlayan fıçı) dokunulmaz
                if (col.GetComponent<NavMeshModifier>() != null || col.GetComponentInParent<NavMeshModifier>() != null) continue;

                NavMeshModifier modifier = col.gameObject.AddComponent<NavMeshModifier>();
                modifier.overrideArea = true;
                modifier.area = notWalkable;
            }
        }
    }
}
