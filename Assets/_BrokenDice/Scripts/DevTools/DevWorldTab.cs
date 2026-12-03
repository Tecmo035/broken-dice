#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System.Collections;
using BrokenDice.Core;
using BrokenDice.Dungeons;
using BrokenDice.Sanctuary;
using BrokenDice.Enemies;
using BrokenDice.Rooms;
using UnityEngine;

namespace BrokenDice.DevTools
{
    /// <summary>
    /// BÖLÜM sekmesi: dünya ve bölüm seçimi (1-1 … 2-9) → o zindan geliştirici koşusu olarak başlar.
    /// Zindandayken: odayı temizle, sonraki odaya geç, doğrudan elit/boss odasına git.
    /// </summary>
    public class DevWorldTab : IDevTab
    {
        public string Title => "BÖLÜM";

        public void Build(DevPanelView view, DevPanel panel)
        {
            view.AddHeader("OYUN ALANI · geliştirici sahnesi (kayda yazılmaz)");
            view.AddButton("Oyun Alanı", panel.OpenPlayground);
            if (DpsMeter.Instance != null)
            {
                view.AddButton("DPS Sayacını Sıfırla (R)", () => DpsMeter.Instance?.ResetStats());
            }

            WorldCatalog catalog = WorldCatalog.Instance;
            if (catalog == null || catalog.themes == null || catalog.themes.Length == 0)
            {
                view.AddHeader("Dünya kataloğu bulunamadı (Resources/Dungeons/WorldCatalog).");
                return;
            }

            int perWorld = Mathf.Max(1, catalog.dungeonsPerWorld);
            int worlds = Mathf.Max(2, catalog.themes.Length);

            view.AddHeader("BÖLÜM SEÇ · geliştirici koşusu (ilerleme ve ödül yazılmaz)");
            for (int w = 1; w <= worlds; w++)
            {
                int world = w;
                RealmDefinition theme = catalog.themes[(world - 1) % catalog.themes.Length];
                view.AddHeader($"Dünya {world} · {(theme != null ? theme.displayName : "?")} · {world}-{perWorld} boss");
                view.AddGrid(perWorld,
                    i => $"{world}-{i + 1}",
                    i => panel.StartDungeon(WorldGenerator.NumberOf(world, i + 1)));
            }

            BuildSanctuarySection(view, panel, catalog);

            DungeonRun run = DungeonRun.Current;
            if (run == null)
            {
                view.AddHeader("Zindanda değilsin: oda düğmeleri zindanda çıkar.");
                return;
            }

            view.AddHeader(() => RunInfo(run));
            view.AddButton("Odayı temizle", () => ClearRoom(panel, run));
            view.AddButton("Sonraki odaya geç", () => { if (run != null) run.DevNextRoom(); });
            view.AddButton(() => run != null && run.Dungeon != null && run.Dungeon.isBossDungeon ? "Doğrudan boss arenasına git" : "Doğrudan elit odaya git",
                () => { if (run != null) run.DevFinalRoom(); });
        }

