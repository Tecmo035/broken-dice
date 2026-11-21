using BrokenDice.Combat;
using UnityEngine;

namespace BrokenDice.Dice
{
    /// <summary>
    /// Oyuncu vurulunca yere düşen çatlak zar.
    /// Süresi dolmadan üstünden geçilirse zar geri gelir; dolarsa kaybolur. Yerdeki zar cana sayılmaz.
    /// </summary>
    public class CrackedDiePickup : MonoBehaviour
    {
        [SerializeField, Tooltip("Toplama mesafesi (yatay).")] private float pickupRadius = 1.3f;
        [SerializeField, Tooltip("Son kaç saniyede yanıp sönsün.")] private float blinkTime = 1f;
        [SerializeField, Tooltip("Fırlama süresi; bu sürede toplanamaz.")] private float flightTime = 0.45f;
        [SerializeField] private Transform visual;
        [SerializeField, Tooltip("Kütüphanede model yoksa gösterilecek yedek küp. Boşsa visual üzerindeki MeshRenderer kullanılır.")] private GameObject fallbackVisual;
        [SerializeField, Tooltip("Yüz sayısına göre zar modelleri ve çatlak materyalleri kütüphanesi.")] private DiceVisualLibrary visualLibrary;

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");
        private static MaterialPropertyBlock fallbackCrackedBlock;

        private DiceHand owner;
        private float lifetime;
        private float remaining;
        private bool finished;
        private Vector3 restPosition;
        private Vector3 startPosition;
        private float age;

        // Görsel model durumu
        private int faces = 6;
        private int appliedVisualFaces = -1;
        private GameObject activeVisualModel;
        private MeshRenderer legacyVisualRenderer;
        private Vector3 legacyVisualScale = Vector3.one;
        private bool visualCached;
        private DiceVisualLibrary subscribedLibrary;

        /// <summary>Kalan sürenin oranı (1 = yeni düştü, 0 = kayboluyor). HUD kullanır.</summary>
        public float Remaining01 => lifetime > 0f ? Mathf.Clamp01(remaining / lifetime) : 0f;

        /// <summary>Kalan bekleme süresi (sn).</summary>
        public float RemainingTime => remaining;

        /// <summary>Son saniye uyarısının başladığı eşik süresi (sn).</summary>
        public float BlinkTime => blinkTime;

        /// <summary>Zar fırlama kavisini bitirip yerde beklemeye geçti mi?</summary>
        public bool IsWaitingOnGround => !finished && age >= flightTime;

        /// <summary>Çatlayan zarın yüz sayısı (toplanınca aynı zar geri gelir).</summary>
        public int Faces
        {
            get => faces;
            private set
            {
                if (faces == value && appliedVisualFaces == value) return;
                faces = value;
                RefreshVisual();
            }
        }

        private void Awake()
        {
            RefreshVisual();
        }

        private void OnEnable()
        {
            SubscribeVisualLibrary();
            ApplyVisualScale();
        }

        private void OnDisable()
        {
            UnsubscribeVisualLibrary();
        }

        public void Init(DiceHand hand, Vector3 from, Vector3 to, float duration, int faces = 6)
        {
            owner = hand;
            Faces = faces;
            lifetime = remaining = duration;
            startPosition = from;
            restPosition = FindGround(to);
            transform.position = from;
            age = 0f;
        }

        /// <summary>Yüz sayısına göre visual altındaki çatlak zar modelini günceller; kütüphanede yoksa yedek küp kalır.</summary>
        private void RefreshVisual()
        {
            appliedVisualFaces = faces;
            if (isActiveAndEnabled) SubscribeVisualLibrary();
            if (visual == null) return;

            if (!visualCached)
            {
                visualCached = true;
                legacyVisualRenderer = visual.GetComponent<MeshRenderer>();
                legacyVisualScale = visual.localScale;
            }

            if (activeVisualModel != null)
            {
                if (Application.isPlaying) Destroy(activeVisualModel);
                else DestroyImmediate(activeVisualModel);
                activeVisualModel = null;
            }

            if (visualLibrary != null && visualLibrary.TryGetEntry(faces, out DiceVisualEntry entry) && entry.ModelPrefab != null)
            {
                if (fallbackVisual != null) fallbackVisual.SetActive(false);
                if (legacyVisualRenderer != null)
                {
                    legacyVisualRenderer.enabled = false;
                    visual.localScale = Vector3.one;
                }

                activeVisualModel = Instantiate(entry.ModelPrefab, visual, false);
                activeVisualModel.transform.localPosition = Vector3.zero;
                activeVisualModel.transform.localRotation = Quaternion.identity;
                ApplyVisualScale();

                ApplyCrackedAppearance(activeVisualModel, entry);
            }
            else
            {
                if (fallbackVisual != null) fallbackVisual.SetActive(true);
                if (legacyVisualRenderer != null)
                {
                    legacyVisualRenderer.enabled = true;
                    visual.localScale = legacyVisualScale;
                }
            }
        }

