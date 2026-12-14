using BrokenDice.Player;
using BrokenDice.UI;
using UnityEngine;

namespace BrokenDice.Sanctuary
{
    /// <summary>
    /// Kor (tilki): Sığınak'ta dolaşan, sevilebilen hayvan. Oynanışa etkisi yoktur.
    /// Evinin (başlangıç noktası) çevresinde rastgele noktalara yürür, oyuncu yaklaşınca yanına gelir.
    /// Etkileşimde sevilir: zıplar, kalp yazısı ve halka çıkar, kısa bir ses çalar.
    /// Engeller (duvar, kaide) önceden yoklanır; tilkinin kendi collider'ı yoktur, oyuncuyu itmez.
    /// Model gelince "Gorunus" altındaki yer tutucu parçalar değiştirilir.
    /// </summary>
    public class FoxCompanion : SanctuaryInteractable
    {
        [Header("Dolaşma")]
        [SerializeField, Tooltip("Evin çevresinde dolaşılan yarıçap.")] private float wanderRadius = 7f;
        [SerializeField, Tooltip("Yürüme hızı.")] private float walkSpeed = 1.6f;
        [SerializeField, Tooltip("Oyuncuya koşma hızı.")] private float runSpeed = 3.6f;
        [SerializeField, Tooltip("Hedefe varınca bekleme süresi (en az, en çok).")] private Vector2 idleTime = new Vector2(1.5f, 4f);
        [SerializeField, Tooltip("Engel yoklama yarıçapı ve yüksekliği.")] private float probeRadius = 0.35f;
        [SerializeField] private float probeHeight = 0.4f;

        [Header("Oyuncu")]
        [SerializeField, Tooltip("Oyuncu bu mesafeye girince yanına gelir.")] private float noticeRange = 5f;
        [SerializeField, Tooltip("Oyuncunun yanında durduğu mesafe.")] private float stayDistance = 1.4f;

        [Header("Sevme")]
        [SerializeField, Tooltip("Sevilince zıplama yüksekliği.")] private float hopHeight = 0.45f;
        [SerializeField] private float hopDuration = 0.35f;
        [SerializeField, Tooltip("İki sevme arası en az süre.")] private float petCooldown = 0.6f;
        [SerializeField] private Color heartColor = new Color(1f, 0.45f, 0.5f, 1f);
        [SerializeField, Tooltip("Sevilince rastgele biri çıkar.")]
        private string[] petTexts = { "<3", "Mırr", "Kor mutlu!", "Kuyruk sallıyor" };

        [Header("Görünüş")]
        [SerializeField, Tooltip("Zıplayan/sallanan görünüş (yer tutucu ya da model).")] private Transform visual;
        [SerializeField, Tooltip("Kuyruk (sallanır).")] private Transform tail;

        private Vector3 home;
        private Vector3 target;
        private float idleLeft;
        private float hopTime = -1f;
        private float lastPet = -10f;
        private float tailPhase;

        private void Start()
        {
            home = transform.position;
            target = home;
            idleLeft = Random.Range(idleTime.x, idleTime.y);
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            Vector3 pos = transform.position;
            bool moving = false;

            PlayerRoot player = PlayerRoot.Instance;
            bool followPlayer = false;
            Vector3 playerPos = Vector3.zero;
            if (player != null && !player.Input.Locked)
            {
                playerPos = player.transform.position;
                playerPos.y = pos.y;
                followPlayer = Vector3.Distance(pos, playerPos) < noticeRange && Vector3.Distance(playerPos, home) < wanderRadius + noticeRange;
            }

            if (followPlayer)
            {
                // Oyuncunun yanına gel, yanında dur ve ona bak
                Vector3 to = playerPos - pos;
                float d = to.magnitude;
                if (d > stayDistance + 0.2f) moving = Step(pos, pos + to.normalized * (d - stayDistance), runSpeed * dt);
                else Face(to);
                idleLeft = 0.5f;
            }
            else if (idleLeft > 0f)
            {
                idleLeft -= dt;
                if (idleLeft <= 0f) target = PickTarget(pos);
            }
            else
            {
                Vector3 to = target - pos;
                to.y = 0f;
                if (to.magnitude < 0.15f || !Step(pos, target, walkSpeed * dt))
                    idleLeft = Random.Range(idleTime.x, idleTime.y);
                else
                    moving = true;
            }

            Animate(moving, dt);
        }

