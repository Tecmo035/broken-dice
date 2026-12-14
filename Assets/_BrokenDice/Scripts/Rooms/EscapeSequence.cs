using System;
using System.Collections;
using System.Collections.Generic;
using BrokenDice.CameraSystem;
using BrokenDice.Combat;
using BrokenDice.Enemies;
using BrokenDice.Player;
using BrokenDice.UI;
using UnityEngine;
using Random = UnityEngine.Random;

namespace BrokenDice.Rooms
{
    /// <summary>
    /// 1-9 kaçış sekansı: Peygamber geri çekildikten sonra Zar Ustası'nın açtığı koridordan koşarak kaçış.
    /// - Koridor çalışma anında gri kutu olarak kurulur (uzun, düz, 3 şerit; kamera yönünde uzanır, böylece izometrik
    ///   kamera oyuncuyu arkadan-yukarıdan görür).
    /// - Karakter otomatik ileri koşar; A/D ya da sol çubuk şerit değiştirir, dash tuşu zıplatır.
    /// - Engeller: alçak bariyer (zıplayarak geçilir), şerit duvarı (şerit değiştirilir).
    ///   Peygamber önden uçar ve şeritlere uyarılı saldırı atar: düşen zar ve şerit taraması.
    /// - Vurulursa normal kural (zar çatlar); çatlak zar varsayılan olarak hemen geri gelir. Son zar giderse ölüm.
    /// - Sonda Zar Ustası yakalanırken 3. zarı oyuncuya fırlatır; ardından onFinished çağrılır.
    /// Normal hareket sistemine dokunmaz: sekans süresince PlayerMotor dondurulur, atış ve nişan kapatılır, bitince geri açılır.
    /// </summary>
    public class EscapeSequence : MonoBehaviour
    {
        [Header("Koridor")]
        [SerializeField, Tooltip("Koşulacak mesafe (birim).")] private float length = 280f;
        [SerializeField, Tooltip("Koşu hızı (birim/sn). Süre = uzunluk / hız.")] private float runSpeed = 8f;
        [SerializeField, Tooltip("Sona doğru hızın çarpanı (koşu hızlanır).")] private float endSpeedMultiplier = 1.25f;
        [SerializeField] private int lanes = 3;
        [SerializeField] private float laneWidth = 2.6f;
        [SerializeField, Tooltip("Şerit değiştirme hızı (birim/sn).")] private float laneChangeSpeed = 16f;
        [SerializeField, Tooltip("Koridorun dünyada kurulacağı yer (odalardan uzak).")] private Vector3 corridorOrigin = new Vector3(600f, 0f, 600f);

        [Header("Zıplama (dash tuşu)")]
        [SerializeField] private float jumpDuration = 0.6f;
        [SerializeField] private float jumpHeight = 1.6f;

        [Header("Engeller")]
        [SerializeField, Tooltip("İlk engelin başlangıçtan uzaklığı.")] private float firstObstacle = 24f;
        [SerializeField, Tooltip("İki engel arası mesafe.")] private float obstacleSpacing = 11f;
        [SerializeField, Range(0f, 1f), Tooltip("Engelin alçak bariyer olma olasılığı (kalanı şerit duvarı).")] private float lowBarrierChance = 0.4f;
        [SerializeField, Range(0f, 1f), Tooltip("Bir aralığın boş kalma olasılığı.")] private float emptyChance = 0.15f;

        [Header("Peygamber saldırıları")]
        [SerializeField, Tooltip("Saldırılar arası süre (başta).")] private float attackInterval = 2.4f;
        [SerializeField, Tooltip("Saldırılar arası süre (sonda).")] private float attackIntervalEnd = 1.3f;
        [SerializeField] private float fallingDieWindup = 1.1f;
        [SerializeField] private float sweepWindup = 0.9f;
        [SerializeField] private float sweepLength = 14f;

        [Header("Hasar")]
        [SerializeField, Tooltip("Açık: vurulunca çatlayan zar hemen geri gelir (affedici). Kapalı: çatlak zar kaybolur.")] private bool crackedDiceReturn = true;
        [SerializeField, Tooltip("Engele çarpınca geri itilme mesafesi (birim).")] private float hitKnockback = 1.2f;
        [SerializeField, Range(0f, 1f), Tooltip("Çarpınca koşu hızının düştüğü oran (0,4 = hızın %40'ı).")] private float hitSlowdown = 0.4f;
        [SerializeField, Tooltip("Yavaşlamanın normale dönme süresi (sn).")] private float hitSlowDuration = 0.6f;

