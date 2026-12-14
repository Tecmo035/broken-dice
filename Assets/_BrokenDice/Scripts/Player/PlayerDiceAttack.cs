using BrokenDice.Combat;
using UnityEngine;

namespace BrokenDice.Player
{
    /// <summary>
    /// Zar fırlatma.
    /// - Kısa basış bir zar atar (basılı tutmak seri atış yapmaz: bas-çek).
    /// - Ağır saldırı: tuş eşik süresinden uzun basılı tutulursa şarj başlar; şarj kademesine göre 1, 2 ya da 3 zar
    ///   bırakınca aynı anda yelpaze gibi atılır (eldeki zar kadar). Menzil ve etki alanı kademeyle büyür,
    ///   3 zarlık atışta zarların arkasında alev izi olur. Şarj sırasında yürüme yavaşlar; dash şarjı iptal eder.
    /// - Geri çağırma (sağ tık / Q, kolda LT): havadaki zarlar hızla geri döner (hasar vermez; dönen zar sonuç atmaz).
    /// - Tampon: elde zar yokken basılan atış kaybolmaz, kısa süre içinde zar geri gelirse hemen atılır.
    /// - Kolda nişan yardımının seçtiği hedef zara verilir (zar hafifçe ona kıvrılır).
    /// - Dash sırasında ya da hemen ardından atılan zar "çarpma zarı" olur: değdiği an kesin hasar verir.
    /// </summary>
    [RequireComponent(typeof(PlayerRoot))]
    public class PlayerDiceAttack : MonoBehaviour
    {
        [SerializeField, Tooltip("İki atış arasındaki en kısa süre (çift tıklama koruması).")]
        private float minThrowInterval = 0.1f;

        [Header("Tampon")]
        [SerializeField, Tooltip("Atılamayan basışın kaç saniye hatırlanacağı.")]
        private float inputBuffer = 0.2f;

        [Header("Ağır saldırı")]
        [SerializeField, Tooltip("Kapalıysa her basış anında tek zar atar (eski davranış).")]
        private bool heavyAttackEnabled = true;
        [SerializeField, Tooltip("Bu süreden uzun basılı tutulursa şarj başlar (sn). Daha kısa basış normal atıştır.")]
        private float chargeThreshold = 0.25f;
        [SerializeField, Tooltip("Şarj başladıktan sonra bir sonraki kademeye geçme süresi (sn).")]
        private float tierTime = 0.35f;
        [SerializeField, Tooltip("Kademe başına menzil çarpanı (1, 2, 3 zar).")]
        private float[] tierRangeMultiplier = { 1.25f, 1.45f, 1.7f };
        [SerializeField, Tooltip("Kademe başına sonuç hasarının yayıldığı yarıçap (1, 2, 3 zar).")]
        private float[] tierSplashRadius = { 1.6f, 2.2f, 3f };
        [SerializeField, Tooltip("Yelpazede iki komşu zar arasındaki açı (derece).")]
        private float spreadDegrees = 14f;
        [SerializeField, Tooltip("Şarj sırasında yürüme hızı çarpanı.")]
        private float chargeMoveMultiplier = 0.45f;
        [SerializeField, Tooltip("Ağır atışın zar menziline göre taban menzili (gösterge için; ThrownDie.range ile aynı olmalı).")]
        private float baseThrowRange = 12f;

        [Header("Ağır saldırı göstergesi")]
        [SerializeField] private Color[] tierColors =
        {
            new Color(1f, 0.92f, 0.6f, 0.75f),
            new Color(1f, 0.7f, 0.3f, 0.85f),
            new Color(1f, 0.35f, 0.1f, 0.95f),
        };
        [SerializeField, Tooltip("Gösterge çizgi kalınlığı.")] private float indicatorWidth = 0.12f;

        private PlayerRoot root;
        private float cooldown;
        private float bufferTimer;

        // Ağır saldırı durumu
        private bool holding;
        private float holdTime;
        private int chargeTier; // 0 = şarj yok, 1-3 = atılacak zar sayısı
        private ChargeIndicator indicator;

        /// <summary>Şu anki şarj kademesi (0 = şarj yok). HUD ve efektler okuyabilir.</summary>
        public int ChargeTier => chargeTier;

        /// <summary>Ağır atış yapıldığında tetiklenir (atılan zar sayısı).</summary>
        public event System.Action<int> HeavyThrown;

        private void Awake()
        {
            root = GetComponent<PlayerRoot>();
        }