        /// <summary>Kütüphanedeki çatlak zar boyut çarpanını aktif modelin yerel ölçeğine uygular.</summary>
        private void ApplyVisualScale()
        {
            if (activeVisualModel == null) return;

            float scale = visualLibrary != null ? visualLibrary.GetCrackedVisualScale(faces) : 1f;
            activeVisualModel.transform.localScale = Vector3.one * scale;
        }

        private void SubscribeVisualLibrary()
        {
            if (subscribedLibrary == visualLibrary) return;
            UnsubscribeVisualLibrary();
            if (visualLibrary != null)
            {
                visualLibrary.VisualSettingsChanged += OnVisualSettingsChanged;
                subscribedLibrary = visualLibrary;
            }
        }

        private void UnsubscribeVisualLibrary()
        {
            if (subscribedLibrary != null)
            {
                subscribedLibrary.VisualSettingsChanged -= OnVisualSettingsChanged;
                subscribedLibrary = null;
            }
        }

        private void OnVisualSettingsChanged()
        {
            ApplyVisualScale();
        }

        private void ApplyCrackedAppearance(GameObject model, DiceVisualEntry entry)
        {
            MeshRenderer[] renderers = model.GetComponentsInChildren<MeshRenderer>(true);
            if (entry.CrackedMaterial != null)
            {
                for (int i = 0; i < renderers.Length; i++) renderers[i].sharedMaterial = entry.CrackedMaterial;
                return;
            }

            // Çatlak materyal atanmamışsa normal materyali koyulaştırıp ışımasını kapat
            if (fallbackCrackedBlock == null) fallbackCrackedBlock = new MaterialPropertyBlock();
            fallbackCrackedBlock.Clear();
            fallbackCrackedBlock.SetColor(BaseColorId, visualLibrary.CrackedTint);
            fallbackCrackedBlock.SetColor(EmissionColorId, Color.black);

            for (int i = 0; i < renderers.Length; i++)
            {
                if (entry.Material != null) renderers[i].sharedMaterial = entry.Material;
                renderers[i].SetPropertyBlock(fallbackCrackedBlock);
            }
        }

        private void Update()
        {
            if (finished) return;

            age += Time.deltaTime;

            // Önce kavis çizerek düşeceği yere uçar; uçarken toplanamaz ve süresi işlemez
            if (age < flightTime)
            {
                float t = age / flightTime;
                Vector3 p = Vector3.Lerp(startPosition, restPosition, t);
                p.y += Mathf.Sin(t * Mathf.PI) * 1.5f;
                transform.position = p;
                if (visual != null) visual.Rotate(540f * Time.deltaTime, 360f * Time.deltaTime, 0f, Space.Self);
                return;
            }
            transform.position = restPosition;

            remaining -= Time.deltaTime;

            // Hafif süzülme ve son saniyede yanıp sönme
            if (visual != null)
            {
                visual.position = restPosition + Vector3.up * (Mathf.Sin(Time.time * 4f) * 0.05f);
                visual.gameObject.SetActive(remaining > blinkTime || Mathf.Repeat(Time.time * 10f, 1f) > 0.4f);
            }

            if (owner != null && owner.IsAlive)
            {
                Vector3 a = owner.transform.position; a.y = 0f;
                Vector3 b = restPosition; b.y = 0f;
                if (Vector3.Distance(a, b) <= pickupRadius)
                {
                    finished = true;
                    owner.RestoreFromPickup(this);
                    Destroy(gameObject);
                    return;
                }
            }

            if (remaining <= 0f)
            {
                finished = true;
                if (owner != null) owner.PickupExpired(this);
                Destroy(gameObject);
            }
        }

        /// <summary>Zarın düşeceği zemin noktasını bulur (düşman ve oyuncu collider'larını yok sayar).</summary>
        private static Vector3 FindGround(Vector3 position)
        {
            RaycastHit[] hits = Physics.RaycastAll(position + Vector3.up * 2f, Vector3.down, 10f, ~0, QueryTriggerInteraction.Ignore);
            float bestDistance = float.MaxValue;
            float groundY = 0f;

            foreach (RaycastHit hit in hits)
            {
                if (hit.collider is CharacterController) continue;
                if (hit.collider.GetComponentInParent<IDamageable>() != null) continue;
                if (hit.distance < bestDistance)
                {
                    bestDistance = hit.distance;
                    groundY = hit.point.y;
                }
            }

            return new Vector3(position.x, groundY + 0.2f, position.z);
        }
    }
}