        private struct Obstacle
        {
            public float z;
            public bool low;        // alçak bariyer (bütün şeritler)
            public bool[] blocked;  // şerit duvarı: kapalı şeritler
            public bool resolved;
        }

        private readonly List<Obstacle> obstacles = new List<Obstacle>();
        private readonly List<GameObject> spawned = new List<GameObject>();
        private Transform root;
        private Transform prophet;
        private Transform diceMaster;
        private PlayerRoot player;
        private CharacterController controller;
        private PlayerDiceAttack attack;
        private PlayerAim aim;
        private float z;
        private float x;
        private int lane;
        private int lastInputSign;
        private float jumpTimer;
        private float slowTimer;
        private float attackTimer;
        private bool running;
        private Action finished;
        private Vector3 startPosition;
        private Material obstacleMat, wallMat, floorMat, robeMat, goldMat, masterMat;

        /// <summary>Şu an bir kaçış sekansı oynuyor mu?</summary>
        public static bool IsRunning { get; private set; }

        /// <summary>Kaçış sekansını başlatır. Bitince (oyuncu yaşıyorsa) onFinished çağrılır.</summary>
        public static EscapeSequence Play(PlayerRoot player, Action onFinished)
        {
            if (player == null || IsRunning) return null;
            EscapeSequence seq = new GameObject("[KacisSekansi]").AddComponent<EscapeSequence>();
            seq.Begin(player, onFinished);
            return seq;
        }

        private void Begin(PlayerRoot p, Action onFinished)
        {
            player = p;
            finished = onFinished;
            startPosition = p.transform.position;
            IsRunning = true;
            controller = player.GetComponent<CharacterController>();
            attack = player.GetComponent<PlayerDiceAttack>();
            aim = player.Aim;
            StartCoroutine(Flow());
        }

        // ---------------------------------------------------------------- Akış

        private IEnumerator Flow()
        {
            yield return ScreenFader.FadeOut(0.4f);
            BuildCorridor();
            TakeControl(true);
            lane = lanes / 2;
            x = LaneX(lane);
            z = 0f;
            PlacePlayer();
            if (IsometricCameraRig.Main != null) IsometricCameraRig.Main.SnapToTarget();
            yield return ScreenFader.FadeIn(0.4f);

            DamageNumbers.Show(player.transform.position + Vector3.up * 3f, "KAÇ!", UITextKey.Title, 1f, 40f);
            yield return new WaitForSeconds(0.6f);

            running = true;
            attackTimer = attackInterval;
            while (running)
            {
                if (player == null || !player.Dice.IsAlive)
                {
                    // Ölüm: ölüm ekranı devralır; kontroller geri verilir ki ekran normal çalışsın
                    Cleanup(false);
                    yield break;
                }
                Tick(Time.deltaTime);
                yield return null;
            }

            yield return Ending();
            Cleanup(true);
        }

        private void Tick(float dt)
        {
            PlayerInputReader input = player.Input;
            float progress = Mathf.Clamp01(z / length);
            float speed = runSpeed * Mathf.Lerp(1f, endSpeedMultiplier, progress);

            // Çarpma sonrası yavaşlama: hız kısa sürede normale döner
            if (slowTimer > 0f)
            {
                slowTimer -= dt;
                speed *= Mathf.Lerp(1f, hitSlowdown, Mathf.Clamp01(slowTimer / hitSlowDuration));
            }

            // Şerit değiştirme: yatay girdinin her yeni itişi bir şerit
            float h = input.Locked ? 0f : input.Move.x;
            int sign = h > 0.5f ? 1 : h < -0.5f ? -1 : 0;
            if (sign != 0 && sign != lastInputSign) lane = Mathf.Clamp(lane + sign, 0, lanes - 1);
            lastInputSign = sign;
            x = Mathf.MoveTowards(x, LaneX(lane), laneChangeSpeed * dt);

            // Zıplama
            if (jumpTimer > 0f) jumpTimer -= dt;
            else if (!input.Locked && input.DashPressed)
            {
                jumpTimer = jumpDuration;
                BrokenDice.Core.Haptics.Dash();
            }

            float previousZ = z;
            z += speed * dt;
            CheckObstacles(previousZ, z);
            PlacePlayer();

            // Peygamber önden uçar ve saldırır
            if (prophet != null)
            {
                prophet.position = World(0f, 3.2f + Mathf.Sin(Time.time * 2f) * 0.3f, z + 17f);
                prophet.rotation = Quaternion.LookRotation(-root.forward);
            }
            attackTimer -= dt;
            if (attackTimer <= 0f && z < length - 25f)
            {
                attackTimer = Mathf.Lerp(attackInterval, attackIntervalEnd, progress);
                if (Random.value < 0.55f) StartCoroutine(FallingDie(speed));
                else StartCoroutine(LaneSweep());
            }

            if (z >= length) running = false;
        }

