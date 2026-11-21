using System.Collections.Generic;
using BrokenDice.CameraSystem;
using BrokenDice.Combat;
using BrokenDice.Dice;
using UnityEngine;

namespace BrokenDice.VFX
{
    /// <summary>
    /// ThrownDie olaylarını dinleyerek zarın 1. ve 2. faz görsel efektlerini yönetir:
    /// fırlatma, uçuş izi, normal/dash çarpma, dönme ışıması ve (isteğe bağlı) dönme halkası,
    /// normal/kritik sonuç, yakalama, kombo efektleri (ÇİFT/SERİ/ÜÇLÜ), kalkandan sekme ve Seken Zar izi.
    /// Update içinde ayırma (allocation) ve Find/GetComponent çağrısı yapmaz.
    /// </summary>
    public class DieVfx : MonoBehaviour
    {
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

        [Header("Referanslar")]
        [SerializeField, Tooltip("Olayları dinlenecek zar bileşeni. Boşsa aynı nesneden alınır.")]
        private ThrownDie die;

        [SerializeField, Tooltip("Zar efektlerinin prefab ve yoğunluk ayarlarını tutan kütüphane.")]
        private VfxLibrary vfxLibrary;

        [SerializeField, Tooltip("Uçuş ve dönüş sırasında açılan iz bileşeni. Boşsa aynı nesneden alınır.")]
        private TrailRenderer flightTrail;

        [Header("Fırlatma ve Dash Çarpma Sarsıntısı")]
        [SerializeField, Min(0f), Tooltip("Normal fırlatmada kamera sarsıntı şiddeti.")]
        private float launchShakeStrength = 0.05f;

        [SerializeField, Min(0f), Tooltip("Normal fırlatmada kamera sarsıntı süresi (sn).")]
        private float launchShakeDuration = 0.06f;

        [SerializeField, Min(0f), Tooltip("Dash atışında kamera sarsıntı şiddeti.")]
        private float dashLaunchShakeStrength = 0.11f;

        [SerializeField, Min(0f), Tooltip("Dash atışında kamera sarsıntı süresi (sn).")]
        private float dashLaunchShakeDuration = 0.09f;

        [SerializeField, Min(0f), Tooltip("Dash atışı düşmana çarptığında eklenen hafif sarsıntı şiddeti.")]
        private float dashImpactExtraShakeStrength = 0.14f;

        [SerializeField, Min(0f), Tooltip("Dash atışı düşmana çarptığında eklenen hafif sarsıntı süresi (sn).")]
        private float dashImpactExtraShakeDuration = 0.12f;

        [Header("Zar Işıması (Emission)")]
        [SerializeField, Min(0f), Tooltip("Zar görsel kütüphanesi atanmamışsa kullanılacak taban ışıma şiddeti.")]
        private float fallbackBaseEmission = 0.35f;

        [SerializeField, Min(0f), Tooltip("Uçuş (Outbound) ve dönüş (Returning) sırasında ışıma çarpanı.")]
        private float flightEmissionMultiplier = 1.5f;

        [SerializeField, Min(0f), Tooltip("Dönme başlangıcındaki ışıma çarpanı.")]
        private float spinStartEmissionMultiplier = 1f;

        [SerializeField, Min(0f), Tooltip("Dönme bitip sonuç anına ulaşırken tepe ışıma çarpanı.")]
        private float spinPeakEmissionMultiplier = 2.5f;

        [Header("Çarpma ve Sonuç Parlaması")]
        [SerializeField, Min(0.01f), Tooltip("Düşmana çarpma anındaki beyaz parlama süresi (sn).")]
        private float impactFlashDuration = 0.05f;

        [SerializeField, Tooltip("Düşmana çarpma anındaki parlama rengi.")]
        private Color impactFlashColor = Color.white;

        [SerializeField, Min(0f), Tooltip("Düşmana çarpma parlamasının ışıma şiddeti.")]
        private float impactFlashEmission = 3.5f;

        [SerializeField, Min(1f), Tooltip("Düşmana çarpma parlamasında taban renk parlaklık çarpanı.")]
        private float impactFlashBaseBoost = 2.5f;