        /// <summary>Parça Sunağı ve demo sonu: parça ver/al, oturma animasyonlarını sıfırla, demo sonunu tetikle.</summary>
        private static void BuildSanctuarySection(DevPanelView view, DevPanel panel, WorldCatalog catalog)
        {
            view.AddHeader($"PARÇA SUNAĞI · kayda yazılır {DevPanelView.PermanentTag}");
            System.Collections.Generic.HashSet<int> seen = new System.Collections.Generic.HashSet<int>();
            foreach (RealmDefinition realm in catalog.themes)
            {
                if (realm == null || !seen.Add(realm.realmIndex)) continue;
                int index = realm.realmIndex;
                string name = realm.displayName;
                view.AddOption($"Parça: {name}", () => GameProgress.Shards.Contains(index) ? "VAR" : "YOK", _ =>
                {
                    GameProgress.DevSetShard(index, !GameProgress.Shards.Contains(index));
                    SaveSystem.Save();
                });
            }
            view.AddHeader(() => $"NPC KİLİTLERİ · bulunan: {(GameProgress.FoundNpcs.Count == 0 ? "yok" : string.Join(", ", GameProgress.FoundNpcs))}  {DevPanelView.PermanentTag}");
            view.AddButton("NPC kilitlerini sıfırla (Eğitmen ve Tüccar kilitli)", () =>
            {
                GameProgress.DevSetAllNpcsFound(false);
                SaveSystem.Save();
            });
            view.AddButton("Bütün NPC'leri aç", () =>
            {
                GameProgress.DevSetAllNpcsFound(true);
                SaveSystem.Save();
            });
            // Ses olayları: kaç kez çaldı, klibi var mı (klipsiz olanları görmek için)
            view.AddHeader("SES OLAYLARI  (sayı = bu oturumda çalma, KLİPSİZ = asset'e klip takılmamış)");
            foreach (BrokenDice.Audio.SoundId id in System.Enum.GetValues(typeof(BrokenDice.Audio.SoundId)))
            {
                BrokenDice.Audio.SoundId sid = id;
                view.AddHeader(() =>
                {
                    if (!BrokenDice.Audio.SoundManager.Stats.TryGetValue(sid, out BrokenDice.Audio.SoundManager.Stat st)) return "   " + sid + ": henüz çalmadı";
                    string state = st.missingAsset ? "ASSET YOK" : st.missingClip ? "KLİPSİZ" : "çaldı";
                    float ago = UnityEngine.Time.unscaledTime - st.lastTime;
                    return "   " + sid + ": " + st.count + " kez · " + state + (ago < 1f ? "  ◀" : "");
                });
            }
            view.AddButton("Sinematik izlenme kaydını sıfırla (hepsi yeniden tam oynar)", () =>
            {
                BrokenDice.Core.GameProgress.DevClearSeenCinematics();
                BrokenDice.Core.SaveSystem.Save();
            });
            view.AddButton("1-9 kaçış sekansını şimdi oynat (bitince başladığın yere dönersin)", () =>
            {
                if (BrokenDice.Player.PlayerRoot.Instance == null || BrokenDice.Rooms.EscapeSequence.IsRunning) return;
                panel.Close();
                BrokenDice.Rooms.EscapeSequence.Play(BrokenDice.Player.PlayerRoot.Instance, null);
            });
            view.AddButton("Parça oturma animasyonlarını yeniden oynat", () =>
            {
                GameProgress.DevResetPlacedShards();
                SaveSystem.Save();
            });
            view.AddButton(() => DemoEndSequence.Instance != null
                    ? "Demo sonu ekranını şimdi göster"
                    : $"Demo sonu: bir sonraki Sığınak dönüşünde göster ({(GameProgress.DemoEndSeen ? "görüldü" : "görülmedi")})",
                () =>
                {
                    if (DemoEndSequence.Instance != null)
                    {
                        panel.Close();
                        DemoEndSequence.Instance.Play();
                    }
                    else
                    {
                        GameProgress.SetDemoEndSeen(false);
                        SaveSystem.Save();
                    }
                });
        }

        private static string RunInfo(DungeonRun run)
        {
            if (run == null || run.Dungeon == null) return "Zindan yükleniyor...";
            string dev = DungeonSession.IsDevRun ? " · <color=#f2c24f>GELİŞTİRİCİ KOŞUSU</color>" : "";
            string room = run.CurrentRoom != null ? run.CurrentRoom.Kind.ToString() : "-";
            return $"ŞU AN: {run.Dungeon.displayName}{dev}\nOda {run.RoomNumber}/{run.TotalRooms} ({room})";
        }

        /// <summary>
        /// Odayı zorla temizler. Ölünce bölünen düşmanlar (balçık) bir sonraki karelerde çıkabildiği için
        /// kısa bir süre kalanlar da öldürülür.
        /// </summary>
        private static void ClearRoom(DevPanel panel, DungeonRun run)
        {
            if (run == null || run.CurrentRoom == null || !run.CurrentRoom.DevCanClear) return;
            run.CurrentRoom.DevForceClear();
            panel.StartCoroutine(KillLeftovers());
        }

        private static IEnumerator KillLeftovers()
        {
            float end = Time.unscaledTime + 1f;
            while (Time.unscaledTime < end)
            {
                foreach (EnemyController e in EnemyController.Active.ToArray()) if (e != null) e.Kill(false);
                yield return null;
            }
        }
    }
}
#endif