        private void PlacePlayer()
        {
            float y = 0f;
            if (jumpTimer > 0f) y = Mathf.Sin((1f - jumpTimer / jumpDuration) * Mathf.PI) * jumpHeight;
            player.transform.SetPositionAndRotation(World(x, y, z), root.rotation);
        }

        private int CurrentLane => Mathf.Clamp(Mathf.RoundToInt(x / laneWidth + (lanes - 1) * 0.5f), 0, lanes - 1);

        private void CheckObstacles(float fromZ, float toZ)
        {
            for (int i = 0; i < obstacles.Count; i++)
            {
                Obstacle o = obstacles[i];
                if (o.resolved || o.z > toZ) continue;
                if (o.z < fromZ - 0.01f) { o.resolved = true; obstacles[i] = o; continue; }
                o.resolved = true;
                obstacles[i] = o;
                if (o.low && jumpTimer <= 0f) Hit("ÇARPTIN", true);
                else if (!o.low && o.blocked[CurrentLane]) Hit("DUVAR", true);
            }
        }

        /// <summary>
        /// Çarpma: geri bildirim (yazı, sarsıntı, titreşim, engelde geri itilme ve yavaşlama) dokunulmazken de verilir
        /// (ölümsüz mod, vuruş sonrası kısa dokunulmazlık); hasar sadece dokunulmaz değilken uygulanır.
        /// </summary>
        private void Hit(string label, bool solidObstacle = false)
        {
            if (player == null || !player.Dice.IsAlive) return;

            bool damaged = player.Dice.TakeDamage(new DamageInfo(1, player.transform.position + Vector3.up, gameObject));
            DamageNumbers.Show(player.transform.position + Vector3.up * 2.6f, label, UITextKey.Hint, 1.1f, 40f);
            if (IsometricCameraRig.Main != null) IsometricCameraRig.Main.Shake(damaged ? 0.35f : 0.2f, 0.2f);
            BrokenDice.Core.Haptics.Play(0.5f, 0.8f, 0.15f);

            // Katı engele çarpınca oyuncu geri sekip yavaşlar (engelin içinden aynı hızla geçmesin)
            if (solidObstacle)
            {
                z = Mathf.Max(0f, z - hitKnockback);
                slowTimer = hitSlowDuration;
                jumpTimer = 0f;
                PlacePlayer();
            }

            // Koşarken çatlak zarı almak için durulamaz: geri gelir ya da kaybolur
            if (damaged && player.Dice.IsAlive) StartCoroutine(ResolveCracked());
        }

        private IEnumerator ResolveCracked()
        {
            yield return null; // çatlak zar bu karede yere düşer
            if (player != null && player.Dice.IsAlive) player.Dice.ClearCracked(crackedDiceReturn);
        }

        // ---------------------------------------------------------------- Peygamber saldırıları

