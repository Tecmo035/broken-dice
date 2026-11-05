#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System.Collections.Generic;
using BrokenDice.Core;
using BrokenDice.Dice;
using BrokenDice.Player;
using BrokenDice.Sanctuary;
using UnityEngine;

namespace BrokenDice.DevTools
{
    /// <summary>
    /// OYUNCU sekmesi.
    ///   Oturumluk (kayda yazılmaz): ölümsüzlük, zar sayısı, her zar için bir yüz satırı ("Zar 1 ‹ d6 ›"), tam iyileş.
    ///   KALICI (kayda yazılır): +1000 Kırıntı, dört stat.
    ///
    /// Zar satırlarının sırası panelin kendi listesinden gelir (DevSession.DiceOverride, sıralanmamış).
    /// DiceHand zarları kendi içinde büyükten küçüğe sıralar; panel o sırayı kullansaydı yüz değişince
    /// satırlar yer değiştirir, seçim başka zara kayardı.
    /// </summary>
    public class DevPlayerTab : IDevTab
    {
        /// <summary>Panelden eklenen yeni zarın yüzü.</summary>
        private const int AddedDieFaces = 6;

        /// <summary>"Hepsini d6 yap" düğmesinin yüzü.</summary>
        private const int ResetFaces = 6;

        private static List<int> faceOptions;

        public string Title => "OYUNCU";

        public void Build(DevPanelView view, DevPanel panel)
        {
            PlayerRoot player = PlayerRoot.Instance;

            view.AddHeader("OTURUM · kayda yazılmaz");
            view.AddOption("Ölümsüzlük", () => DevSession.GodMode ? "AÇIK" : "KAPALI", _ => DevSession.GodMode = !DevSession.GodMode);

            if (player == null || player.Dice == null)
            {
                view.AddHeader("Sahnede oyuncu yok: zar ayarları oyuncu doğunca çıkar.");
            }
            else
            {
                BuildDice(view, panel, player);
            }

            view.AddHeader("KALICI · kayda hemen yazılır");
            view.AddButton(() => $"+1000 Kırıntı (şu an {Currency.Amount})  {DevPanelView.PermanentTag}", () =>
            {
                // Geliştirici koşusu sürse de kalıcı (koşu başı görüntüsüne de eklenir)
                DevSession.AddPermanentCurrency(1000);
                SaveSystem.Save();
            });
            foreach (StatType stat in PlayerStats.All)
            {
                StatType s = stat;
                view.AddOption($"{PlayerStats.DisplayName(s)}  {DevPanelView.PermanentTag}", () => PlayerStats.Get(s).ToString(), d =>
                {
                    // Taban değerin (5) altına inmez
                    PlayerStats.Set(s, PlayerStats.Get(s) + d);
                    SaveSystem.Save();
                });
            }
        }

        // ---------------------------------------------------------------- Zarlar

        private void BuildDice(DevPanelView view, DevPanel panel, PlayerRoot player)
        {
            view.AddHeader(() => DiceSummary(player));
            if (!player.Dice.IsAlive) return;

            view.AddOption("Zar sayısı", () => $"{DisplayFaces(player).Count} / {DiceHand.AbsoluteMaxDice}", d =>
            {
                if (ChangeDiceCount(player, d)) panel.Rebuild(true); // Satırlar eklenip silinir
            });

            int count = DisplayFaces(player).Count;
            for (int i = 0; i < count; i++)
            {
                int slot = i;
                view.AddOption($"Zar {slot + 1}", () =>
                {
                    List<int> faces = DisplayFaces(player);
                    return slot < faces.Count ? $"d{faces[slot]}" : "-";
                }, d => ChangeFace(player, slot, d));
            }

            view.AddButton($"Hepsini d{ResetFaces} yap", () =>
            {
                List<int> faces = DisplayFaces(player);
                for (int i = 0; i < faces.Count; i++) faces[i] = ResetFaces;
                Apply(player, faces);
            });
            view.AddButton("Tam iyileş (bütün zarlar)", () => HealFull(player));
            view.AddButton(() => DevSession.DiceOverride != null ? "Kayda dön (zarlar)" : "Kayda dön (zarlar zaten kayıttaki gibi)", () =>
            {
                RevertDice(player);
                panel.Rebuild(true);
            });
        }