        private void OnDisable()
        {
            CancelCharge();
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (cooldown > 0f) cooldown -= dt;
            if (bufferTimer > 0f) bufferTimer -= dt;

            PlayerInputReader input = root.Input;
            if (input.Locked)
            {
                bufferTimer = 0f;
                CancelCharge();
                return;
            }

            Transform homing = input.UsingGamepad ? root.Aim.TargetTransform : null;
            bool dashThrow = root.Motor.InDashThrowWindow;

            // Geri çağırma: havadaki zarlar hızla geri döner
            if (input.RecallPressed && root.Dice.RecallFlying())
            {
                BrokenDice.Core.Haptics.Play(0.2f, 0.35f, 0.08f);
                RingPulse.Spawn(transform.position, 1.6f, new Color(1f, 0.9f, 0.6f, 0.6f), 0.25f, 0.1f);
            }

            if (!heavyAttackEnabled)
            {
                if (input.AttackPressed) bufferTimer = inputBuffer;
            }
            else
            {
                UpdateCharge(input, dt, homing);
            }

            if (bufferTimer <= 0f || cooldown > 0f) return;

            if (root.Dice.TryThrow(root.Aim.AimDirection, homing, dashThrow))
            {
                bufferTimer = 0f;
                cooldown = minThrowInterval;
            }
        }

        /// <summary>
        /// Basılı tutma takibi. Eşikten önce bırakılan basış normal atış olur (tampon ile);
        /// eşiği geçince şarj kademeleri dolar, bırakınca ağır atış yapılır.
        /// </summary>
        private void UpdateCharge(PlayerInputReader input, float dt, Transform homing)
        {
            if (input.AttackPressed && !holding)
            {
                holding = true;
                holdTime = 0f;
                chargeTier = 0;
            }
            if (!holding) return;

            // Dash şarjı iptal eder (zar atılmaz)
            if (input.DashPressed && chargeTier > 0)
            {
                CancelCharge();
                return;
            }

            if (input.AttackHeld)
            {
                holdTime += dt;
                int inHand = root.Dice.InHandCount;
                if (holdTime >= chargeThreshold && inHand > 0)
                {
                    int tier = 1 + Mathf.FloorToInt((holdTime - chargeThreshold) / Mathf.Max(0.05f, tierTime));
                    tier = Mathf.Clamp(tier, 1, Mathf.Min(3, inHand));
                    if (tier != chargeTier)
                    {
                        chargeTier = tier;
                        // Kademe atlayınca küçük his: titreşim ve halka
                        BrokenDice.Core.Haptics.Play(0.1f * tier, 0.2f * tier, 0.06f);
                        RingPulse.Spawn(transform.position, 0.8f + 0.4f * tier, TierColor(tier), 0.22f, 0.08f);
                    }
                }
                root.Motor.MoveSpeedMultiplier = chargeTier > 0 ? chargeMoveMultiplier : 1f;
                UpdateIndicator();
                return;
            }

            // Tuş bırakıldı
            if (chargeTier > 0)
            {
                int tier = chargeTier;
                int thrown = root.Dice.ThrowHeavy(root.Aim.AimDirection, tier, spreadDegrees, TierValue(tierRangeMultiplier, tier, 1.3f),
                    TierValue(tierSplashRadius, tier, 2f), tier >= 3, homing);
                if (thrown > 0)
                {
                    cooldown = minThrowInterval;
                    bufferTimer = 0f;
                    BrokenDice.Core.Haptics.Play(0.25f + 0.1f * thrown, 0.4f + 0.15f * thrown, 0.12f);
                    if (BrokenDice.CameraSystem.IsometricCameraRig.Main != null)
                        BrokenDice.CameraSystem.IsometricCameraRig.Main.Shake(0.12f + 0.08f * thrown, 0.12f);
                    BrokenDice.Audio.SoundManager.Play(BrokenDice.Audio.SoundId.AgirAtis, transform.position);
                    HeavyThrown?.Invoke(thrown);
                }
            }
            else
            {
                // Kısa basış: normal atış (tampon zar yoksa kısa süre bekler)
                bufferTimer = inputBuffer;
            }
            CancelCharge();
        }

        private void CancelCharge()
        {
            holding = false;
            holdTime = 0f;
            chargeTier = 0;
            if (root != null && root.Motor != null) root.Motor.MoveSpeedMultiplier = 1f;
            if (indicator != null) indicator.Hide();
        }

        private void UpdateIndicator()
        {
            if (chargeTier <= 0)
            {
                if (indicator != null) indicator.Hide();
                return;
            }
            if (indicator == null) indicator = ChargeIndicator.Create(indicatorWidth);

            Vector3 dir = root.Aim.AimDirection;
            dir.y = 0f;
            if (dir.sqrMagnitude < 0.0001f) dir = transform.forward;
            dir.Normalize();
            float reach = baseThrowRange * TierValue(tierRangeMultiplier, chargeTier, 1.3f);
            reach = ClampToWalls(dir, reach);
            float radius = TierValue(tierSplashRadius, chargeTier, 2f);
            indicator.Show(transform.position, dir, reach, radius, chargeTier, spreadDegrees, TierColor(chargeTier));
        }