        /// <summary>Düşen zar: oyuncunun varacağı yere, rastgele bir şeride uyarılı çember; zar düşer.</summary>
        private IEnumerator FallingDie(float speed)
        {
            int targetLane = Random.value < 0.6f ? lane : Random.Range(0, lanes);
            float targetZ = z + speed * fallingDieWindup;
            Vector3 center = World(LaneX(targetLane), 0f, targetZ);
            float radius = laneWidth * 0.48f;
            Telegraph circle = Telegraph.Circle(center, radius, fallingDieWindup);

            GameObject die = Primitive(PrimitiveType.Cube, "DusenZar", center + Vector3.up * 10f, Vector3.one * 0.9f, goldMat, null);
            float t = 0f;
            while (t < fallingDieWindup && IsRunning)
            {
                float p = t / fallingDieWindup;
                die.transform.position = center + Vector3.up * (0.45f + 10f * (1f - p * p));
                die.transform.Rotate(new Vector3(1f, 0.6f, 0.2f), 500f * Time.deltaTime, Space.Self);
                t += Time.deltaTime;
                yield return null;
            }
            if (circle != null) circle.Finish();
            if (!IsRunning) { Destroy(die); yield break; }
            die.transform.SetPositionAndRotation(center + Vector3.up * 0.45f, root.rotation);
            RingPulse.Spawn(center, radius, new Color(1f, 0.78f, 0.25f, 0.9f), 0.3f, 0.15f);
            if (IsometricCameraRig.Main != null) IsometricCameraRig.Main.Shake(0.15f, 0.12f);
            Vector3 pp = player.transform.position;
            if (jumpTimer <= 0f && Vector2.Distance(new Vector2(pp.x, pp.z), new Vector2(center.x, center.z)) <= radius + 0.25f) Hit("6!");
            Destroy(die, 0.6f);
        }

        /// <summary>Şerit taraması: bir şeridin önündeki parçası uyarılır, sonra altın ışınla taranır.</summary>
        private IEnumerator LaneSweep()
        {
            int targetLane = Random.value < 0.7f ? lane : Random.Range(0, lanes);
            float startZ = z + 3f;
            Vector3 origin = World(LaneX(targetLane), 0f, startZ);
            Telegraph line = Telegraph.Line(origin, root.forward, sweepLength, laneWidth * 0.85f, sweepWindup);
            float t = 0f;
            while (t < sweepWindup && IsRunning)
            {
                t += Time.deltaTime;
                yield return null;
            }
            if (line != null) line.Finish();
            if (!IsRunning) yield break;

            for (int i = 0; i < 5; i++)
                RingPulse.Spawn(World(LaneX(targetLane), 0f, startZ + sweepLength * i / 4f), laneWidth * 0.4f, new Color(1f, 0.6f, 0.15f, 0.8f), 0.25f, 0.12f);
            // Tarama anında oyuncu o şerit parçasındaysa vurulur (zıplamak korumaz)
            if (CurrentLane == targetLane && z >= startZ - 0.5f && z <= startZ + sweepLength) Hit("YANDIN");
        }

        // ---------------------------------------------------------------- Son

        /// <summary>Koridorun sonu: Zar Ustası yakalanırken 3. zarı oyuncuya fırlatır.</summary>
        private IEnumerator Ending()
        {
            Vector3 masterPos = diceMaster.position;
            // Peygamber Zar Ustası'nın üstüne iner
            float t = 0f;
            Vector3 from = prophet.position;
            Vector3 to = masterPos + root.forward * 2.5f + Vector3.up * 1.5f;
            while (t < 0.8f)
            {
                prophet.position = Vector3.Lerp(from, to, t / 0.8f);
                t += Time.deltaTime;
                yield return null;
            }
            DamageNumbers.Show(masterPos + Vector3.up * 3f, "AL ŞUNU! KOŞ!", UITextKey.EliteLabel, 1.4f, 35f);

            // Zar Ustası zarı fırlatır (yay çizerek oyuncuya gelir)
            GameObject die = Primitive(PrimitiveType.Cube, "UcuncuZar", masterPos + Vector3.up * 1.5f, Vector3.one * 0.45f, goldMat, null);
            Vector3 start = die.transform.position;
            t = 0f;
            const float flight = 0.9f;
            while (t < flight)
            {
                float p = t / flight;
                Vector3 end = player.transform.position + Vector3.up * 1.3f;
                die.transform.position = Vector3.Lerp(start, end, p) + Vector3.up * Mathf.Sin(p * Mathf.PI) * 3f;
                die.transform.Rotate(new Vector3(1f, 0.8f, 0.3f), 720f * Time.deltaTime, Space.Self);
                t += Time.deltaTime;
                yield return null;
            }
            Destroy(die);
            RingPulse.Spawn(player.transform.position, 1.8f, new Color(1f, 0.85f, 0.4f, 0.9f), 0.4f, 0.15f);
            BrokenDice.Core.Haptics.Play(0.4f, 0.6f, 0.2f);

            // Peygamber Zar Ustası'nı altın halkalarla yakalar
            for (int i = 0; i < 3; i++)
            {
                RingPulse.Spawn(masterPos, 1.2f + i * 0.4f, new Color(1f, 0.78f, 0.25f, 0.95f), 0.5f, 0.2f);
                yield return new WaitForSeconds(0.25f);
            }
            DamageNumbers.Show(masterPos + Vector3.up * 3.6f, "ZAR USTASI YAKALANDI", UITextKey.EliteLabel, 1.6f, 30f);
            if (IsometricCameraRig.Main != null) IsometricCameraRig.Main.Shake(0.4f, 0.3f);
            t = 0f;
            Vector3 masterScale = diceMaster.localScale;
            while (t < 0.6f)
            {
                diceMaster.localScale = Vector3.Lerp(masterScale, Vector3.zero, t / 0.6f);
                prophet.localScale = Vector3.Lerp(Vector3.one, Vector3.zero, t / 0.6f);
                diceMaster.position += Vector3.up * Time.deltaTime * 3f;
                t += Time.deltaTime;
                yield return null;
            }
            yield return new WaitForSeconds(0.8f);
        }

