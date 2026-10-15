using System.Collections;
using BrokenDice.Core;
using BrokenDice.Dungeons;
using BrokenDice.UI;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace BrokenDice.Sanctuary
{
    /// <summary>
    /// Sığınak'tan zindana geçiş kapısı. Şimdilik açık olan en yüksek bölüme götürür
    /// (yıldız haritasından bölüm seçme ileride gelecek).
    /// </summary>
    public class DungeonPortal : SanctuaryInteractable
    {
        [SerializeField, Tooltip("Zindan sahnesinin adı (Build Settings'te olmalı).")] private string dungeonScene = "TestDungeon";
        [SerializeField] private float fadeTime = 0.5f;

        private bool entering;
        private DungeonDefinition cached;
        private int cachedNumber = -1;

        /// <summary>Açık olan en yüksek bölüm (üretilen veri numara değişene kadar saklanır).</summary>
        private DungeonDefinition NextDungeon
        {
            get
            {
                int number = GameProgress.HighestUnlockedDungeon;
                if (cached == null || cachedNumber != number)
                {
                    cached = WorldGenerator.CreateDungeon(number);
                    cachedNumber = number;
                }
                return cached;
            }
        }

        public override string Prompt
        {
            get
            {
                DungeonDefinition next = NextDungeon;
                return next != null ? $"{actionVerb} · {next.displayName}" : base.Prompt;
            }
        }

        /// <summary>Kapıyla etkileşim: yıldız haritası açılır, bölüm oradan seçilir.</summary>
        public override void Interact(SanctuaryHub hub)
        {
            if (entering) return;
            if (hub != null) hub.OpenDungeonSelect(this);
            else EnterDungeon(GameProgress.HighestUnlockedDungeon);
        }

        /// <summary>Verilen numaralı bölüme girer (açık olmalı).</summary>
        public void EnterDungeon(int number)
        {
            if (entering) return;
            number = Mathf.Clamp(number, 1, GameProgress.HighestUnlockedDungeon);
            DungeonDefinition next = number == GameProgress.HighestUnlockedDungeon ? NextDungeon : WorldGenerator.CreateDungeon(number);
            if (next == null)
            {
                Debug.LogError("[Broken Dice] DungeonPortal: Zindan üretilemedi. Resources/Dungeons/WorldCatalog dosyasını kontrol et.", this);
                return;
            }
            if (!Application.CanStreamedLevelBeLoaded(dungeonScene))
            {
                Debug.LogError($"[Broken Dice] DungeonPortal: '{dungeonScene}' sahnesi Build Settings'te yok. Önce Test Zindanı Oluştur menüsünü çalıştır.", this);
                return;
            }
            StartCoroutine(Enter(next));
        }

        private IEnumerator Enter(DungeonDefinition dungeon)
        {
            entering = true;
            if (BrokenDice.Player.PlayerRoot.Instance != null) BrokenDice.Player.PlayerRoot.Instance.Input.Locked = true;
            DungeonSession.Selected = dungeon;
            SaveSystem.Save();
            yield return ScreenFader.FadeOut(fadeTime);
            GamePause.Clear();
            SceneManager.LoadScene(dungeonScene);
        }
    }
}