        [SerializeField, Min(0.01f), Tooltip("Normal sonuçta zardaki kısa parlama süresi (sn).")]
        private float resolveFlashDuration = 0.14f;

        [SerializeField, Min(0.01f), Tooltip("Kritik sonuçta zardaki parlama süresi (sn).")]
        private float criticalFlashDuration = 0.24f;

        [SerializeField, Tooltip("Normal sonuç parlama rengi.")]
        private Color resolveFlashColor = new Color(0.95f, 0.76f, 0.31f, 1f);

        [SerializeField, Tooltip("Kritik sonuç parlama rengi.")]
        private Color criticalFlashColor = new Color(1f, 0.94f, 0.72f, 1f);

        [SerializeField, Min(0f), Tooltip("Normal sonuç parlama ışıma şiddeti.")]
        private float resolveFlashEmission = 2.8f;

        [SerializeField, Min(0f), Tooltip("Kritik sonuç parlama ışıma şiddeti.")]
        private float criticalFlashEmission = 4.6f;

        [SerializeField, Min(1f), Tooltip("Normal sonuç parlamasında taban renk parlaklık çarpanı.")]
        private float resolveFlashBaseBoost = 1.3f;

        [SerializeField, Min(1f), Tooltip("Kritik sonuç parlamasında taban renk parlaklık çarpanı.")]
        private float criticalFlashBaseBoost = 1.75f;

        [Header("Sonuç Şok Dalgası")]
        [SerializeField, Tooltip("Sonuç anında yerde altın halka (RingPulse) gösterilsin mi? Kapalıyken normal ve kritik halka oluşturulmaz.")]
        private bool showResultRing = false;

        [SerializeField, Min(0.1f), Tooltip("Normal sonuç şok dalgası yarıçapı.")]
        private float resolveRingRadius = 1.35f;

        [SerializeField, Min(0.05f), Tooltip("Normal sonuç şok dalgası süresi (sn).")]
        private float resolveRingDuration = 0.28f;

        [SerializeField, Min(0.02f), Tooltip("Normal sonuç şok dalgası çizgi kalınlığı.")]
        private float resolveRingWidth = 0.14f;

        [SerializeField, Min(0.1f), Tooltip("Kritik sonuç şok dalgası yarıçapı.")]
        private float criticalRingRadius = 2.4f;

        [SerializeField, Min(0.05f), Tooltip("Kritik sonuç şok dalgası süresi (sn).")]
        private float criticalRingDuration = 0.36f;

        [SerializeField, Min(0.02f), Tooltip("Kritik sonuç şok dalgası çizgi kalınlığı.")]
        private float criticalRingWidth = 0.22f;

        [SerializeField, Tooltip("Normal sonuç şok dalgası rengi.")]
        private Color resolveRingColor = new Color(0.95f, 0.76f, 0.31f, 0.85f);

        [SerializeField, Tooltip("Kritik sonuç şok dalgası rengi.")]
        private Color criticalRingColor = new Color(1f, 0.94f, 0.68f, 1f);

        [Header("Kombo Efektleri")]
        [SerializeField, Min(0.01f), Tooltip("SERİ kombosunda kıvılcım zincirinin her zar adımı arasındaki gecikme (sn).")]
        private float straightChainStepDelay = 0.055f;

        [SerializeField, Min(0f), Tooltip("SERİ kombosunda merkez patlamasının başlama gecikmesi (sn).")]
        private float straightCenterBurstDelay = 0.04f;

        [SerializeField, Tooltip("Merkez kombo patlamalarının zemin üstü yükseklik kaydırması.")]
        private float comboCenterHeightOffset = 0.85f;

        [Header("Dönme Halkası")]
        [SerializeField, Tooltip("Zar düşmanın üstünde dönerken zarın altında yavaş dönen ince altın halka gösterilsin mi?")]
        private bool showSpinRing = false;

        [SerializeField, Tooltip("Dönme halkasının zara göre dikey kaydırması.")]
        private float spinRingVerticalOffset = -0.32f;

        private MaterialPropertyBlock propertyBlock;
        private MeshRenderer[] cachedRenderers = System.Array.Empty<MeshRenderer>();
        private Color[] cachedBaseColors = System.Array.Empty<Color>();
        private int cachedFaces = -1;
        private bool subscribed;