        // ---------------------------------------------------------------- Kontrol

        private void TakeControl(bool take)
        {
            if (player == null) return;
            player.Motor.Frozen = take;
            if (controller != null) controller.enabled = !take;
            if (attack != null) attack.enabled = !take;
            if (aim != null) aim.enabled = !take;
        }

        private void Cleanup(bool success)
        {
            IsRunning = false;
            running = false;
            StopAllCoroutines();
            Action done = finished;
            finished = null;
            bool standalone = done == null;
            if (player != null)
            {
                TakeControl(false);
                // Bağımsız (geliştirici) oynatmada oyuncu başladığı yere döner; bölüm akışında koridorda kalır
                // (bölüm sonu yazıları burada çıkar, sahne değişince koridor da gider)
                player.Motor.Teleport(standalone ? startPosition : player.transform.position);
                if (standalone && IsometricCameraRig.Main != null) IsometricCameraRig.Main.SnapToTarget();
            }
            if (success) done?.Invoke();
            if (standalone)
            {
                foreach (GameObject go in spawned) if (go != null) Destroy(go);
                spawned.Clear();
            }
            Destroy(gameObject, 0.1f);
        }

        private void OnDestroy()
        {
            if (IsRunning)
            {
                IsRunning = false;
                TakeControl(false);
            }
        }

        // ---------------------------------------------------------------- Koridor kurulumu

        private float LaneX(int index) => (index - (lanes - 1) * 0.5f) * laneWidth;

        private Vector3 World(float lx, float ly, float lz) => root.TransformPoint(new Vector3(lx, ly, lz));

