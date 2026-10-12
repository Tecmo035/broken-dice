using Unity.AI.Navigation;
using UnityEngine;

namespace BrokenDice.Core
{
    /// <summary>
    /// Oyun başlarken NavMesh'i otomatik pişirir. Böylece odalar değiştikçe elle "Bake" yapmak gerekmez.
    /// Bu nesnenin altındaki collider'lar yürünebilir alan ve engel olarak sayılır.
    /// </summary>
    [DefaultExecutionOrder(-1000), RequireComponent(typeof(NavMeshSurface))]
    public class RuntimeNavMeshBaker : MonoBehaviour
    {
        private void Awake()
        {
            GetComponent<NavMeshSurface>().BuildNavMesh();
        }
    }
}