        /// <summary>Hedefe doğru bir adım atar; önü kapalıysa durur. Hareket ettiyse true.</summary>
        private bool Step(Vector3 pos, Vector3 goal, float distance)
        {
            Vector3 to = goal - pos;
            to.y = 0f;
            if (to.sqrMagnitude < 0.0001f) return false;
            Vector3 dir = to.normalized;
            float step = Mathf.Min(distance, to.magnitude);
            if (Blocked(pos, dir, step + probeRadius)) return false;
            transform.position = pos + dir * step;
            Face(dir);
            return true;
        }

        private void Face(Vector3 dir)
        {
            dir.y = 0f;
            if (dir.sqrMagnitude < 0.0001f) return;
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(dir), 1f - Mathf.Exp(-8f * Time.deltaTime));
        }

        private bool Blocked(Vector3 pos, Vector3 dir, float distance)
        {
            Vector3 origin = pos + Vector3.up * probeHeight;
            // Oyuncu ve tetikleyiciler engel sayılmaz
            RaycastHit[] hits = Physics.SphereCastAll(origin, probeRadius, dir, distance, ~0, QueryTriggerInteraction.Ignore);
            foreach (RaycastHit h in hits)
            {
                if (PlayerRoot.Instance != null && h.collider.transform.IsChildOf(PlayerRoot.Instance.transform)) continue;
                return true;
            }
            return false;
        }

        /// <summary>Evin çevresinde, yolu açık rastgele bir nokta (bulamazsa eve döner).</summary>
        private Vector3 PickTarget(Vector3 pos)
        {
            for (int i = 0; i < 8; i++)
            {
                Vector2 r = Random.insideUnitCircle * wanderRadius;
                Vector3 candidate = new Vector3(home.x + r.x, pos.y, home.z + r.y);
                Vector3 to = candidate - pos;
                if (to.magnitude < 1f) continue;
                if (!Blocked(pos, to.normalized, to.magnitude)) return candidate;
            }
            return home;
        }

        private void Animate(bool moving, float dt)
        {
            // Kuyruk: yürürken hızlı, dururken yavaş sallanır
            tailPhase += dt * (moving ? 14f : 4f);
            if (tail != null) tail.localRotation = Quaternion.Euler(-20f, Mathf.Sin(tailPhase) * (moving ? 25f : 12f), 0f);

            if (visual == null) return;
            float y = moving ? Mathf.Abs(Mathf.Sin(tailPhase * 0.5f)) * 0.06f : 0f;
            if (hopTime >= 0f)
            {
                hopTime += dt;
                float t = hopTime / hopDuration;
                if (t >= 1f) hopTime = -1f;
                else y += Mathf.Sin(t * Mathf.PI) * hopHeight;
            }
            visual.localPosition = new Vector3(0f, y, 0f);
        }

        public override void Interact(SanctuaryHub hub)
        {
            if (Time.time - lastPet < petCooldown) return;
            lastPet = Time.time;
            hopTime = 0f;
            idleLeft = Mathf.Max(idleLeft, 1.5f);

            Vector3 head = transform.position + Vector3.up * 1.2f;
            string text = petTexts != null && petTexts.Length > 0 ? petTexts[Random.Range(0, petTexts.Length)] : "<3";
            DamageNumbers.Show(head, $"<color=#{ColorUtility.ToHtmlStringRGB(heartColor)}>{text}</color>", UITextKey.EliteLabel, 1.1f, 50f);
            BrokenDice.Combat.RingPulse.Spawn(transform.position + Vector3.up * 0.05f, 1.2f, heartColor, 0.4f, 0.12f);
            BrokenDice.Core.Haptics.Play(0.15f, 0.25f, 0.12f);
            BrokenDice.Audio.SoundManager.Play(BrokenDice.Audio.SoundId.KorSevme, transform.position);
        }
    }
}