        private static readonly RaycastHit[] WallHits = new RaycastHit[8];

        /// <summary>Gösterge duvarın içinden geçmesin: ana yöndeki ilk engelde (düşman hariç) kısalır.</summary>
        private float ClampToWalls(Vector3 dir, float reach)
        {
            Vector3 from = transform.position + Vector3.up * 1.3f;
            int count = Physics.RaycastNonAlloc(from, dir, WallHits, reach, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                Collider c = WallHits[i].collider;
                if (c == null || c.transform.IsChildOf(transform)) continue;
                if (c.GetComponentInParent<IDamageable>() != null) continue;
                reach = Mathf.Min(reach, WallHits[i].distance);
            }
            return Mathf.Max(1f, reach);
        }

        private Color TierColor(int tier)
        {
            if (tierColors == null || tierColors.Length == 0) return Color.white;
            return tierColors[Mathf.Clamp(tier - 1, 0, tierColors.Length - 1)];
        }

        private static float TierValue(float[] values, int tier, float fallback)
        {
            if (values == null || values.Length == 0) return fallback;
            return values[Mathf.Clamp(tier - 1, 0, values.Length - 1)];
        }

        /// <summary>
        /// Yerdeki şarj göstergesi (gri kutu): her zarın gideceği yön çizgisi ve ana yönün sonunda etki alanı halkası.
        /// </summary>
        private class ChargeIndicator : MonoBehaviour
        {
            private const int CircleSegments = 36;
            private const float GroundOffset = 0.12f;
            private LineRenderer circle;
            private readonly LineRenderer[] rays = new LineRenderer[3];

            public static ChargeIndicator Create(float width)
            {
                GameObject go = new GameObject("[AğırSaldırıGöstergesi]");
                ChargeIndicator c = go.AddComponent<ChargeIndicator>();
                Shader shader = Shader.Find("Sprites/Default");
                Material mat = shader != null ? new Material(shader) { name = "Şarj Göstergesi" } : null;
                c.circle = c.MakeLine("Alan", mat, width, CircleSegments + 1);
                c.circle.loop = false;
                for (int i = 0; i < c.rays.Length; i++) c.rays[i] = c.MakeLine("Yön" + i, mat, width * 0.8f, 2);
                return c;
            }

            private LineRenderer MakeLine(string name, Material mat, float width, int points)
            {
                GameObject go = new GameObject(name);
                go.transform.SetParent(transform, false);
                LineRenderer l = go.AddComponent<LineRenderer>();
                l.useWorldSpace = true;
                l.sharedMaterial = mat;
                l.widthMultiplier = width;
                l.positionCount = points;
                l.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                l.receiveShadows = false;
                l.numCapVertices = 2;
                return l;
            }

            public void Show(Vector3 origin, Vector3 dir, float reach, float radius, int count, float spread, Color color)
            {
                if (!gameObject.activeSelf) gameObject.SetActive(true);
                Vector3 o = new Vector3(origin.x, origin.y + GroundOffset, origin.z);

                for (int i = 0; i < rays.Length; i++)
                {
                    bool on = i < count;
                    rays[i].enabled = on;
                    if (!on) continue;
                    float angle = (i - (count - 1) * 0.5f) * spread;
                    Vector3 d = Quaternion.AngleAxis(angle, Vector3.up) * dir;
                    rays[i].SetPosition(0, o + d * 0.8f);
                    rays[i].SetPosition(1, o + d * reach);
                    Color c = color;
                    c.a *= 0.6f;
                    rays[i].startColor = c;
                    rays[i].endColor = new Color(c.r, c.g, c.b, 0.05f);
                }

                Vector3 center = o + dir * reach;
                for (int i = 0; i <= CircleSegments; i++)
                {
                    float a = i / (float)CircleSegments * Mathf.PI * 2f;
                    circle.SetPosition(i, center + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * radius);
                }
                circle.startColor = circle.endColor = color;
            }

            public void Hide()
            {
                if (gameObject.activeSelf) gameObject.SetActive(false);
            }

            private void OnDestroy()
            {
                if (circle != null && circle.sharedMaterial != null) Destroy(circle.sharedMaterial);
            }
        }

        private void OnDestroy()
        {
            if (indicator != null) Destroy(indicator.gameObject);
        }
    }
}
