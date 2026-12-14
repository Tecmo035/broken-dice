using System;
using BrokenDice.Combat;
using BrokenDice.Dice;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace BrokenDice.Player
{
    /// <summary>
    /// Öfke (ulti): Kutsal Zar Parçası'nın gücü.
    /// Bar, oyuncunun verdiği hasar, kritik vuruşlar ve zar kombinasyonlarıyla (biraz da alınan hasarla) dolar.
    /// Dolunca F (kolda Y ya da sağ çubuğa basma) ile açılır; süre boyunca hasar artar, zar daha hızlı döner
    /// ve sonuç en az zarın ortası olur.
    /// Görsel (gri kutu): altın aura ışığı ve halkaları, altın ekran kenarı parıltısı, kısa ağır çekim, "ÖFKE" yazısı.
    /// İleride Elçi'nin altın çatlak materyali Ofke01 / OfkeChanged kancasını dinleyecek.
    /// </summary>
    [RequireComponent(typeof(PlayerRoot))]
    public class PlayerRage : MonoBehaviour
    {
        [Header("Dolma")]
        [SerializeField, Tooltip("Verilen her 1 hasar için dolma miktarı (0-1).")] private float fillPerDamage = 0.0035f;
        [SerializeField, Tooltip("Kritik vuruş başına ek dolma.")] private float fillPerCritical = 0.03f;
        [SerializeField, Tooltip("ÇİFT kombinasyonu başına dolma.")] private float fillPerPair = 0.05f;
        [SerializeField, Tooltip("SERİ kombinasyonu başına dolma.")] private float fillPerStraight = 0.07f;
        [SerializeField, Tooltip("ÜÇLÜ kombinasyonu başına dolma.")] private float fillPerTriple = 0.12f;
        [SerializeField, Tooltip("Oyuncu hasar aldığında dolma.")] private float fillPerHurt = 0.06f;
        [SerializeField, Tooltip("Tek vuruşun en çok dolduracağı miktar (dev vuruşlar barı bir anda doldurmasın).")] private float maxFillPerHit = 0.2f;

        [Header("Etki")]
        [SerializeField, Tooltip("Öfkenin süresi (sn).")] private float duration = 6f;
        [SerializeField, Tooltip("Öfke sırasında hasar çarpanı.")] private float damageMultiplier = 1.5f;
        [SerializeField, Tooltip("Öfke sırasında zarın dönme süresi çarpanı (küçük = daha hızlı).")] private float spinMultiplier = 0.5f;
        [SerializeField, Range(0f, 1f), Tooltip("Öfke sırasında en düşük sonucun yüz sayısına oranı (0,5 = d6'da en az 3).")] private float minRollFraction = 0.5f;

        [Header("Açılış hissi")]
        [SerializeField] private float slowMotionScale = 0.25f;
        [SerializeField, Tooltip("Ağır çekim süresi (gerçek sn).")] private float slowMotionDuration = 0.35f;
        [SerializeField] private string activationText = "ÖFKE";

        [Header("Görsel")]
        [SerializeField] private Color gold = new Color(1f, 0.78f, 0.25f, 1f);
        [SerializeField, Tooltip("Aura ışığının en yüksek şiddeti.")] private float auraLightIntensity = 3f;
        [SerializeField, Tooltip("Aura halkalarının aralığı (sn).")] private float auraPulseInterval = 0.35f;
        [SerializeField, Tooltip("Ekran kenarı parıltısının en yüksek şeffaflığı.")] private float edgeGlowAlpha = 0.35f;
        [SerializeField, Tooltip("Öfke görselinin açılıp kapanma hızı.")] private float visualSharpness = 6f;

        [Header("HUD")]
        [SerializeField, Tooltip("Barın ekranın sol üstüne göre konumu (piksel, referans 1920x1080).")] private Vector2 barPosition = new Vector2(33f, -168f);
        [SerializeField] private Vector2 barSize = new Vector2(190f, 14f);

        private PlayerRoot root;
        private float fill;
        private float activeTimer;
        private float intensity;
        private float pulseTimer;

        private Light auraLight;
        private Canvas hudCanvas;
        private RectTransform barFill;
        private Image barFillImage;
        private TextMeshProUGUI barLabel;
        private RawImage edgeGlow;
        private Texture2D edgeTexture;

        /// <summary>Sahnedeki oyuncunun öfkesi.</summary>
        public static PlayerRage Instance { get; private set; }

        /// <summary>Barın doluluğu (0-1).</summary>
        public float Fill01 => fill;

        /// <summary>Öfke şu an açık mı?</summary>
        public bool IsActive => activeTimer > 0f;

        /// <summary>Kalan öfke süresi oranı (1 → 0). Kapalıyken 0.</summary>
        public float Remaining01 => IsActive && duration > 0f ? activeTimer / duration : 0f;

        /// <summary>
        /// Öfke görsel yoğunluğu (0-1, yumuşak geçişli). Elçi'nin altın çatlak / altın göz materyali bunu okuyacak.
        /// </summary>
        public float Ofke01 => intensity;

        /// <summary>Ofke01 değiştiğinde tetiklenir (materyal kancası).</summary>
        public event Action<float> OfkeChanged;

        /// <summary>Öfke açıldığında.</summary>
        public event Action Activated;

        /// <summary>Öfke bittiğinde.</summary>
        public event Action Ended;

        private void Awake()
        {
            root = GetComponent<PlayerRoot>();
            Instance = this;
        }

        private void OnEnable()
        {
            Health.AnyDamaged += OnAnyDamaged;
            ThrownDie.AnyComboTriggered += OnCombo;
            if (root != null && root.Dice != null) root.Dice.Damaged += OnHurt;
        }

        private void Start()
        {
            // PlayerRoot.Awake bileşeni çalışma anında ekleyebilir; Dice aboneliği burada garanti edilir
            if (root.Dice != null)
            {
                root.Dice.Damaged -= OnHurt;
                root.Dice.Damaged += OnHurt;
            }
            BuildHud();
        }

        private void OnDisable()
        {
            Health.AnyDamaged -= OnAnyDamaged;
            ThrownDie.AnyComboTriggered -= OnCombo;
            if (root != null && root.Dice != null) root.Dice.Damaged -= OnHurt;
            if (IsActive) End();
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
            if (hudCanvas != null) Destroy(hudCanvas.gameObject);
            if (edgeTexture != null) Destroy(edgeTexture);
        }

        // ---------------------------------------------------------------- Dolma

        private void OnAnyDamaged(Health target, DamageInfo info)
        {
            if (IsActive || info.Source == null) return;
            // Sadece oyuncunun (ya da zarlarının) verdiği hasar sayılır
            bool fromPlayer = info.Source == gameObject || info.Source.GetComponent<ThrownDie>() != null;
            if (!fromPlayer) return;
            AddFill(Mathf.Min(maxFillPerHit, info.Amount * fillPerDamage) + (info.IsCritical ? fillPerCritical : 0f));
        }

        private void OnCombo(DiceComboType combo)
        {
            if (IsActive) return;
            switch (combo)
            {
                case DiceComboType.Pair: AddFill(fillPerPair); break;
                case DiceComboType.Straight: AddFill(fillPerStraight); break;
                case DiceComboType.Triple: AddFill(fillPerTriple); break;
            }
        }

        private void OnHurt(DamageInfo info)
        {
            if (!IsActive) AddFill(fillPerHurt);
        }

        /// <summary>Barı doldurur (0-1 arası miktar).</summary>
        public void AddFill(float amount)
        {
            if (amount <= 0f) return;
            bool wasFull = fill >= 1f;
            fill = Mathf.Clamp01(fill + amount);
            if (!wasFull && fill >= 1f)
            {
                // Dolunca küçük haber: halka ve titreşim
                RingPulse.Spawn(transform.position, 1.4f, gold, 0.3f, 0.1f);
                BrokenDice.Core.Haptics.Play(0.15f, 0.3f, 0.1f);
                BrokenDice.Audio.SoundManager.Play(BrokenDice.Audio.SoundId.OfkeDolu, transform.position);
            }
        }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        /// <summary>Geliştirici: barı doldurur.</summary>
        public void DevFill() => AddFill(1f);
#endif

        // ---------------------------------------------------------------- Açma / kapama

        private void Update()
        {
            float dt = Time.deltaTime;

            if (IsActive)
            {
                activeTimer -= dt;
                fill = Remaining01;
                pulseTimer -= dt;
                if (pulseTimer <= 0f)
                {
                    pulseTimer = auraPulseInterval;
                    RingPulse.Spawn(transform.position + Vector3.up * 0.1f, 1.6f, new Color(gold.r, gold.g, gold.b, 0.55f), 0.4f, 0.1f);
                }
                if (activeTimer <= 0f) End();
            }
            else if (fill >= 1f && root.Input != null && !root.Input.Locked && root.Input.UltPressed && root.Dice.IsAlive)
            {
                Activate();
            }

            UpdateVisuals(dt);
        }

        /// <summary>Öfkeyi açar (bar doluysa).</summary>
        public bool Activate()
        {
            if (IsActive || fill < 1f) return false;
            activeTimer = duration;
            pulseTimer = 0f;
            ApplyModifiers(true);

            SlowMotion.Play(slowMotionScale, slowMotionDuration);
            BrokenDice.Core.Haptics.Play(0.7f, 1f, 0.35f);
            if (BrokenDice.CameraSystem.IsometricCameraRig.Main != null) BrokenDice.CameraSystem.IsometricCameraRig.Main.Shake(0.5f, 0.3f);
            RingPulse.Spawn(transform.position + Vector3.up * 0.1f, 4f, gold, 0.5f, 0.25f);
            if (BrokenDice.VFX.ScreenFlashOverlay.Instance != null) BrokenDice.VFX.ScreenFlashOverlay.Instance.Flash(gold, 0.35f, 0.2f, 1f);
            BrokenDice.UI.DamageNumbers.Show(transform.position + Vector3.up * 3f, activationText, BrokenDice.UI.UITextKey.DamageCritical, 2f, 70f);
            BrokenDice.Audio.SoundManager.Play(BrokenDice.Audio.SoundId.UltiAktif, transform.position);

            Activated?.Invoke();
            return true;
        }

        private void End()
        {
            activeTimer = 0f;
            fill = 0f;
            ApplyModifiers(false);
            Ended?.Invoke();
        }

        private void ApplyModifiers(bool on)
        {
            CombatModifiers m = root != null ? root.Modifiers : null;
            if (m == null) return;
            m.RageDamageMultiplier = on ? damageMultiplier : 1f;
            m.RageSpinMultiplier = on ? spinMultiplier : 1f;
            m.RageMinRollFraction = on ? minRollFraction : 0f;
        }

        // ---------------------------------------------------------------- Görsel

        private void UpdateVisuals(float dt)
        {
            float target = IsActive ? 1f : 0f;
            float previous = intensity;
            intensity = Mathf.MoveTowards(intensity, target, visualSharpness * 0.25f * dt * 4f);
            if (!Mathf.Approximately(previous, intensity)) OfkeChanged?.Invoke(intensity);

            // Aura ışığı
            if (intensity > 0.001f)
            {
                if (auraLight == null)
                {
                    GameObject go = new GameObject("OfkeAurasi");
                    go.transform.SetParent(transform, false);
                    go.transform.localPosition = Vector3.up * 1.2f;
                    auraLight = go.AddComponent<Light>();
                    auraLight.type = LightType.Point;
                    auraLight.range = 5f;
                    auraLight.color = gold;
                    auraLight.shadows = LightShadows.None;
                }
                auraLight.enabled = true;
                float flicker = 0.85f + 0.15f * Mathf.Sin(Time.time * 18f);
                auraLight.intensity = auraLightIntensity * intensity * flicker;
            }
            else if (auraLight != null && auraLight.enabled)
            {
                auraLight.enabled = false;
            }

            // Ekran kenarı
            if (edgeGlow != null)
            {
                float pulse = 0.8f + 0.2f * Mathf.Sin(Time.unscaledTime * 5f);
                edgeGlow.color = new Color(gold.r, gold.g, gold.b, edgeGlowAlpha * intensity * pulse);
                edgeGlow.enabled = intensity > 0.001f;
            }

            // Bar
            if (barFill != null)
            {
                barFill.anchorMax = new Vector2(Mathf.Clamp01(fill), 1f);
                bool full = fill >= 1f && !IsActive;
                float glow = full ? 0.75f + 0.25f * Mathf.Sin(Time.unscaledTime * 6f) : 1f;
                barFillImage.color = IsActive ? Color.Lerp(gold, Color.white, 0.25f + 0.25f * Mathf.Sin(Time.unscaledTime * 10f)) : gold * glow;
                if (barLabel != null)
                {
                    string key = BrokenDice.Core.InputDevice.UsingGamepad ? "Y" : BrokenDice.Core.KeyBindings.DisplayName(BrokenDice.Core.BindAction.Ofke);
                    barLabel.text = IsActive ? "ÖFKE!" : full ? $"ÖFKE <color=#ffffff>[{key}]</color>" : "ÖFKE";
                }
            }
        }

        /// <summary>Öfke barı ve ekran kenarı parıltısı için kendi Canvas'ını kurar (sahnede ek ayar gerekmez).</summary>
        private void BuildHud()
        {
            if (hudCanvas != null) return;
            GameObject canvasGo = new GameObject("[OfkeHUD]");
            hudCanvas = canvasGo.AddComponent<Canvas>();
            hudCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            hudCanvas.sortingOrder = 40;
            CanvasScaler scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            // Ekran kenarı parıltısı (ortası şeffaf, kenarlara doğru altın)
            GameObject glowGo = new GameObject("KenarParilti", typeof(RectTransform));
            glowGo.transform.SetParent(canvasGo.transform, false);
            RectTransform glowRect = (RectTransform)glowGo.transform;
            glowRect.anchorMin = Vector2.zero;
            glowRect.anchorMax = Vector2.one;
            glowRect.offsetMin = glowRect.offsetMax = Vector2.zero;
            edgeGlow = glowGo.AddComponent<RawImage>();
            edgeGlow.raycastTarget = false;
            edgeTexture = BuildEdgeTexture(64);
            edgeGlow.texture = edgeTexture;
            edgeGlow.enabled = false;

            // Bar arka planı
            GameObject bgGo = new GameObject("OfkeBari", typeof(RectTransform));
            bgGo.transform.SetParent(canvasGo.transform, false);
            RectTransform bg = (RectTransform)bgGo.transform;
            bg.anchorMin = bg.anchorMax = new Vector2(0f, 1f);
            bg.pivot = new Vector2(0f, 1f);
            bg.anchoredPosition = barPosition;
            bg.sizeDelta = barSize;
            Image bgImage = bgGo.AddComponent<Image>();
            bgImage.color = new Color(0.08f, 0.07f, 0.06f, 0.75f);
            bgImage.raycastTarget = false;

            GameObject fillGo = new GameObject("Dolu", typeof(RectTransform));
            fillGo.transform.SetParent(bg, false);
            barFill = (RectTransform)fillGo.transform;
            barFill.anchorMin = Vector2.zero;
            barFill.anchorMax = new Vector2(0f, 1f);
            barFill.offsetMin = new Vector2(2f, 2f);
            barFill.offsetMax = new Vector2(-2f, -2f);
            barFillImage = fillGo.AddComponent<Image>();
            barFillImage.color = gold;
            barFillImage.raycastTarget = false;

            GameObject labelGo = new GameObject("Yazi", typeof(RectTransform));
            labelGo.transform.SetParent(bg, false);
            RectTransform lr = (RectTransform)labelGo.transform;
            lr.anchorMin = new Vector2(0f, 0f);
            lr.anchorMax = new Vector2(1f, 0f);
            lr.pivot = new Vector2(0f, 1f);
            lr.anchoredPosition = new Vector2(0f, -2f);
            lr.sizeDelta = new Vector2(0f, 22f);
            barLabel = labelGo.AddComponent<TextMeshProUGUI>();
            barLabel.fontSize = 17f;
            barLabel.color = gold;
            barLabel.alignment = TextAlignmentOptions.Left;
            barLabel.raycastTarget = false;
            barLabel.text = "ÖFKE";
        }

        /// <summary>Ortası şeffaf, kenarlara doğru opaklaşan kare doku (vinyet).</summary>
        private static Texture2D BuildEdgeTexture(int size)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "OfkeKenar" };
            Color32[] pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float u = Mathf.Abs(x / (size - 1f) * 2f - 1f);
                    float v = Mathf.Abs(y / (size - 1f) * 2f - 1f);
                    float edge = Mathf.Max(u, v);
                    float a = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.6f, 1f, edge));
                    pixels[y * size + x] = new Color32(255, 255, 255, (byte)(a * 255f));
                }
            }
            tex.SetPixels32(pixels);
            tex.Apply();
            return tex;
        }
    }
}
