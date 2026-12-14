using BrokenDice.Player;
using BrokenDice.UI;
using TMPro;
using UnityEngine;

namespace BrokenDice.Rooms
{
    /// <summary>
    /// Zindandaki kilitli güvenli odada bekleyen NPC (1-3 Eğitmen, 1-5 Tüccar).
    /// Oyuncu yaklaşıp etkileşim tuşuna (E / kolda X) basınca diyalog açılır; diyalog bitince
    /// DungeonRun NPC'yi "bulundu" olarak kaydeder ve kapıları açar. Görsel şimdilik gri kutu.
    /// </summary>
    public class RescueNpc : MonoBehaviour
    {
        [SerializeField, Tooltip("Etkileşim mesafesi (yatay).")] private float radius = 2.8f;
        [SerializeField, Tooltip("Oyuncuya dönme hızı.")] private float turnSpeed = 6f;

        private NpcRescue data;
        private DungeonRun run;
        private TextMeshPro promptLabel;
        private bool talking;
        private bool done;

        /// <summary>DungeonRun NPC'yi oluşturunca çağırır.</summary>
        public void Setup(NpcRescue rescue, DungeonRun owner)
        {
            data = rescue;
            run = owner;
            BuildVisual();
        }

        private void BuildVisual()
        {
            if (data.visualPrefab != null)
            {
                Instantiate(data.visualPrefab, transform);
            }
            else
            {
                GameObject body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                body.name = "Body";
                body.transform.SetParent(transform, false);
                body.transform.localPosition = new Vector3(0f, 1f, 0f);
                if (data.bodyMaterial != null) body.GetComponent<Renderer>().sharedMaterial = data.bodyMaterial;

                GameObject face = GameObject.CreatePrimitive(PrimitiveType.Cube);
                face.name = "FacingIndicator";
                Destroy(face.GetComponent<Collider>());
                face.transform.SetParent(transform, false);
                face.transform.localPosition = new Vector3(0f, 1.5f, 0.45f);
                face.transform.localScale = new Vector3(0.3f, 0.15f, 0.2f);
            }

            // Ad ve ipucu: başın üstünde kameraya bakan yazı
            GameObject label = new GameObject("Label");
            label.transform.SetParent(transform, false);
            label.transform.localPosition = new Vector3(0f, 2.7f, 0f);
            promptLabel = label.AddComponent<TextMeshPro>();
            promptLabel.fontSize = 4f;
            promptLabel.alignment = TextAlignmentOptions.Center;
            promptLabel.textWrappingMode = TextWrappingModes.NoWrap;
            promptLabel.rectTransform.sizeDelta = new Vector2(8f, 2f);
            promptLabel.color = new Color(0.96f, 0.9f, 0.74f);
            label.AddComponent<BrokenDice.Sanctuary.Billboard>();
        }

        private void Update()
        {
            PlayerRoot player = PlayerRoot.Instance;
            if (data == null || player == null) return;

            Vector3 to = player.transform.position - transform.position;
            to.y = 0f;
            bool near = !done && !talking && to.magnitude <= radius;

            if (to.sqrMagnitude > 0.01f && to.sqrMagnitude < 100f)
                transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(to), 1f - Mathf.Exp(-turnSpeed * Time.deltaTime));

            if (promptLabel != null)
            {
                string key = UIInput.UsingGamepad ? "X" : BrokenDice.Core.KeyBindings.DisplayName(BrokenDice.Core.BindAction.Etkilesim);
                promptLabel.text = near ? $"{data.displayName}\n<size=60%><color=#f2c24f>[{key}]</color> Konuş</size>" : data.displayName;
            }

            if (near && player.Input.InteractPressed) Talk(player);
        }

        private void Talk(PlayerRoot player)
        {
            talking = true;
            player.Input.Locked = true;
            string[] lines = data.dialogue != null ? data.dialogue.lines : null;
            string speaker = data.dialogue != null && !string.IsNullOrEmpty(data.dialogue.speakerName) ? data.dialogue.speakerName : data.displayName;
            DialogueBox.Show(speaker, lines, () =>
            {
                talking = false;
                done = true;
                if (PlayerRoot.Instance != null) PlayerRoot.Instance.Input.Locked = false;
                if (run != null) run.CompleteRescue();
            });
        }
    }
}
