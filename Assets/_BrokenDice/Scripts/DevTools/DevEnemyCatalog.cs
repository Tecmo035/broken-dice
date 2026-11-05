#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System.Collections.Generic;
using BrokenDice.Dungeons;
using BrokenDice.Enemies;
using BrokenDice.Rooms;
using UnityEngine;

namespace BrokenDice.DevTools
{
    /// <summary>
    /// Geliştirici panelinin doğurabileceği düşmanlar ve elit özellik havuzu.
    /// Düşman prefabları Resources'ta olmadığı için oyunun kendi verisinden toplanır:
    /// WorldCatalog → temalar → odalar → WaveSpawner → karşılaşmalar (düşmanlar + elit havuzu).
    /// Editor'de ayrıca Prefabs/Enemies klasörü taranır (hiçbir odada kullanılmayan düşmanlar da çıksın).
    /// İlk kullanımda bir kez toplanır.
    /// </summary>
    public static class DevEnemyCatalog
    {
        private const string EditorEnemyFolder = "Assets/_BrokenDice/Prefabs/Enemies";

        private static List<EnemyController> enemies;
        private static List<EliteAffix> affixes;
        private static Color eliteTint = new Color(0.75f, 0.35f, 1f);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            enemies = null;
            affixes = null;
        }

        /// <summary>Doğurulabilecek düşman prefabları (isme göre sıralı).</summary>
        public static IReadOnlyList<EnemyController> Enemies { get { Collect(); return enemies; } }

        /// <summary>Elit düşmanın rastgele özellik alacağı havuz.</summary>
        public static IReadOnlyList<EliteAffix> Affixes { get { Collect(); return affixes; } }

        /// <summary>Elit rengi (ilk bulunan karşılaşmadan).</summary>
        public static Color EliteTint { get { Collect(); return eliteTint; } }

        public static string NameOf(EnemyController enemy)
        {
            if (enemy == null) return "-";
            return enemy.Definition != null && !string.IsNullOrEmpty(enemy.Definition.displayName) ? enemy.Definition.displayName : enemy.name;
        }

        private static void Collect()
        {
            if (enemies != null) return;
            enemies = new List<EnemyController>();
            affixes = new List<EliteAffix>();
            bool tintFound = false;

            WorldCatalog world = WorldCatalog.Instance;
            if (world != null && world.themes != null)
            {
                foreach (RealmDefinition realm in world.themes)
                {
                    if (realm == null) continue;
                    if (realm.normalRooms != null) foreach (Room r in realm.normalRooms) AddRoom(r, ref tintFound);
                    if (realm.eliteRooms != null) foreach (Room r in realm.eliteRooms) AddRoom(r, ref tintFound);
                    AddRoom(realm.bossArena, ref tintFound);
                }
            }

#if UNITY_EDITOR
            // Editor: klasördeki bütün düşman prefabları
            foreach (string guid in UnityEditor.AssetDatabase.FindAssets("t:Prefab", new[] { EditorEnemyFolder }))
            {
                GameObject go = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(UnityEditor.AssetDatabase.GUIDToAssetPath(guid));
                AddEnemy(go);
            }
#endif

            enemies.Sort((a, b) => string.CompareOrdinal(NameOf(a), NameOf(b)));
        }

        private static void AddRoom(Room room, ref bool tintFound)
        {
            if (room == null) return;
            foreach (WaveSpawner spawner in room.GetComponentsInChildren<WaveSpawner>(true))
            {
                EncounterDefinition encounter = spawner.Encounter;
                if (encounter == null) continue;

                if (!tintFound)
                {
                    eliteTint = encounter.eliteTint;
                    tintFound = true;
                }
                if (encounter.elitePool != null)
                {
                    foreach (EliteAffix a in encounter.elitePool) if (a != null && !affixes.Contains(a)) affixes.Add(a);
                }
                if (encounter.waves == null) continue;
                foreach (EncounterDefinition.Wave wave in encounter.waves)
                {
                    if (wave == null || wave.entries == null) continue;
                    foreach (EncounterDefinition.WaveEntry entry in wave.entries) if (entry != null) AddEnemy(entry.enemyPrefab);
                }
            }
        }

        private static void AddEnemy(GameObject prefab)
        {
            if (prefab == null) return;
            EnemyController enemy = prefab.GetComponent<EnemyController>();
            if (enemy != null && !enemies.Contains(enemy)) enemies.Add(enemy);
        }
    }
}
#endif