        // Dönme, dash-atış, halka ve parlama çalışma durumu (Update içinde sıfır ayırma)
        private bool isSpinning;
        private bool isDashThrowActive;
        private float spinElapsed;
        private float spinDuration = 0.8f;
        private float targetEmissionMultiplier = 1f;
        private PooledVfx activeSpinRing;

        private float flashTimer;
        private float flashTotalDuration;
        private Color activeFlashColor;
        private float activeFlashEmission;
        private float activeFlashBaseBoost;
        private bool activeFlashHoldFull;
        private bool materialDirty;

        private void Awake()
        {
            if (die == null) die = GetComponent<ThrownDie>();
            if (flightTrail == null) flightTrail = GetComponent<TrailRenderer>();
            propertyBlock = new MaterialPropertyBlock();

            SetTrailEmitting(false, true);
            SubscribeEvents();
            RefreshRenderersIfNeeded();

            if (Application.isPlaying && vfxLibrary != null)
            {
                VfxPool.Instance.PrewarmLibrary(vfxLibrary);
            }
        }

        private void OnDisable()
        {
            isSpinning = false;
            isDashThrowActive = false;
            flashTimer = 0f;
            targetEmissionMultiplier = 1f;
            StopSpinRing();
            SetTrailEmitting(false, true);
            ApplyDieVisual(1f, Color.black, 0f, 1f, 0f);
            materialDirty = false;
        }

        private void OnDestroy()
        {
            StopSpinRing();
            UnsubscribeEvents();
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            bool needsApply = materialDirty;

            if (isSpinning)
            {
                spinElapsed += dt;
                float progress = spinDuration > 0.001f ? Mathf.Clamp01(spinElapsed / spinDuration) : 1f;
                targetEmissionMultiplier = Mathf.Lerp(spinStartEmissionMultiplier, spinPeakEmissionMultiplier, progress);
                needsApply = true;
            }

            if (activeSpinRing != null)
            {
                if (!showSpinRing || !isSpinning || !activeSpinRing.IsInUse)
                {
                    StopSpinRing();
                }
                else
                {
                    Vector3 pos = transform.position;
                    activeSpinRing.transform.position = new Vector3(pos.x, pos.y + spinRingVerticalOffset, pos.z);
                }
            }

            float flashWeight = 0f;
            if (flashTimer > 0f)
            {
                flashTimer -= dt;
                if (flashTimer > 0f)
                {
                    flashWeight = activeFlashHoldFull
                        ? 1f
                        : Mathf.Clamp01(flashTimer / Mathf.Max(0.001f, flashTotalDuration));
                }
                else
                {
                    flashTimer = 0f;
                    flashWeight = 0f;
                }
                needsApply = true;
            }

            if (needsApply)
            {
                ApplyDieVisual(
                    targetEmissionMultiplier,
                    activeFlashColor,
                    activeFlashEmission,
                    activeFlashBaseBoost,
                    flashWeight);
                materialDirty = false;
            }
        }

        // ------------------------------------------------------------------ Olay dinleyicileri

        private void SubscribeEvents()
        {
            if (subscribed || die == null) return;
            subscribed = true;

            die.Launched += OnLaunched;
            die.Impacted += OnImpacted;
            die.Resolved += OnResolved;
            die.ReturnStarted += OnReturnStarted;
            die.Caught += OnCaught;
            die.ComboTriggered += OnComboTriggered;
            die.Deflected += OnDeflected;
            die.Bounced += OnBounced;
        }

        private void UnsubscribeEvents()
        {
            if (!subscribed || die == null) return;
            subscribed = false;

            die.Launched -= OnLaunched;
            die.Impacted -= OnImpacted;
            die.Resolved -= OnResolved;
            die.ReturnStarted -= OnReturnStarted;
            die.Caught -= OnCaught;
            die.ComboTriggered -= OnComboTriggered;
            die.Deflected -= OnDeflected;
            die.Bounced -= OnBounced;
        }