        private void BuildCorridor()
        {
            obstacleMat = NewMat(new Color(0.55f, 0.32f, 0.15f));
            wallMat = NewMat(new Color(0.32f, 0.3f, 0.34f));
            floorMat = NewMat(new Color(0.42f, 0.4f, 0.38f));
            robeMat = NewMat(new Color(0.55f, 0.08f, 0.08f));
            goldMat = NewMat(new Color(0.95f, 0.72f, 0.2f));
            masterMat = NewMat(new Color(0.78f, 0.75f, 0.68f));

            // Kamera yönünde uzanan koridor: oyuncu ekranın "içine" koşar
            float yaw = 45f;
            if (IsometricCameraRig.Main != null) yaw = IsometricCameraRig.Main.transform.eulerAngles.y;
            GameObject r = new GameObject("Koridor");
            spawned.Add(r);
            root = r.transform;
            root.SetPositionAndRotation(corridorOrigin, Quaternion.Euler(0f, yaw, 0f));

            float width = lanes * laneWidth + 2f;
            float total = length + 30f;
            // Zeminin collider'ı kalır: sekans bitince oyuncu koridorda normal yürüyebilir
            Primitive(PrimitiveType.Cube, "Zemin", World(0f, -0.25f, total * 0.5f - 10f), new Vector3(width, 0.5f, total), floorMat, root, true);
            Primitive(PrimitiveType.Cube, "Duvar_Sol", World(-width * 0.5f - 0.5f, 1.5f, total * 0.5f - 10f), new Vector3(1f, 3f, total), wallMat, root);
            Primitive(PrimitiveType.Cube, "Duvar_Sag", World(width * 0.5f + 0.5f, 1.5f, total * 0.5f - 10f), new Vector3(1f, 3f, total), wallMat, root);
            // Şerit çizgileri
            for (int i = 1; i < lanes; i++)
                Primitive(PrimitiveType.Cube, "SeritCizgisi", World((i - lanes * 0.5f) * laneWidth, 0.01f, total * 0.5f - 10f), new Vector3(0.06f, 0.02f, total), wallMat, root);

            // Engeller
            obstacles.Clear();
            for (float oz = firstObstacle; oz < length - 15f; oz += obstacleSpacing * Random.Range(0.85f, 1.2f))
            {
                if (Random.value < emptyChance) continue;
                Obstacle o = new Obstacle { z = oz, blocked = new bool[lanes] };
                if (Random.value < lowBarrierChance)
                {
                    o.low = true;
                    Primitive(PrimitiveType.Cube, "AlcakEngel", World(0f, 0.35f, oz), new Vector3(lanes * laneWidth, 0.7f, 0.6f), obstacleMat, root);
                }
                else
                {
                    // 1 ya da 2 şerit kapanır; en az bir şerit hep açık
                    int closed = Random.value < 0.5f ? 1 : Mathf.Min(2, lanes - 1);
                    int open = Random.Range(0, lanes);
                    List<int> candidates = new List<int>();
                    for (int i = 0; i < lanes; i++) if (i != open) candidates.Add(i);
                    for (int c = 0; c < closed && candidates.Count > 0; c++)
                    {
                        int pick = candidates[Random.Range(0, candidates.Count)];
                        candidates.Remove(pick);
                        o.blocked[pick] = true;
                        Primitive(PrimitiveType.Cube, "SeritDuvari", World(LaneX(pick), 1.25f, oz), new Vector3(laneWidth * 0.9f, 2.5f, 0.8f), wallMat, root);
                    }
                }
                obstacles.Add(o);
            }

            // Peygamber (önden uçar) ve koridorun sonunda bekleyen Zar Ustası (gri kutu)
            GameObject p = new GameObject("Peygamber_Kacis");
            spawned.Add(p);
            prophet = p.transform;
            Primitive(PrimitiveType.Capsule, "Govde", Vector3.zero, new Vector3(1f, 1.6f, 1f), robeMat, prophet).transform.localPosition = new Vector3(0f, 0f, 0f);
            Primitive(PrimitiveType.Cylinder, "Tac", Vector3.zero, new Vector3(0.6f, 0.18f, 0.6f), goldMat, prophet).transform.localPosition = new Vector3(0f, 1.8f, 0f);
            Primitive(PrimitiveType.Cylinder, "Yaka", Vector3.zero, new Vector3(1.2f, 0.06f, 1.2f), goldMat, prophet).transform.localPosition = new Vector3(0f, 1f, 0f);

            GameObject m = new GameObject("ZarUstasi_Kacis");
            spawned.Add(m);
            diceMaster = m.transform;
            diceMaster.SetPositionAndRotation(World(0f, 0f, length + 7f), Quaternion.LookRotation(-root.forward));
            Primitive(PrimitiveType.Capsule, "Govde", Vector3.zero, new Vector3(0.9f, 1.2f, 0.9f), masterMat, diceMaster).transform.localPosition = new Vector3(0f, 1.2f, 0f);
        }

        private GameObject Primitive(PrimitiveType type, string name, Vector3 position, Vector3 scale, Material mat, Transform parent, bool keepCollider = false)
        {
            GameObject go = GameObject.CreatePrimitive(type);
            go.name = name;
            if (!keepCollider) Destroy(go.GetComponent<Collider>());
            if (parent != null) go.transform.SetParent(parent, true);
            else spawned.Add(go);
            go.transform.position = position;
            if (parent != null) go.transform.rotation = parent.rotation;
            go.transform.localScale = scale;
            go.GetComponent<Renderer>().sharedMaterial = mat;
            return go;
        }

        private static Material NewMat(Color color)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) shader = Shader.Find("Standard");
            Material m = new Material(shader);
            m.color = color;
            return m;
        }
    }
}
