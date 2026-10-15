using System.Collections.Generic;
using BrokenDice.Core;
using BrokenDice.Dungeons;
using BrokenDice.Sanctuary;
using UnityEngine;

namespace BrokenDice.UI
{
    /// <summary>
    /// Yıldız haritası: zindan kapısından açılır. Sekmeler dünyalardır (Dünya 1 · Mahzen ...),
    /// kartlar o dünyanın 9 bölümüdür. Tamamlanan bölümler tekrar oynanabilir, sıradaki bölüm vurgulanır,
    /// sonrakiler kilitlidir. 9. bölüm her zaman boss bölümüdür.
    /// </summary>
    public class DungeonSelectScreen : SanctuaryScreen
    {
        private static readonly Color DoneColor = new Color(0.55f, 0.8f, 0.55f);
        private static readonly Color NextColor = new Color(0.95f, 0.76f, 0.31f);
        private static readonly Color BossColor = new Color(0.85f, 0.25f, 0.2f);
        private static readonly Color LockedColor = new Color(0.4f, 0.4f, 0.45f);

        /// <summary>Seçim yapılınca girilecek kapı (SanctuaryHub atar).</summary>
        public DungeonPortal Portal { get; set; }

        private readonly Dictionary<int, DungeonDefinition> cache = new Dictionary<int, DungeonDefinition>();
        private readonly List<int> shownNumbers = new List<int>();

        private static int PerWorld => WorldCatalog.Instance != null ? Mathf.Max(1, WorldCatalog.Instance.dungeonsPerWorld) : 9;
        private static int Highest => GameProgress.HighestUnlockedDungeon;
        private static int MaxWorld => WorldGenerator.WorldOf(Highest, PerWorld);

        protected override string Title => "YILDIZ HARİTASI";
        protected override int TabCount => MaxWorld;

        protected override string TabLabel(int index)
        {
            int world = index + 1;
            WorldCatalog c = WorldCatalog.Instance;
            string theme = c != null && c.themes != null && c.themes.Length > 0 && c.themes[(world - 1) % c.themes.Length] != null
                ? c.themes[(world - 1) % c.themes.Length].displayName.ToUpperInvariant() : "";
            return $"DÜNYA {world} · {theme}";
        }

        protected override void Awake()
        {
            base.Awake();
            // 9 kart tek satıra sığsın
            maxFullCards = 0;
            smallCardSize = new Vector2(185f, 330f);
        }

        protected override void OnOpen()
        {
            // Açık olan en yüksek bölümün dünyası ve kartı seçili gelir
            tab = MaxWorld - 1;
            highlighted = WorldGenerator.IndexInWorld(Highest, PerWorld) - 1;
        }

        protected override void BuildCards()
        {
            shownNumbers.Clear();
            int world = tab + 1;
            for (int k = 1; k <= PerWorld; k++)
            {
                int number = WorldGenerator.NumberOf(world, k);
                shownNumbers.Add(number);
                BoonCardView card = AddCard();
                if (card == null) continue;

                DungeonDefinition d = Get(number);
                bool boss = k == PerWorld;
                bool done = number < Highest;
                bool next = number == Highest;
                bool locked = number > Highest;

                string status = done ? "TAMAMLANDI ✓" : next ? "SIRADAKİ" : "KİLİTLİ";
                string desc = d == null ? "" :
                    $"Oda: {d.MinRooms}–{d.MaxRooms}\nCan ×{d.enemyHealthMultiplier:0.0#}\nÖdül {d.completionCurrency}" + (boss ? "\n\n<color=#d9534a>BOSS</color>" : "");
                Color color = locked ? LockedColor : boss ? BossColor : next ? NextColor : DoneColor;
                card.BindCustom($"{world}-{k}", status, desc, "", color, locked);
            }
        }

        protected override string CardHint(int index)
        {
            if (index < 0 || index >= shownNumbers.Count) return "";
            int n = shownNumbers[index];
            if (n > Highest) return "";
            if (index != highlighted && UIInput.UsingGamepad) return "";
            return n == Highest ? "<color=#f2c24f>Gir</color>" : "Tekrar oyna";
        }

        protected override string Info
        {
            get
            {
                DungeonDefinition next = Get(Highest);
                string name = next != null ? next.displayName : Highest.ToString();
                return $"Sıradaki bölüm: {name}   ·   Geri alınan yüz: {GameProgress.Shards.Count}";
            }
        }

        protected override void OnConfirm(int index)
        {
            if (index < 0 || index >= shownNumbers.Count) return;
            int number = shownNumbers[index];
            if (number > Highest)
            {
                Deny(index, "Bu bölüm kilitli. Önce önceki bölümü bitir.");
                return;
            }
            if (Portal == null) { Deny(index, "Zindan kapısı bulunamadı."); return; }

            DungeonPortal portal = Portal;
            Close();
            portal.EnterDungeon(number);
        }

        private DungeonDefinition Get(int number)
        {
            if (!cache.TryGetValue(number, out DungeonDefinition d) || d == null)
            {
                d = WorldGenerator.CreateDungeon(number);
                cache[number] = d;
            }
            return d;
        }
    }
}