        private void OnLaunched(bool isDashThrow)
        {
            RefreshRenderersIfNeeded();
            isDashThrowActive = isDashThrow;
            StopSpinRing();

            SpawnEffect(VfxType.Launch, transform.position, Quaternion.identity);

            if (IsometricCameraRig.Main != null)
            {
                float strength = isDashThrow ? dashLaunchShakeStrength : launchShakeStrength;
                float duration = isDashThrow ? dashLaunchShakeDuration : launchShakeDuration;
                IsometricCameraRig.Main.Shake(strength, duration);
            }

            isSpinning = false;
            spinElapsed = 0f;
            flashTimer = 0f;
            targetEmissionMultiplier = flightEmissionMultiplier;
            materialDirty = true;

            // Fırlatmada önceki konumdan çizgi çekmemesi için izi temizleyip aç
            SetTrailEmitting(true, true);
            ApplyDieVisual(targetEmissionMultiplier, Color.black, 0f, 1f, 0f);
            materialDirty = false;
        }

        private void OnImpacted(Vector3 point, bool isEnemy)
        {
            // Dönme sırasında uçuş izi kapanır; mevcut kuyruk doğal sönümlenir
            SetTrailEmitting(false, false);

            bool wasDashEnemyImpact = isEnemy && isDashThrowActive;
            isDashThrowActive = false;

            if (wasDashEnemyImpact)
            {
                SpawnEffect(VfxType.ImpactDash, point, Quaternion.identity);
                if (IsometricCameraRig.Main != null && dashImpactExtraShakeStrength > 0f && dashImpactExtraShakeDuration > 0f)
                {
                    IsometricCameraRig.Main.Shake(dashImpactExtraShakeStrength, dashImpactExtraShakeDuration);
                }
            }
            else
            {
                SpawnEffect(isEnemy ? VfxType.ImpactEnemy : VfxType.ImpactWall, point, Quaternion.identity);
            }

            isSpinning = true;
            spinElapsed = 0f;
            spinDuration = die != null ? Mathf.Max(0.05f, die.CurrentSpinDuration) : 0.8f;
            targetEmissionMultiplier = spinStartEmissionMultiplier;

            if (isEnemy && showSpinRing)
            {
                StartSpinRing();
            }
            else
            {
                StopSpinRing();
            }

            if (isEnemy)
            {
                TriggerFlash(impactFlashDuration, impactFlashColor, impactFlashEmission, impactFlashBaseBoost, true);
            }
            else
            {
                materialDirty = true;
            }
        }

        private void OnResolved(int roll, int faces, bool isCritical, Vector3 point)
        {
            isSpinning = false;
            StopSpinRing();
            targetEmissionMultiplier = spinPeakEmissionMultiplier;

            if (isCritical)
            {
                TriggerFlash(criticalFlashDuration, criticalFlashColor, criticalFlashEmission, criticalFlashBaseBoost, false);
                SpawnEffect(VfxType.ResolveCritical, point, Quaternion.identity);
            }
            else
            {
                TriggerFlash(resolveFlashDuration, resolveFlashColor, resolveFlashEmission, resolveFlashBaseBoost, false);
                SpawnEffect(VfxType.Resolve, point, Quaternion.identity);
            }

            // Yer halkası ayara bağlı; kapalıyken normal ve kritik halka hiç oluşturulmaz
            if (showResultRing) SpawnShockwave(point, isCritical);
        }

        private void OnReturnStarted()
        {
            isSpinning = false;
            isDashThrowActive = false;
            StopSpinRing();
            targetEmissionMultiplier = flightEmissionMultiplier;
            materialDirty = true;

            // Dönmeden dönüşe geçiyorsa temizleyip aç; ıskalayıp Outbound -> Returning olduysa sürekli devam etsin
            bool wasEmitting = flightTrail != null && flightTrail.emitting;
            SetTrailEmitting(true, !wasEmitting);
        }

        private void OnCaught()
        {
            isSpinning = false;
            isDashThrowActive = false;
            flashTimer = 0f;
            targetEmissionMultiplier = 1f;
            StopSpinRing();
            SetTrailEmitting(false, true);
            ApplyDieVisual(1f, Color.black, 0f, 1f, 0f);
            materialDirty = false;

            Vector3 catchPoint = die != null ? die.CatchPoint : transform.position;
            SpawnEffect(VfxType.Catch, catchPoint, Quaternion.identity);
        }

