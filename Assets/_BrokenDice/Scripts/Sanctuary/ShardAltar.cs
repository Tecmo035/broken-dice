using System.Collections;
using System.Collections.Generic;
using BrokenDice.CameraSystem;
using BrokenDice.Core;
using BrokenDice.Dungeons;
using BrokenDice.VFX;
using UnityEngine;

namespace BrokenDice.Sanctuary
{
    /// <summary>
    /// Parça Sunağı: Tanrının Zarı'nın etrafında her diyar için bir parça yuvası.
    /// Yuva sayısı WorldCatalog.themes'ten okunur (sabit yazılmaz).
    /// Parçası alınmış diyarın yuvasında parça durur ve altın parlar; alınmamışsa yuva boş ve sönüktür.
    /// Yeni alınan parça Sığınak'a ilk dönüşte yuvasına süzülerek oturur ve parlama efekti oynar (her parça için bir kez, kaydedilir).
    /// Görseller şimdilik gri kutu; model gelince shardPrefab alanına takılabilir.
    /// </summary>
    public class ShardAltar : MonoBehaviour
    {
        private class Slot
        {
            public int realmIndex;
            public Transform root;
            public Transform shard;
            public Light glow;
            public Renderer socket;
            public bool filled;
        }

        [Header("Yerleşim")]
        [SerializeField, Tooltip("Yuvaların sunak merkezine uzaklığı.")] private float slotRadius = 2.6f;
        [SerializeField, Tooltip("İlk yuvanın açısı (derece, 0 = kuzey).")] private float startAngle = -90f;
        [SerializeField, Tooltip("Yuvalar arasındaki açı (derece). 0 ise yuvalar çembere eşit dağılır.")] private float angleStep = 0f;
        [SerializeField, Tooltip("Parçanın yuvanın üstündeki yüksekliği.")] private float shardHeight = 1.25f;
        [SerializeField, Tooltip("Parçanın boyutu.")] private Vector3 shardScale = new Vector3(0.35f, 0.6f, 0.35f);

        [Header("Görsel (boşsa gri kutu)")]
        [SerializeField, Tooltip("İsteğe bağlı parça modeli. Boşsa basit geometri kullanılır.")] private GameObject shardPrefab;
        [SerializeField, Tooltip("İsteğe bağlı yuva modeli. Adı \"_Kakma\" ile biten parçasının malzemesi dolu/boş duruma göre değişir; boşsa silindir kullanılır.")] private GameObject socketPrefab;
        [SerializeField, Tooltip("Yuva kaidesinin malzemesi.")] private Material socketMaterial;
        [SerializeField, Tooltip("Dolu yuvadaki parçanın malzemesi (altın, ışık saçan).")] private Material shardMaterial;
        [SerializeField, Tooltip("Boş yuvanın sönük malzemesi.")] private Material emptyMaterial;
        [SerializeField, Tooltip("Parlama efekti için efekt kütüphanesi (boşsa sadece ışık parlar).")] private VfxLibrary vfxLibrary;
        [SerializeField] private Color glowColor = new Color(1f, 0.78f, 0.3f);
        [SerializeField, Tooltip("Dolu yuvanın ışık şiddeti.")] private float glowIntensity = 2.2f;
        [SerializeField] private float glowRange = 3f;
        [SerializeField, Tooltip("Parlamanın nabız hızı.")] private float pulseSpeed = 2f;
        [SerializeField, Tooltip("Parçanın kendi etrafında dönme hızı (derece/sn).")] private float spinSpeed = 35f;

        [Header("Yerine oturma animasyonu")]
        [SerializeField, Tooltip("Sahne açıldıktan sonra animasyonun başlamasından önceki bekleme (sn).")] private float placeDelay = 1.2f;
        [SerializeField, Tooltip("Parçanın süzülme süresi (sn).")] private float placeDuration = 2.2f;
        [SerializeField, Tooltip("Parçanın süzülmeye başladığı yükseklik (sunak merkezinin üstü).")] private float placeStartHeight = 4.5f;
        [SerializeField, Tooltip("Oturma anındaki ışık patlamasının şiddeti.")] private float burstIntensity = 9f;
        [SerializeField] private float burstDuration = 0.6f;
        [SerializeField, Tooltip("Animasyon sırasında kamera sunağa odaklansın mı?")] private bool focusCamera = true;
        [SerializeField] private float cameraFocusSmooth = 0.5f;

        public static ShardAltar Instance { get; private set; }

        /// <summary>Şu an bir parça yerine oturuyor mu?</summary>
        public bool IsPlacing => placing;

        private readonly List<Slot> slots = new List<Slot>();
        private bool placing;
        private Transform focusPoint;
        private Coroutine placeRoutine;

        private void Awake() => Instance = this;

        private void OnEnable() => GameProgress.Changed += OnProgressChanged;

