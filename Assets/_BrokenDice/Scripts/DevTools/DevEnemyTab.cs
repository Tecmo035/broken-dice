#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System.Collections.Generic;
using BrokenDice.Enemies;
using BrokenDice.Player;
using UnityEngine;

namespace BrokenDice.DevTools
{
    /// <summary>
    /// DÜŞMAN sekmesi: tür, adet (1-10) ve elit seçimiyle imlecin gösterdiği noktaya (kolda oyuncunun önüne) doğurur.
    /// Doğurma oyunun kendi uyarı çemberiyle (SpawnWarning) yapılır, zindan zorluğu uygulanır.
    /// Ayrıca: bütün düşmanları öldür, yapay zekâyı dondur.
    /// </summary>
    public class DevEnemyTab : IDevTab
    {
        private const int MaxCount = 10;
        private const float SpawnDelay = 0.35f;
        private const float SpreadRadius = 1.4f;

        private readonly DevSpawnCursor cursor;
        private int enemyIndex;
        private int count = 1;
        private bool elite;

        public DevEnemyTab(DevSpawnCursor cursor)
        {
            this.cursor = cursor;
        }

        public string Title => "DÜŞMAN";

        public void Build(DevPanelView view, DevPanel panel)
        {
            IReadOnlyList<EnemyController> enemies = DevEnemyCatalog.Enemies;

            view.AddHeader("DOĞUR · imlecin gösterdiği sarı noktaya (kolda oyuncunun önüne)");
            if (enemies.Count == 0)
            {
                view.AddHeader("Düşman bulunamadı (WorldCatalog odalarında karşılaşma yok).");
            }
            else
            {
                view.AddOption("Tür", () => DevEnemyCatalog.NameOf(enemies[Mathf.Clamp(enemyIndex, 0, enemies.Count - 1)]),
                    d => enemyIndex = (enemyIndex + d + enemies.Count) % enemies.Count);
                view.AddOption("Adet", () => count.ToString(), d => count = Mathf.Clamp(count + d, 1, MaxCount));
                view.AddOption("Elit", () => elite ? "EVET" : "HAYIR", _ => elite = !elite);
                view.AddButton(() => $"Doğur: {count} x {DevEnemyCatalog.NameOf(enemies[Mathf.Clamp(enemyIndex, 0, enemies.Count - 1)])}{(elite ? " (elit)" : "")}",
                    () => Spawn(enemies[Mathf.Clamp(enemyIndex, 0, enemies.Count - 1)]));
            }

            view.AddHeader(() => $"SAHNE · {EnemyController.Active.Count} düşman");
            view.AddButton("Bütün düşmanları öldür (ödülsüz)", KillAll);
            view.AddOption("Yapay zekâyı dondur", () => EnemyController.DevAIFrozen ? "AÇIK" : "KAPALI",
                _ => EnemyController.DevAIFrozen = !EnemyController.DevAIFrozen);

            // Sahte Peygamber (1-9 bossu): yukarıdan "Sahte Peygamber" türüyle doğurulur
            view.AddHeader("SAHTE PEYGAMBER");
            view.AddButton("Peygamber: hemen 2. faza geç", () => { foreach (FalseProphetBoss p in ActiveProphets()) p.DevSkipToPhaseTwo(); });
            view.AddButton("Peygamber: hemen geri çekil (bölüm biter)", () => { foreach (FalseProphetBoss p in ActiveProphets()) p.DevRetreat(); });
        }

        private static List<FalseProphetBoss> ActiveProphets()
        {
            List<FalseProphetBoss> list = new List<FalseProphetBoss>();
            foreach (EnemyController e in EnemyController.Active)
            {
                if (e == null) continue;
                FalseProphetBoss p = e.GetComponent<FalseProphetBoss>();
                if (p != null) list.Add(p);
            }
            if (list.Count == 0) Debug.Log("[Broken Dice] Sahnede Sahte Peygamber yok (Tür: Sahte Peygamber ile doğur).");
            return list;
        }

        private void Spawn(EnemyController prefab)
        {
            PlayerRoot player = PlayerRoot.Instance;
            if (prefab == null || player == null) return;

            Vector3 center = cursor != null ? cursor.Point : player.transform.position + player.transform.forward * 4f;
            DifficultySettings difficulty = DifficultySettings.Current;
            bool makeElite = elite;

            for (int i = 0; i < count; i++)
            {
                // Birden fazlaysa noktanın çevresine halka şeklinde dağılır
                Vector3 offset = Vector3.zero;
                if (count > 1)
                {
                    float angle = i * Mathf.PI * 2f / count;
                    offset = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * SpreadRadius;
                }

                SpawnWarning.Spawn(prefab.gameObject, center + offset, SpawnDelay, enemy =>
                {
                    if (enemy == null) return;
                    enemy.ApplyDifficulty(difficulty.enemyHealthMultiplier, difficulty.enemySpeedMultiplier);
                    if (makeElite) MakeElite(enemy);
                });
            }
        }

        /// <summary>Havuzdan rastgele 1-2 özellik (dalga sistemindeki elitlerle aynı kural).</summary>
        private static void MakeElite(EnemyController enemy)
        {
            List<EliteAffix> pool = new List<EliteAffix>(DevEnemyCatalog.Affixes);
            for (int i = pool.Count - 1; i > 0; i--)
            {
                int j = Random.Range(0, i + 1);
                (pool[i], pool[j]) = (pool[j], pool[i]);
            }
            int take = Mathf.Min(pool.Count, Random.Range(1, 3));
            enemy.MakeElite(pool.GetRange(0, take), DevEnemyCatalog.EliteTint);
        }

        private static void KillAll()
        {
            SpawnWarning.DevCancelAll();
            // Hedef mankenleri ölümsüzdür ve DPS sayacını bozmaması için atlanır
            foreach (EnemyController e in EnemyController.Active.ToArray())
            {
                if (e != null && e.GetComponent<TrainingDummy>() == null) e.Kill(false);
            }
        }
    }
}
#endif
