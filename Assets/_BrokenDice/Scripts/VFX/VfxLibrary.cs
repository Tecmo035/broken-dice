using System;
using UnityEngine;

namespace BrokenDice.VFX
{
    /// <summary>Zar döngüsünde oynatılan görsel efekt türleri.</summary>
    public enum VfxType
    {
        Launch = 0,
        ImpactEnemy = 1,
        ImpactWall = 2,
        Resolve = 3,
        ResolveCritical = 4,
        Catch = 5,
    }

    /// <summary>Tek bir görsel efektin prefab, renk, boyut ve süre ayarları.</summary>
    [Serializable]
    public class VfxEntry
    {
        [SerializeField, Tooltip("Oynatılacak parçacık efekti prefabı (PooledVfx bileşeni içerir).")]
        private GameObject prefab;

        [SerializeField, Tooltip("Efektin ana renk tonu (oyuncu efektleri için altın #F2C24F civarı).")]
        private Color color = new Color(0.95f, 0.76f, 0.31f, 1f);

        [SerializeField, Min(0.05f), Tooltip("Efektin genel boyut çarpanı.")]
        private float scale = 1f;

        [SerializeField, Min(0.05f), Tooltip("Efektin yaşam ve havuza dönüş süresi (sn).")]
        private float duration = 0.5f;

        /// <summary>Efekt prefabı.</summary>
        public GameObject Prefab => prefab;

        /// <summary>Efekt rengi.</summary>
        public Color Color => color;

        /// <summary>Efekt boyut çarpanı.</summary>
        public float Scale => scale > 0.01f ? scale : 1f;

        /// <summary>Efekt süresi (sn).</summary>
        public float Duration => duration > 0.01f ? duration : 0.5f;

        public VfxEntry()
        {
        }

        public VfxEntry(GameObject prefab, Color color, float scale, float duration)
        {
            this.prefab = prefab;
            this.color = color;
            this.scale = Mathf.Max(0.05f, scale);
            this.duration = Mathf.Max(0.05f, duration);
        }

#if UNITY_EDITOR
        /// <summary>Editör kurulum aracının sadece prefab referansını güncellemesini sağlar.</summary>
        public void SetPrefab(GameObject newPrefab)
        {
            prefab = newPrefab;
        }
#endif
    }

    /// <summary>
    /// Zar efektlerinin (fırlatma, çarpma, sonuç, kritik, yakalama) prefab ve görünüm ayarlarını tutar.
    /// Play Mode sırasında Inspector'dan yapılan değişiklikler bir sonraki efektte doğrudan yansır.
    /// </summary>
    [CreateAssetMenu(fileName = "VfxLibrary", menuName = "Broken Dice/Efekt Kütüphanesi")]
    public class VfxLibrary : ScriptableObject
    {
        /// <summary>Kütüphanedeki toplam efekt türü sayısı.</summary>
        public const int EffectCount = 6;

        [Header("Genel")]
        [SerializeField, Range(0f, 2f), Tooltip("Tüm efektlerin yoğunluk, boyut ve parlaklık çarpanı (0 = kapalı, 1 = normal, 2 = güçlü).")]
        private float intensityMultiplier = 1f;

        [Header("Zar Efektleri")]
        [SerializeField, Tooltip("Fırlatma anında zarın çıktığı noktadaki küçük altın kıvılcım patlaması.")]
        private VfxEntry launch = new VfxEntry(null, new Color(0.95f, 0.76f, 0.31f, 1f), 1f, 0.38f);

        [SerializeField, Tooltip("Düşmana çarpma anındaki altın kıvılcım ve toz patlaması.")]
        private VfxEntry impactEnemy = new VfxEntry(null, new Color(0.95f, 0.76f, 0.31f, 1f), 1f, 0.5f);

        [SerializeField, Tooltip("Duvara çarpma anındaki daha küçük ve gri kıvılcım.")]
        private VfxEntry impactWall = new VfxEntry(null, new Color(0.72f, 0.76f, 0.82f, 1f), 0.85f, 0.35f);