        private void OnDeflected(Vector3 point, Vector3 deflectDirection)
        {
            isDashThrowActive = false;
            StopSpinRing();

            Quaternion rot = deflectDirection.sqrMagnitude > 0.0001f
                ? Quaternion.LookRotation(deflectDirection.normalized, Vector3.up)
                : Quaternion.identity;
            SpawnEffect(VfxType.ShieldDeflect, point, rot);
        }

        private void OnBounced(Vector3 fromPosition, Vector3 toPosition)
        {
            if (vfxLibrary == null || !Application.isPlaying) return;
            VfxPool.Instance.SpawnLine(vfxLibrary, VfxType.RicochetTrail, fromPosition, toPosition);
        }

        private void OnComboTriggered(DiceComboType comboType, Vector3 center, IReadOnlyList<Vector3> diePositions)
        {
            if (vfxLibrary == null || !Application.isPlaying) return;

            float intensity = vfxLibrary.IntensityMultiplier;
            if (intensity <= 0.001f) return;

            Vector3 burstCenter = center + Vector3.up * comboCenterHeightOffset;
            VfxPool pool = VfxPool.Instance;

            switch (comboType)
            {
                case DiceComboType.Pair:
                    if (diePositions != null && diePositions.Count >= 2)
                    {
                        // İlk zar konumunda parlama + kıvılcım + ikinci zara ışık çizgisi; ikinci zar konumunda eşzamanlı parlama + kıvılcım
                        pool.SpawnLine(vfxLibrary, VfxType.ComboPair, diePositions[0], diePositions[1]);
                        pool.Spawn(vfxLibrary, VfxType.ComboPair, diePositions[1], Quaternion.identity);
                    }
                    else
                    {
                        pool.Spawn(vfxLibrary, VfxType.ComboPair, burstCenter, Quaternion.identity);
                    }
                    break;

                case DiceComboType.Straight:
                    if (diePositions != null && diePositions.Count >= 2)
                    {
                        // Zarlar arasında sırayla hızlı kıvılcım zinciri
                        for (int i = 0; i < diePositions.Count - 1; i++)
                        {
                            pool.ScheduleLine(
                                vfxLibrary,
                                VfxType.ComboStraightChain,
                                diePositions[i],
                                diePositions[i + 1],
                                i * straightChainStepDelay);
                        }
                    }
                    pool.ScheduleSpawn(vfxLibrary, VfxType.ComboStraight, burstCenter, Quaternion.identity, straightCenterBurstDelay);
                    break;

                case DiceComboType.Triple:
                    pool.Spawn(vfxLibrary, VfxType.ComboTriple, burstCenter, Quaternion.identity);
                    if (vfxLibrary.EnableTripleScreenFlash && vfxLibrary.TripleScreenFlashAlpha > 0.001f)
                    {
                        ScreenFlashOverlay.Instance.Flash(
                            vfxLibrary.TripleScreenFlashColor,
                            vfxLibrary.TripleScreenFlashAlpha,
                            vfxLibrary.TripleScreenFlashDuration,
                            intensity);
                    }
                    break;
            }
        }

        // ------------------------------------------------------------------ Yardımcılar

        private void SpawnEffect(VfxType type, Vector3 position, Quaternion rotation)
        {
            if (vfxLibrary == null || !Application.isPlaying) return;
            VfxPool.Instance.Spawn(vfxLibrary, type, position, rotation);
        }

        private void StartSpinRing()
        {
            if (vfxLibrary == null || !Application.isPlaying) return;
            StopSpinRing();

            Vector3 pos = transform.position;
            Vector3 ringPos = new Vector3(pos.x, pos.y + spinRingVerticalOffset, pos.z);
            activeSpinRing = VfxPool.Instance.SpawnLoop(vfxLibrary, VfxType.SpinRing, ringPos, Quaternion.identity);
        }

        private void StopSpinRing()
        {
            if (activeSpinRing == null) return;
            PooledVfx ring = activeSpinRing;
            activeSpinRing = null;

            if (ring.IsInUse && Application.isPlaying)
            {
                VfxPool.Instance.Return(ring);
            }
        }