        private void OnDisable()
        {
            GameProgress.Changed -= OnProgressChanged;
            if (placing && IsometricCameraRig.Main != null) IsometricCameraRig.Main.ClearFocus();
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private void Start()
        {
            BuildSlots();
            RefreshSlots();
            placeRoutine = StartCoroutine(PlacePending(placeDelay));
        }

        private void Update()
        {
            // Dolu yuvalar yavaşça döner ve nabız gibi parlar
            float pulse = 0.75f + 0.25f * Mathf.Sin(Time.time * pulseSpeed);
            for (int i = 0; i < slots.Count; i++)
            {
                Slot s = slots[i];
                if (!s.filled || s.shard == null) continue;
                s.shard.Rotate(0f, spinSpeed * Time.deltaTime, 0f, Space.World);
                if (s.glow != null && !placing) s.glow.intensity = glowIntensity * pulse;
            }
        }

        // ---------------------------------------------------------------- Kurulum

        private void BuildSlots()
        {
            WorldCatalog catalog = WorldCatalog.Instance;
            if (catalog == null || catalog.themes == null || catalog.themes.Length == 0)
            {
                Debug.LogWarning("[Broken Dice] ShardAltar: Dünya kataloğunda tema yok, parça yuvası kurulmadı.", this);
                return;
            }

            focusPoint = new GameObject("AltarFocus").transform;
            focusPoint.SetParent(transform, false);
            focusPoint.localPosition = new Vector3(0f, 1f, 0f);

            // Her farklı diyar için bir yuva (temalar sırayla dönse de aynı diyar iki kez yuva almaz)
            List<RealmDefinition> realms = new List<RealmDefinition>();
            foreach (RealmDefinition r in catalog.themes)
            {
                if (r == null) continue;
                bool dup = false;
                foreach (RealmDefinition x in realms) if (x.realmIndex == r.realmIndex) dup = true;
                if (!dup) realms.Add(r);
            }

            float step = angleStep > 0.01f ? angleStep : 360f / Mathf.Max(1, realms.Count);
            // Az yuva varsa (ör. 2) oyuncuya bakan tarafta toplansın: ortalanmış yay
            float first = startAngle - step * (realms.Count - 1) * 0.5f;
            if (angleStep <= 0.01f) first = startAngle;

            for (int i = 0; i < realms.Count; i++)
            {
                float angle = (first + step * i) * Mathf.Deg2Rad;
                Vector3 local = new Vector3(Mathf.Sin(angle), 0f, Mathf.Cos(angle)) * slotRadius;
                slots.Add(CreateSlot(realms[i], local));
            }
        }

        private Slot CreateSlot(RealmDefinition realm, Vector3 localPosition)
        {
            Slot s = new Slot { realmIndex = realm.realmIndex };
            s.root = new GameObject($"ShardSlot_{realm.realmIndex}_{realm.displayName}").transform;
            s.root.SetParent(transform, false);
            s.root.localPosition = localPosition;

            // Kaide (çarpışmasız, oyuncu sunağın kendi kaidesine çarpar)
            if (socketPrefab != null)
            {
                GameObject model = Instantiate(socketPrefab, s.root);
                model.name = "Socket";
                model.transform.localPosition = Vector3.zero;
                foreach (Collider c in model.GetComponentsInChildren<Collider>()) Destroy(c);
                // Durumu gösteren parça: kakma; yoksa ilk renderer
                foreach (Renderer r in model.GetComponentsInChildren<Renderer>())
                    if (r.name.EndsWith("_Kakma")) s.socket = r;
                if (s.socket == null) s.socket = model.GetComponentInChildren<Renderer>();
            }
            else
            {
                GameObject socket = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                socket.name = "Socket";
                Destroy(socket.GetComponent<Collider>());
                socket.transform.SetParent(s.root, false);
                socket.transform.localPosition = new Vector3(0f, 0.4f, 0f);
                socket.transform.localScale = new Vector3(0.7f, 0.4f, 0.7f);
                s.socket = socket.GetComponent<Renderer>();
            }
            if (socketMaterial != null && s.socket != null) s.socket.sharedMaterial = socketMaterial;

            // Parça
            GameObject shard;
            if (shardPrefab != null)
            {
                shard = Instantiate(shardPrefab, s.root);
            }
            else
            {
                // Gri kutu: uzun, eğik bir kristal parçası
                shard = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Destroy(shard.GetComponent<Collider>());
                shard.transform.SetParent(s.root, false);
                shard.transform.localScale = shardScale;
                shard.transform.localRotation = Quaternion.Euler(18f, 45f, 12f);
            }
            shard.name = "Shard";
            shard.transform.localPosition = new Vector3(0f, shardHeight, 0f);
            s.shard = shard.transform;

            // Işık
            GameObject lightObj = new GameObject("Glow");
            lightObj.transform.SetParent(s.root, false);
            lightObj.transform.localPosition = new Vector3(0f, shardHeight + 0.3f, 0f);
            s.glow = lightObj.AddComponent<Light>();
            s.glow.type = LightType.Point;
            s.glow.color = glowColor;
            s.glow.range = glowRange;
            s.glow.shadows = LightShadows.None;
            return s;
        }

        /// <summary>Yuvaları kayda göre gösterir. Animasyonu bekleyen parçalar henüz yerinde görünmez.</summary>
        private void RefreshSlots()
        {
            foreach (Slot s in slots)
            {
                bool owned = GameProgress.Shards.Contains(s.realmIndex);
                bool placed = GameProgress.PlacedShards.Contains(s.realmIndex);
                SetFilled(s, owned && placed);
            }
        }

        private void SetFilled(Slot s, bool filled)
        {
            s.filled = filled;
            if (s.shard != null)
            {
                s.shard.gameObject.SetActive(filled);
                s.shard.localPosition = new Vector3(0f, shardHeight, 0f);
                ApplyShardMaterial(s.shard, shardMaterial);
            }
            if (s.socket != null)
            {
                Material m = filled ? (socketMaterial != null ? socketMaterial : shardMaterial) : emptyMaterial;
                if (m != null) s.socket.sharedMaterial = m;
            }
            if (s.glow != null)
            {
                s.glow.enabled = filled;
                s.glow.intensity = glowIntensity;
            }
        }

        private static void ApplyShardMaterial(Transform shard, Material material)
        {
            if (material == null) return;
            foreach (Renderer r in shard.GetComponentsInChildren<Renderer>(true)) r.sharedMaterial = material;
        }

        // ---------------------------------------------------------------- Yerine oturma

        private void OnProgressChanged()
        {
            // Geliştirici panelinden parça verilip alınınca: kaldırılanlar söner, yeniler animasyonla oturur
            if (slots.Count == 0) return;
            foreach (Slot s in slots)
            {
                if (s.filled && !GameProgress.Shards.Contains(s.realmIndex)) SetFilled(s, false);
            }
            if (!placing && HasPending() && isActiveAndEnabled) placeRoutine = StartCoroutine(PlacePending(0.2f));
        }

        private bool HasPending()
        {
            foreach (Slot s in slots)
            {
                if (GameProgress.Shards.Contains(s.realmIndex) && !GameProgress.PlacedShards.Contains(s.realmIndex)) return true;
            }
            return false;
        }

        private IEnumerator PlacePending(float delay)
        {
            if (!HasPending()) yield break;
            placing = true;
            yield return new WaitForSeconds(delay);

            IsometricCameraRig rig = IsometricCameraRig.Main;
            if (focusCamera && rig != null && focusPoint != null) rig.SetFocus(focusPoint, cameraFocusSmooth, -1f);

            foreach (Slot s in slots)
            {
                if (!GameProgress.Shards.Contains(s.realmIndex) || GameProgress.PlacedShards.Contains(s.realmIndex)) continue;
                yield return PlaceOne(s);
                // Her parça için bir kez: hemen kaydedilir
                GameProgress.MarkShardPlaced(s.realmIndex);
                SaveSystem.Save();
                yield return new WaitForSeconds(0.4f);
            }

            if (focusCamera && rig != null && !DemoEndSequence.IsRunning) rig.ClearFocus();
            placing = false;
            placeRoutine = null;
        }

        private IEnumerator PlaceOne(Slot s)
        {
            if (s.shard == null) yield break;
            s.shard.gameObject.SetActive(true);
            ApplyShardMaterial(s.shard, shardMaterial);
            if (s.glow != null) { s.glow.enabled = true; s.glow.intensity = glowIntensity * 0.4f; }

            Vector3 start = transform.position + Vector3.up * placeStartHeight;
            Vector3 end = s.root.TransformPoint(new Vector3(0f, shardHeight, 0f));
            float t = 0f;
            while (t < placeDuration)
            {
                t += Time.deltaTime;
                float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / placeDuration));
                // Hafif yay: önce dışa doğru süzülür, sonra yuvaya iner
                Vector3 p = Vector3.Lerp(start, end, k) + Vector3.up * Mathf.Sin(k * Mathf.PI) * 0.8f;
                s.shard.position = p;
                s.shard.Rotate(0f, spinSpeed * 4f * Time.deltaTime, 0f, Space.World);
                if (s.glow != null) s.glow.transform.position = p + Vector3.up * 0.3f;
                yield return null;
            }
            s.shard.position = end;
            if (s.glow != null) s.glow.transform.localPosition = new Vector3(0f, shardHeight + 0.3f, 0f);
            SetFilled(s, true);
            BrokenDice.Audio.SoundManager.Play(BrokenDice.Audio.SoundId.ParcaYerlesme, end);

            // Parlama: efekt + ışık patlaması + kamera sarsıntısı + titreşim
            if (vfxLibrary != null) VfxPool.Instance.Spawn(vfxLibrary, VfxType.ResolveCritical, end, Quaternion.identity);
            if (IsometricCameraRig.Main != null) IsometricCameraRig.Main.Shake(0.15f, 0.3f);
            Haptics.Play(0.4f, 0.8f, 0.25f);

            float b = 0f;
            while (b < burstDuration && s.glow != null)
            {
                b += Time.deltaTime;
                s.glow.intensity = Mathf.Lerp(burstIntensity, glowIntensity, b / burstDuration);
                yield return null;
            }
        }
    }
}
