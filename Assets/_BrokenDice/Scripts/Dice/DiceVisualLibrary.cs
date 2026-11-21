using System;
using System.Collections.Generic;
using UnityEngine;

namespace BrokenDice.Dice
{
    /// <summary>
    /// Tek bir zar türünün (d4, d6, d8, d10, d12, d20) görsel verileri:
    /// ölçeklenmiş model prefabı, normal ve çatlak materyalleri ile rakam yönleri.
    /// </summary>
    [Serializable]
    public class DiceVisualEntry
    {
        [SerializeField, Tooltip("Zarın yüz sayısı (4, 6, 8, 10, 12, 20).")]
        private int faces;

        [SerializeField, Tooltip("En büyük boyutu 0.45 ve merkezi pivotta olan zar model prefabı.")]
        private GameObject modelPrefab;

        [SerializeField, Tooltip("Normal zar materyali (URP/Lit).")]
        private Material material;

        [SerializeField, Tooltip("Çatlak zar materyali (koyu ve ışımasız).")]
        private Material crackedMaterial;

        [SerializeField, Tooltip("Her rakamın model yerel uzayındaki birim yönü (index = değer - 1).")]
        private Vector3[] faceDirections;

        [SerializeField, Tooltip("Her rakamın model yerel uzayındaki yukarı yönü (D6-D20 için dik gösterim; D4'te sıfır).")]
        private Vector3[] faceUpDirections;

        [SerializeField, Min(0f), Tooltip("Bu zar türü için ek boyut çarpanı (0 bırakılırsa 1 kabul edilir; D4 gibi küçük görünen zarlar büyütülebilir).")]
        private float sizeMultiplier = 1f;

        /// <summary>Zarın yüz sayısı.</summary>
        public int Faces => faces;

        /// <summary>Ölçeklenmiş ve pivota ortalanmış model prefabı.</summary>
        public GameObject ModelPrefab => modelPrefab;

        /// <summary>Normal zar materyali.</summary>
        public Material Material => material;

        /// <summary>Çatlak zar materyali (koyu ve sönük).</summary>
        public Material CrackedMaterial => crackedMaterial;

        /// <summary>Rakam yönleri dizisi (index = değer - 1, model yerel uzayında birim vektör).</summary>
        public Vector3[] FaceDirections => faceDirections;

        /// <summary>Rakamların yukarı yönleri dizisi (index = değer - 1; yoksa sıfır vektör).</summary>
        public Vector3[] FaceUpDirections => faceUpDirections;

        /// <summary>Bu zar türü için ek boyut çarpanı (0 veya daha küçükse 1 kabul edilir).</summary>
        public float SizeMultiplier => sizeMultiplier > 0f ? sizeMultiplier : 1f;

        public DiceVisualEntry()
        {
        }

        public DiceVisualEntry(
            int faces,
            GameObject modelPrefab,
            Material material,
            Material crackedMaterial,
            Vector3[] faceDirections,
            Vector3[] faceUpDirections,
            float sizeMultiplier = 1f)
        {
            this.faces = faces;
            this.modelPrefab = modelPrefab;
            this.material = material;
            this.crackedMaterial = crackedMaterial;
            this.faceDirections = faceDirections;
            this.faceUpDirections = faceUpDirections;
            this.sizeMultiplier = sizeMultiplier > 0f ? sizeMultiplier : 1f;
        }
    }

    /// <summary>
    /// Yüz sayısına göre zar modellerini, materyallerini ve her rakamın yerel yönünü tutan kütüphane.
    /// </summary>
    [CreateAssetMenu(fileName = "DiceVisualLibrary", menuName = "Broken Dice/Zar Görsel Kütüphanesi")]
    public class DiceVisualLibrary : ScriptableObject
    {
        [Header("Zar Görselleri")]
        [SerializeField, Tooltip("Yüz sayısına göre zar modeli, materyali ve rakam yönleri listesi.")]
        private List<DiceVisualEntry> entries = new List<DiceVisualEntry>();

        [Header("Boyut Ayarları")]
        [SerializeField, Min(0.01f), Tooltip("Tüm zar modellerine uygulanan genel görsel boyut çarpanı (çarpışma yarıçapını etkilemez).")]
        private float visualScale = 1.6f;

        [SerializeField, Min(0.01f), Tooltip("Yere düşen çatlak zar modellerine uygulanan görsel boyut çarpanı.")]
        private float crackedScale = 1.3f;

        [SerializeField, Min(0.01f), Tooltip("Sonuç kameraya gösterilirken zarın kısa süre büyüme çarpanı (sonuç bitince normale döner).")]
        private float resultScale = 1.15f;

        [Header("Materyal Ayarları")]
        [SerializeField, Min(0f), Tooltip("Altın rakamların ışıma şiddeti (Emission = BaseColor × şiddet).")]
        private float emissionIntensity = 0.35f;

        [SerializeField, Tooltip("Çatlak zarın koyulaştırma rengi.")]
        private Color crackedTint = new Color(0.36f, 0.30f, 0.30f, 1f);

        [SerializeField, Range(0f, 1f), Tooltip("Çatlak zarın parlaklık çarpanı (daha sönük görünüm).")]
        private float crackedSmoothness = 0.25f;

        /// <summary>Inspector'da boyut veya görsel ayarları değiştiğinde aktif zarlara haber verir.</summary>
        public event Action VisualSettingsChanged;

        /// <summary>Kütüphanedeki tüm zar kayıtları.</summary>
        public IReadOnlyList<DiceVisualEntry> Entries => entries;

