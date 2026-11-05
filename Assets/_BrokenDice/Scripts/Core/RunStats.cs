using System;
using System.Globalization;
using System.IO;
using UnityEngine;

namespace BrokenDice.Core
{
    /// <summary>
    /// Koşu istatistikleri (ekonomi dengesi için ölçüm). Bir bölüm başlayınca sayar, bitince ya da ölünce:
    /// - ölüm ve bitiş ekranında özet gösterilir ("+183 Kırıntı · 41 düşman · 6 oda · 4:12"),
    /// - Application.persistentDataPath/economy_log.csv dosyasına bir satır eklenir.
    /// Birkaç koşudan sonra bu dosyaya bakıp Sığınak fiyatları gerçek kazanca göre ayarlanır.
    /// </summary>
    public static class RunStats
    {
        private const string FileName = "economy_log.csv";

        public static bool Active { get; private set; }
        public static int DungeonNumber { get; private set; }
        public static string DungeonName { get; private set; } = "";
        public static int CurrencyEarned { get; private set; }
        public static int EnemiesKilled { get; private set; }
        public static int RoomsCleared { get; private set; }
        public static int DiceLost { get; private set; }
        public static float StartTime { get; private set; }

        public static string FilePath => Path.Combine(Application.persistentDataPath, FileName);
        public static float Elapsed => Active ? Time.time - StartTime : lastElapsed;
        private static float lastElapsed;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Init()
        {
            Active = false;
            Currency.Changed -= OnCurrencyChanged;
            Currency.Changed += OnCurrencyChanged;
        }

        public static void StartRun(int dungeonNumber, string dungeonName)
        {
            Active = true;
            DungeonNumber = dungeonNumber;
            DungeonName = dungeonName ?? "";
            CurrencyEarned = 0;
            EnemiesKilled = 0;
            RoomsCleared = 0;
            DiceLost = 0;
            StartTime = Time.time;
        }

        public static void EnemyKilled() { if (Active) EnemiesKilled++; }
        public static void RoomCleared() { if (Active) RoomsCleared++; }
        public static void DieLost() { if (Active) DiceLost++; }

        private static void OnCurrencyChanged(int total, int delta)
        {
            if (Active && delta > 0) CurrencyEarned += delta;
        }

        /// <summary>Koşuyu bitirir ve günlüğe yazar. result: Tamamlandı / Öldü / Bırakıldı.</summary>
        public static void EndRun(string result)
        {
            if (!Active) return;
            lastElapsed = Time.time - StartTime;
            Active = false;
            Append(result);
        }

        /// <summary>
        /// Ekranda gösterilen tek satırlık özet. includeCurrency: false ise Kırıntı yazılmaz
        /// (ölüm ekranı Kırıntı'yı ayrı satırda gösterir).
        /// </summary>
        public static string Summary(bool includeCurrency = true)
        {
            TimeSpan t = TimeSpan.FromSeconds(Elapsed);
            string rest = $"{EnemiesKilled} düşman  ·  {RoomsCleared} oda  ·  {(int)t.TotalMinutes}:{t.Seconds:00}";
            return includeCurrency ? $"+{CurrencyEarned} Kırıntı  ·  {rest}" : rest;
        }

        private static void Append(string result)
        {
            try
            {
                bool header = !File.Exists(FilePath);
                using (StreamWriter w = new StreamWriter(FilePath, true))
                {
                    if (header)
                    {
                        w.WriteLine("tarih;bolum_no;bolum;sonuc;oda;dusman;kirinti;kayip_zar;sure_sn;kirinti_dakika;toplam_kirinti;guc;ceviklik;zeka;dayaniklilik;zarlar;esya_sayisi");
                    }
                    float minutes = Mathf.Max(0.1f, lastElapsed / 60f);
                    string dice = string.Join("/", Loadout.DieFaces);
                    w.WriteLine(string.Join(";",
                        DateTime.Now.ToString("yyyy-MM-dd HH:mm"),
                        DungeonNumber.ToString(CultureInfo.InvariantCulture),
                        DungeonName.Replace(";", ","),
                        result,
                        RoomsCleared, EnemiesKilled, CurrencyEarned, DiceLost,
                        Mathf.RoundToInt(lastElapsed),
                        (CurrencyEarned / minutes).ToString("0.0", CultureInfo.InvariantCulture),
                        Currency.Amount,
                        PlayerStats.Strength, PlayerStats.Agility, PlayerStats.Intellect, PlayerStats.Vitality,
                        "d" + dice.Replace("/", "/d"),
                        Loadout.OwnedRelics.Count));
                }
                Debug.Log($"[Broken Dice] Koşu bitti ({result}): {Summary()}  →  {FilePath}");
            }
            catch (Exception e)
            {
                Debug.LogWarning("[Broken Dice] Ekonomi günlüğü yazılamadı: " + e.Message);
            }
        }
    }
}