        /// <summary>
        /// Oyunun desteklediği yüzler: Loadout.StartingFaces'ten Loadout.FaceStep adımıyla Zar Ustası'nın
        /// tavanına (SanctuaryCatalog.maxFaces, yoksa 20 — DiceMasterScreen ile aynı) kadar.
        /// </summary>
        private static List<int> FaceOptions
        {
            get
            {
                if (faceOptions != null) return faceOptions;
                SanctuaryCatalog catalog = SanctuaryCatalog.Instance;
                int max = catalog != null ? catalog.maxFaces : 20;
                int step = Mathf.Max(1, Loadout.FaceStep);
                faceOptions = new List<int>();
                for (int f = Loadout.StartingFaces; f <= max; f += step) faceOptions.Add(f);
                if (faceOptions.Count == 0) faceOptions.Add(Loadout.StartingFaces);
                return faceOptions;
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => faceOptions = null;

        /// <summary>
        /// Panelde gösterilen zar sırası. Paneldeki liste oyuncunun zarlarıyla aynı yüzleri taşıyorsa o sıra,
        /// değilse (örn. Zar Ustası'ndan zar alındı) oyuncunun zarları. Her çağrıda yeni bir kopya döner.
        /// </summary>
        private static List<int> DisplayFaces(PlayerRoot player)
        {
            IReadOnlyList<int> hand = player != null && player.Dice != null ? player.Dice.SlotFaces : null;
            if (hand == null) return new List<int>();
            List<int> own = DevSession.DiceOverride;
            if (own != null && SameFaces(own, hand)) return new List<int>(own);
            return new List<int>(hand);
        }

        /// <summary>İki liste aynı yüzleri (sıradan bağımsız) taşıyor mu?</summary>
        private static bool SameFaces(List<int> a, IReadOnlyList<int> b)
        {
            if (a.Count != b.Count) return false;
            List<int> rest = new List<int>(a);
            foreach (int f in b) if (!rest.Remove(f)) return false;
            return true;
        }

        /// <summary>Yüzü bir sonraki/önceki desteklenen yüze geçirir (başa/sona döner).</summary>
        private static int Step(int faces, int delta)
        {
            List<int> options = FaceOptions;
            int index = options.IndexOf(faces);
            if (index >= 0) return options[(index + delta + options.Count) % options.Count];

            // Listede olmayan yüz: yöne göre en yakın desteklenen yüz
            if (delta > 0)
            {
                foreach (int f in options) if (f > faces) return f;
                return options[0];
            }
            for (int i = options.Count - 1; i >= 0; i--) if (options[i] < faces) return options[i];
            return options[options.Count - 1];
        }

        private static string DiceSummary(PlayerRoot player)
        {
            if (player == null || player.Dice == null) return "";
            if (!player.Dice.IsAlive) return "Oyuncu ölü: zar değişiklikleri yeni koşuda uygulanır.";
            string source = DevSession.DiceOverride != null ? "panelden" : "kayıttaki zarlar";
            return $"ZARLAR · {source} · elde/havada {player.Dice.Life}";
        }

        private static bool ChangeDiceCount(PlayerRoot player, int delta)
        {
            List<int> faces = DisplayFaces(player);
            if (delta > 0 && faces.Count < DiceHand.AbsoluteMaxDice) faces.Add(AddedDieFaces);
            // Son satırdaki zar çıkarılır, en az bir zar kalır
            else if (delta < 0 && faces.Count > 1) faces.RemoveAt(faces.Count - 1);
            else return false;
            Apply(player, faces);
            return true;
        }

        private static void ChangeFace(PlayerRoot player, int slot, int delta)
        {
            List<int> faces = DisplayFaces(player);
            if (slot < 0 || slot >= faces.Count) return;
            faces[slot] = Step(faces[slot], delta);
            Apply(player, faces);
        }

        /// <summary>Paneldeki sırayı saklar, oyuncunun zarlarını kurar (HUD Changed olayıyla hemen güncellenir).</summary>
        private static void Apply(PlayerRoot player, List<int> faces)
        {
            if (player == null || player.Dice == null || !player.Dice.IsAlive) return;
            DevSession.DiceOverride = new List<int>(faces);
            player.Dice.DevSetFaces(faces);
        }

        /// <summary>Yerdeki çatlak zarlar silinir, eksik bütün zarlar ele geri gelir.</summary>
        private static void HealFull(PlayerRoot player)
        {
            if (player == null || player.Dice == null || !player.Dice.IsAlive) return;
            player.Dice.ClearCracked(false);
            while (player.Dice.AddDie()) { }
        }

        /// <summary>Panelden ayarlanan zar listesini bırakır, zarları kayıttaki (Loadout) listeye göre yeniden kurar.</summary>
        private static void RevertDice(PlayerRoot player)
        {
            DevSession.DiceOverride = null;
            if (player != null && player.Dice != null && player.Dice.IsAlive) player.Dice.BuildFromLoadout();
        }
    }
}
#endif