        /// <summary>Genel zar görsel boyut çarpanı.</summary>
        public float VisualScale => visualScale > 0f ? visualScale : 1.6f;

        /// <summary>Yere düşen çatlak zar görsel boyut çarpanı.</summary>
        public float CrackedScale => crackedScale > 0f ? crackedScale : 1.3f;

        /// <summary>Sonuç gösterimi sırasında geçici büyüme çarpanı.</summary>
        public float ResultScale => resultScale > 0f ? resultScale : 1.15f;

        /// <summary>Altın rakam ışıma şiddeti.</summary>
        public float EmissionIntensity => emissionIntensity;

        /// <summary>Çatlak zar renk tonu.</summary>
        public Color CrackedTint => crackedTint;

        /// <summary>Çatlak zar parlaklık çarpanı.</summary>
        public float CrackedSmoothness => crackedSmoothness;

        /// <summary>Verilen yüz sayısı için normal (atılan) zar modelinin görsel ölçeğini döndürür.</summary>
        public float GetVisualScale(int faces)
        {
            float entryMultiplier = TryGetEntry(faces, out DiceVisualEntry entry) ? entry.SizeMultiplier : 1f;
            return VisualScale * entryMultiplier;
        }

        /// <summary>Verilen yüz sayısı için sonuç gösterimi sırasındaki görsel ölçeği döndürür.</summary>
        public float GetResultVisualScale(int faces)
        {
            return GetVisualScale(faces) * ResultScale;
        }

        /// <summary>Verilen yüz sayısı için yerdeki çatlak zar modelinin görsel ölçeğini döndürür.</summary>
        public float GetCrackedVisualScale(int faces)
        {
            float entryMultiplier = TryGetEntry(faces, out DiceVisualEntry entry) ? entry.SizeMultiplier : 1f;
            return CrackedScale * entryMultiplier;
        }

        private void OnValidate()
        {
            VisualSettingsChanged?.Invoke();
        }

        /// <summary>Verilen yüz sayısına ait görsel kaydını döndürür.</summary>
        public bool TryGetEntry(int faces, out DiceVisualEntry entry)
        {
            if (entries != null)
            {
                for (int i = 0; i < entries.Count; i++)
                {
                    DiceVisualEntry candidate = entries[i];
                    if (candidate != null && candidate.Faces == faces)
                    {
                        entry = candidate;
                        return true;
                    }
                }
            }

            entry = null;
            return false;
        }

        /// <summary>Verilen yüz sayısı ve rakam (1..N) için yerel birim yön vektörünü döndürür.</summary>
        public bool TryGetFaceDirection(int faces, int value, out Vector3 direction)
        {
            return TryGetFaceOrientation(faces, value, out direction, out _);
        }

        /// <summary>
        /// Verilen yüz sayısı ve rakam (1..N) için yerel birim yön vektörünü ve varsa yerel yukarı yönünü döndürür.
        /// </summary>
        public bool TryGetFaceOrientation(int faces, int value, out Vector3 direction, out Vector3 up)
        {
            direction = Vector3.zero;
            up = Vector3.zero;

            if (!TryGetEntry(faces, out DiceVisualEntry entry) || entry.FaceDirections == null) return false;

            int index = value - 1;
            if (index < 0 || index >= entry.FaceDirections.Length) return false;

            Vector3 rawDir = entry.FaceDirections[index];
            if (rawDir.sqrMagnitude < 0.0001f) return false;

            direction = rawDir.normalized;

            if (entry.FaceUpDirections != null && index < entry.FaceUpDirections.Length)
            {
                Vector3 rawUp = entry.FaceUpDirections[index];
                Vector3 projectedUp = Vector3.ProjectOnPlane(rawUp, direction);
                if (projectedUp.sqrMagnitude > 0.0001f) up = projectedUp.normalized;
            }

            return true;
        }

#if UNITY_EDITOR
        /// <summary>Editör kurulum betiği tarafından kayıtları günceller.</summary>
        public void SetEntries(List<DiceVisualEntry> newEntries)
        {
            entries = newEntries ?? new List<DiceVisualEntry>();
            UnityEditor.EditorUtility.SetDirty(this);
        }

        /// <summary>Inspector'daki ışıma ve çatlak ayarlarını mevcut materyallere uygular.</summary>
        [ContextMenu("Materyal Ayarlarını Uygula")]
        private void ApplyMaterialSettingsFromInspector()
        {
            if (entries == null) return;

            for (int i = 0; i < entries.Count; i++)
            {
                DiceVisualEntry e = entries[i];
                if (e == null) continue;

                if (e.Material != null && e.Material.HasProperty("_EmissionColor"))
                {
                    e.Material.EnableKeyword("_EMISSION");
                    e.Material.SetColor("_EmissionColor", Color.white * emissionIntensity);
                    UnityEditor.EditorUtility.SetDirty(e.Material);
                }

                if (e.CrackedMaterial != null)
                {
                    if (e.CrackedMaterial.HasProperty("_BaseColor")) e.CrackedMaterial.SetColor("_BaseColor", crackedTint);
                    if (e.CrackedMaterial.HasProperty("_Smoothness")) e.CrackedMaterial.SetFloat("_Smoothness", crackedSmoothness);
                    e.CrackedMaterial.DisableKeyword("_EMISSION");
                    if (e.CrackedMaterial.HasProperty("_EmissionColor")) e.CrackedMaterial.SetColor("_EmissionColor", Color.black);
                    UnityEditor.EditorUtility.SetDirty(e.CrackedMaterial);
                }
            }

            UnityEditor.AssetDatabase.SaveAssets();
        }
#endif
    }
}