        [SerializeField, Tooltip("Normal zar sonucunda oluşan altın patlama.")]
        private VfxEntry resolve = new VfxEntry(null, new Color(0.95f, 0.76f, 0.31f, 1f), 1f, 0.48f);

        [SerializeField, Tooltip("Kritik sonuçta oluşan büyük altın patlama, yukarı ışık sütunu ve kıvılcım yağmuru.")]
        private VfxEntry resolveCritical = new VfxEntry(null, new Color(1f, 0.90f, 0.55f, 1f), 1.15f, 0.8f);

        [SerializeField, Tooltip("Zar yakalandığında oyuncunun elindeki küçük altın parlama.")]
        private VfxEntry catchEffect = new VfxEntry(null, new Color(0.95f, 0.76f, 0.31f, 1f), 0.9f, 0.35f);

        /// <summary>Genel yoğunluk çarpanı (0–2).</summary>
        public float IntensityMultiplier => Mathf.Clamp(intensityMultiplier, 0f, 2f);

        /// <summary>Fırlatma efekti kaydı.</summary>
        public VfxEntry Launch => launch;

        /// <summary>Düşmana çarpma efekti kaydı.</summary>
        public VfxEntry ImpactEnemy => impactEnemy;

        /// <summary>Duvara çarpma efekti kaydı.</summary>
        public VfxEntry ImpactWall => impactWall;

        /// <summary>Normal sonuç efekti kaydı.</summary>
        public VfxEntry Resolve => resolve;

        /// <summary>Kritik sonuç efekti kaydı.</summary>
        public VfxEntry ResolveCritical => resolveCritical;

        /// <summary>Yakalama efekti kaydı.</summary>
        public VfxEntry Catch => catchEffect;

        /// <summary>Verilen efekt türüne ait kaydı döndürür.</summary>
        public VfxEntry GetEntry(VfxType type)
        {
            switch (type)
            {
                case VfxType.Launch: return launch;
                case VfxType.ImpactEnemy: return impactEnemy;
                case VfxType.ImpactWall: return impactWall;
                case VfxType.Resolve: return resolve;
                case VfxType.ResolveCritical: return resolveCritical;
                case VfxType.Catch: return catchEffect;
                default: return null;
            }
        }

        /// <summary>Efekt kaydı mevcut ve prefabı atanmışsa true döndürür.</summary>
        public bool TryGetEntry(VfxType type, out VfxEntry entry)
        {
            entry = GetEntry(type);
            return entry != null && entry.Prefab != null;
        }

        /// <summary>6 efektin tamamının prefabının atanmış olup olmadığını döndürür.</summary>
        public bool HasAllEffectsAssigned()
        {
            return TryGetEntry(VfxType.Launch, out _)
                && TryGetEntry(VfxType.ImpactEnemy, out _)
                && TryGetEntry(VfxType.ImpactWall, out _)
                && TryGetEntry(VfxType.Resolve, out _)
                && TryGetEntry(VfxType.ResolveCritical, out _)
                && TryGetEntry(VfxType.Catch, out _);
        }

#if UNITY_EDITOR
        /// <summary>Editör kurulum aracının tüm efekt kayıtlarını atamasını sağlar.</summary>
        public void SetEntries(
            VfxEntry launchEntry,
            VfxEntry impactEnemyEntry,
            VfxEntry impactWallEntry,
            VfxEntry resolveEntry,
            VfxEntry resolveCriticalEntry,
            VfxEntry catchEntry)
        {
            launch = launchEntry;
            impactEnemy = impactEnemyEntry;
            impactWall = impactWallEntry;
            resolve = resolveEntry;
            resolveCritical = resolveCriticalEntry;
            catchEffect = catchEntry;
            UnityEditor.EditorUtility.SetDirty(this);
        }
#endif
    }
}