        private void SpawnShockwave(Vector3 point, bool isCritical)
        {
            float intensity = vfxLibrary != null ? vfxLibrary.IntensityMultiplier : 1f;
            if (intensity <= 0.001f) return;

            float scaleFactor = Mathf.Lerp(0.6f, 1.4f, intensity * 0.5f);
            float radius = (isCritical ? criticalRingRadius : resolveRingRadius) * scaleFactor;
            float duration = isCritical ? criticalRingDuration : resolveRingDuration;
            float width = isCritical ? criticalRingWidth : resolveRingWidth;
            Color color = isCritical ? criticalRingColor : resolveRingColor;
            color.a = Mathf.Clamp01(color.a * Mathf.Clamp01(intensity));

            RingPulse.Spawn(point, radius, color, duration, width);
        }

        private void TriggerFlash(float duration, Color color, float emission, float baseBoost, bool holdFull)
        {
            flashTotalDuration = Mathf.Max(0.01f, duration);
            flashTimer = flashTotalDuration;
            activeFlashColor = color;
            activeFlashEmission = emission;
            activeFlashBaseBoost = baseBoost;
            activeFlashHoldFull = holdFull;
            materialDirty = true;
        }

        private void SetTrailEmitting(bool emitting, bool clearFirst)
        {
            if (flightTrail == null) return;
            if (clearFirst) flightTrail.Clear();
            flightTrail.emitting = emitting;
        }

        /// <summary>
        /// Yalnızca zar yüz sayısı değiştiğinde veya ilk kez çağrıldığında görsel altındaki MeshRenderer'ları önbelleğe alır.
        /// Update içinde asla çağrılmaz.
        /// </summary>
        private void RefreshRenderersIfNeeded()
        {
            if (die == null) return;

            bool needsRefresh = cachedFaces != die.Faces
                || cachedRenderers.Length == 0
                || cachedRenderers[0] == null
                || !cachedRenderers[0].gameObject.activeInHierarchy
                || !cachedRenderers[0].enabled;
            if (!needsRefresh) return;

            cachedFaces = die.Faces;
            Transform root = die.VisualRoot;
            cachedRenderers = root != null ? root.GetComponentsInChildren<MeshRenderer>(false) : System.Array.Empty<MeshRenderer>();
            cachedBaseColors = new Color[cachedRenderers.Length];

            for (int i = 0; i < cachedRenderers.Length; i++)
            {
                Material mat = cachedRenderers[i].sharedMaterial;
                if (mat != null && mat.HasProperty(BaseColorId)) cachedBaseColors[i] = mat.GetColor(BaseColorId);
                else cachedBaseColors[i] = Color.white;
            }
        }

        private void ApplyDieVisual(
            float emissionMultiplier,
            Color flashColor,
            float flashEmission,
            float flashBaseBoost,
            float flashWeight)
        {
            if (propertyBlock == null || cachedRenderers.Length == 0) return;

            DiceVisualLibrary visualLib = die != null ? die.VisualLibrary : null;
            float baseEmission = visualLib != null ? visualLib.EmissionIntensity : fallbackBaseEmission;
            float intensity = vfxLibrary != null ? vfxLibrary.IntensityMultiplier : 1f;
            float clampedIntensity = Mathf.Clamp(intensity, 0f, 2f);
            float effectiveMultiplier = Mathf.Lerp(1f, emissionMultiplier, clampedIntensity);
            float effectiveFlash = flashWeight * Mathf.Clamp01(clampedIntensity);

            Color steadyEmission = Color.white * (baseEmission * effectiveMultiplier);
            Color finalEmission = effectiveFlash > 0.001f
                ? Color.Lerp(steadyEmission, flashColor * (flashEmission * clampedIntensity), effectiveFlash)
                : steadyEmission;

            for (int i = 0; i < cachedRenderers.Length; i++)
            {
                MeshRenderer renderer = cachedRenderers[i];
                if (renderer == null) continue;

                Color baseColor = cachedBaseColors[i];
                Color finalBase = effectiveFlash > 0.001f
                    ? Color.Lerp(baseColor, flashColor * flashBaseBoost, effectiveFlash)
                    : baseColor;

                propertyBlock.Clear();
                propertyBlock.SetColor(BaseColorId, finalBase);
                propertyBlock.SetColor(EmissionColorId, finalEmission);
                renderer.SetPropertyBlock(propertyBlock);
            }
        }
    }
}
