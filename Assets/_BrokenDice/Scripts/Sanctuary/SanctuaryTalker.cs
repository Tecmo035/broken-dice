using System;
using System.Collections.Generic;
using BrokenDice.Core;
using BrokenDice.Player;
using BrokenDice.UI;
using UnityEngine;

namespace BrokenDice.Sanctuary
{
    /// <summary>
    /// Sığınak'ta sadece konuşan karakter (Fısıltı Ruhu, Maskeli Yabancı). Ekran açmaz, diyalog kutusunu kullanır.
    /// Söyledikleri açılan en ileri bölüme göre değişir: aşamanın uzun konuşması oturumda bir kez,
    /// sonraki konuşmalarda rastgele kısa bir söz söylenir.
    /// Konuşma sürerken oyuncu girdisi kilitlenir.
    /// </summary>
    public class SanctuaryTalker : SanctuaryInteractable
    {
        [Serializable]
        public class Stage
        {
            [Tooltip("Bu aşama hangi bölüm açılınca başlar (1 = oyunun başı).")] public int fromDungeon = 1;
            [TextArea(2, 4)] public string[] lines;
        }

        [SerializeField, Tooltip("Diyalog kutusundaki konuşan adı.")] private string speakerName = "KARAKTER";
        [SerializeField, Tooltip("Bölüme göre konuşmalar (küçükten büyüğe).")] private Stage[] stages = new Stage[0];
        [SerializeField, Tooltip("Aşamanın konuşması dinlendikten sonra rastgele söylenen kısa sözler.")]
        [TextArea(1, 3)] private string[] idleLines = new string[0];
        [SerializeField, Tooltip("Oyuncu yaklaşınca ona dönsün mü?")] private bool facePlayer = true;

        // Bu oturumda dinlenmiş aşamalar (karakter adı + aşama sırası)
        private static readonly HashSet<string> heard = new HashSet<string>();
        private bool talking;
        private int lastIdle = -1;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => heard.Clear();

        private void Update()
        {
            PlayerRoot player = PlayerRoot.Instance;
            if (!facePlayer || player == null) return;
            Vector3 to = player.transform.position - transform.position;
            to.y = 0f;
            if (to.sqrMagnitude > 0.01f && to.sqrMagnitude < 64f)
                transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(to), 1f - Mathf.Exp(-6f * Time.deltaTime));
        }

        public override void Interact(SanctuaryHub hub)
        {
            if (talking || DialogueBox.IsOpen) return;
            PlayerRoot player = PlayerRoot.Instance;
            string[] lines = PickLines();
            if (lines == null || lines.Length == 0) return;

            talking = true;
            if (player != null) player.Input.Locked = true;
            DialogueBox.Show(speakerName, lines, () =>
            {
                talking = false;
                if (PlayerRoot.Instance != null) PlayerRoot.Instance.Input.Locked = false;
            });
        }

        /// <summary>Açılan bölüme uyan aşama; dinlenmişse rastgele kısa söz.</summary>
        private string[] PickLines()
        {
            int unlocked = GameProgress.HighestUnlockedDungeon;
            int stageIndex = -1;
            for (int i = 0; i < stages.Length; i++)
                if (stages[i] != null && stages[i].fromDungeon <= unlocked) stageIndex = i;

            if (stageIndex >= 0)
            {
                string key = speakerName + "#" + stageIndex;
                if (!heard.Contains(key) || idleLines.Length == 0)
                {
                    heard.Add(key);
                    return stages[stageIndex].lines;
                }
            }
            if (idleLines.Length == 0) return null;

            // Aynı söz arka arkaya gelmesin
            int pick = UnityEngine.Random.Range(0, idleLines.Length);
            if (idleLines.Length > 1 && pick == lastIdle) pick = (pick + 1) % idleLines.Length;
            lastIdle = pick;
            return new[] { idleLines[pick] };
        }
    }
}
