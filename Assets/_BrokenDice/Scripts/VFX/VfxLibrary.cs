using System;
using UnityEngine;

namespace BrokenDice.VFX
{
    /// <summary>Zar döngüsü, kombo, çatlama ve sekme için oynatılan görsel efekt türleri.</summary>
    public enum VfxType
    {
        Launch = 0,
        ImpactEnemy = 1,
        ImpactWall = 2,
        Resolve = 3,
        ResolveCritical = 4,
        Catch = 5,
        ImpactDash = 6,
        ComboPair = 7,
        ComboStraight = 8,
        ComboStraightChain = 9,
        ComboTriple = 10,
        DieCracked = 11,
        CrackedDiePulse = 12,
        CrackedPickupRestored = 13,
        CrackedPickupExpired = 14,
        ShieldDeflect = 15,
        RicochetTrail = 16,
        SpinRing = 17,
    }

    /// <summary>Tek bir görsel efektin prefab, renk, boyut ve süre ayarları.</summary>
    [Serializable]
    public class VfxEntry
    {
        [SerializeField, Tooltip("Oynatılacak parçacık efekti prefabı (PooledVfx bileşeni içerir).")]
        private GameObject prefab;

        [SerializeField, Tooltip("Efektin ana renk tonu (oyuncu efektleri için altın #F2C24F, çatlama için kızıl #A3122A).")]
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
    /// Tüm zar efektlerinin (1. ve 2. faz) prefab, renk, boyut, süre ve genel yoğunluk ayarlarını tutar.
    /// Play Mode sırasında Inspector'dan yapılan değişiklikler bir sonraki efektte doğrudan yansır.
    /// </summary>
    [CreateAssetMenu(fileName = "VfxLibrary", menuName = "Broken Dice/Efekt Kütüphanesi")]
    public class VfxLibrary : ScriptableObject
    {
        /// <summary>Kütüphanedeki toplam efekt türü sayısı.</summary>
        public const int EffectCount = 18;

        [Header("Genel")]
        [SerializeField, Range(0f, 2f), Tooltip("Tüm efektlerin yoğunluk, boyut ve parlaklık çarpanı (0 = kapalı, 1 = normal, 2 = güçlü).")]
        private float intensityMultiplier = 1f;

        [Header("Faz 1 — Temel Zar Efektleri")]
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

        [Header("Faz 2 — Kombo Efektleri")]
        [SerializeField, Tooltip("ÇİFT: iki zar konumunda eşzamanlı altın parlama, kısa ışık çizgisi ve kıvılcım patlaması.")]
        private VfxEntry comboPair = new VfxEntry(null, new Color(0.98f, 0.82f, 0.38f, 1f), 1.05f, 0.48f);

        [SerializeField, Tooltip("SERİ: merkezde orta altın patlama.")]
        private VfxEntry comboStraight = new VfxEntry(null, new Color(1f, 0.86f, 0.44f, 1f), 1.15f, 0.58f);

        [SerializeField, Tooltip("SERİ: zarlar arasında sırayla akan hızlı kıvılcım zinciri.")]
        private VfxEntry comboStraightChain = new VfxEntry(null, new Color(1f, 0.90f, 0.52f, 1f), 1f, 0.22f);

        [SerializeField, Tooltip("ÜÇLÜ: merkezde büyük altın-beyaz patlama, yukarı ışık sütunu ve yere yayılan kıvılcım yağmuru.")]
        private VfxEntry comboTriple = new VfxEntry(null, new Color(1f, 0.95f, 0.74f, 1f), 1.35f, 0.95f);

        [Header("Faz 2 — Üçlü Kombo Ekran Parlaması")]
        [SerializeField, Tooltip("ÜÇLÜ kombo anında çok kısa tam ekran parlama oynatılsın mı?")]
        private bool enableTripleScreenFlash = true;

        [SerializeField, Range(0f, 0.5f), Tooltip("ÜÇLÜ ekran parlamasının en yüksek şeffaflık (alfa) değeri.")]
        private float tripleScreenFlashAlpha = 0.16f;

        [SerializeField, Min(0.02f), Tooltip("ÜÇLÜ ekran parlamasının süresi (sn, ağır çekimden bağımsız).")]
        private float tripleScreenFlashDuration = 0.14f;

        [SerializeField, Tooltip("ÜÇLÜ tam ekran parlamasının rengi.")]
        private Color tripleScreenFlashColor = new Color(1f, 0.95f, 0.76f, 1f);

        [Header("Faz 2 — Çatlama ve Yerdeki Çatlak Zar")]
        [SerializeField, Tooltip("Zar çatlaması: kızıl parlama, 8–12 kemik parçası ve kısa kızıl kıvılcım.")]
        private VfxEntry dieCracked = new VfxEntry(null, new Color(0.64f, 0.07f, 0.16f, 1f), 1f, 0.62f);

        [SerializeField, Tooltip("Yerdeki çatlak zar: bekleme süresince sönük kızıl nabız.")]
        private VfxEntry crackedDiePulse = new VfxEntry(null, new Color(0.64f, 0.07f, 0.16f, 0.75f), 0.95f, 0.55f);

        [SerializeField, Tooltip("Yerdeki çatlak zar toplanınca oluşan altın parlama.")]
        private VfxEntry crackedPickupRestored = new VfxEntry(null, new Color(0.95f, 0.76f, 0.31f, 1f), 1f, 0.45f);

        [SerializeField, Tooltip("Yerdeki çatlak zar süresi dolup kaybolunca dağılan gri toz.")]
        private VfxEntry crackedPickupExpired = new VfxEntry(null, new Color(0.60f, 0.62f, 0.66f, 0.85f), 1f, 0.65f);

        [Header("Faz 2 — Sekme, Dash Çarpması ve Dönme Halkası")]
        [SerializeField, Tooltip("Dash atışı çarpması: düşman çarpmasının daha büyük ve daha uzun hâli.")]
        private VfxEntry impactDash = new VfxEntry(null, new Color(1f, 0.88f, 0.48f, 1f), 1.38f, 0.72f);

        [SerializeField, Tooltip("Kalkandan sekme: sekme yönüne doğru metalik beyaz-mavi kıvılcım.")]
        private VfxEntry shieldDeflect = new VfxEntry(null, new Color(0.76f, 0.90f, 1f, 1f), 1f, 0.42f);

        [SerializeField, Tooltip("Seken Zar: iki düşman arasında 0,15 sn'lik ince altın ışık çizgisi.")]
        private VfxEntry ricochetTrail = new VfxEntry(null, new Color(0.98f, 0.82f, 0.36f, 1f), 1f, 0.15f);

        [SerializeField, Tooltip("Dönme halkası: zar düşmanın üstünde dönerken altında yavaş dönen ince altın halka.")]
        private VfxEntry spinRing = new VfxEntry(null, new Color(0.95f, 0.76f, 0.31f, 0.8f), 1f, 1.2f);

        /// <summary>Genel yoğunluk çarpanı (0–2).</summary>
        public float IntensityMultiplier => Mathf.Clamp(intensityMultiplier, 0f, 2f);

        /// <summary>ÜÇLÜ ekran parlaması açık mı?</summary>
        public bool EnableTripleScreenFlash => enableTripleScreenFlash;

        /// <summary>ÜÇLÜ ekran parlaması alfa değeri.</summary>
        public float TripleScreenFlashAlpha => Mathf.Clamp(tripleScreenFlashAlpha, 0f, 0.5f);

        /// <summary>ÜÇLÜ ekran parlaması süresi (sn).</summary>
        public float TripleScreenFlashDuration => Mathf.Max(0.02f, tripleScreenFlashDuration);

        /// <summary>ÜÇLÜ ekran parlaması rengi.</summary>
        public Color TripleScreenFlashColor => tripleScreenFlashColor;

        public VfxEntry Launch => launch;
        public VfxEntry ImpactEnemy => impactEnemy;
        public VfxEntry ImpactWall => impactWall;
        public VfxEntry Resolve => resolve;
        public VfxEntry ResolveCritical => resolveCritical;
        public VfxEntry Catch => catchEffect;
        public VfxEntry ImpactDash => impactDash;
        public VfxEntry ComboPair => comboPair;
        public VfxEntry ComboStraight => comboStraight;
        public VfxEntry ComboStraightChain => comboStraightChain;
        public VfxEntry ComboTriple => comboTriple;
        public VfxEntry DieCracked => dieCracked;
        public VfxEntry CrackedDiePulse => crackedDiePulse;
        public VfxEntry CrackedPickupRestored => crackedPickupRestored;
        public VfxEntry CrackedPickupExpired => crackedPickupExpired;
        public VfxEntry ShieldDeflect => shieldDeflect;
        public VfxEntry RicochetTrail => ricochetTrail;
        public VfxEntry SpinRing => spinRing;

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
                case VfxType.ImpactDash: return impactDash;
                case VfxType.ComboPair: return comboPair;
                case VfxType.ComboStraight: return comboStraight;
                case VfxType.ComboStraightChain: return comboStraightChain;
                case VfxType.ComboTriple: return comboTriple;
                case VfxType.DieCracked: return dieCracked;
                case VfxType.CrackedDiePulse: return crackedDiePulse;
                case VfxType.CrackedPickupRestored: return crackedPickupRestored;
                case VfxType.CrackedPickupExpired: return crackedPickupExpired;
                case VfxType.ShieldDeflect: return shieldDeflect;
                case VfxType.RicochetTrail: return ricochetTrail;
                case VfxType.SpinRing: return spinRing;
                default: return null;
            }
        }

        /// <summary>Efekt kaydı mevcut ve prefabı atanmışsa true döndürür.</summary>
        public bool TryGetEntry(VfxType type, out VfxEntry entry)
        {
            entry = GetEntry(type);
            return entry != null && entry.Prefab != null;
        }

        /// <summary>Tüm efekt türlerinin prefablarının atanmış olup olmadığını döndürür.</summary>
        public bool HasAllEffectsAssigned()
        {
            for (int i = 0; i < EffectCount; i++)
            {
                if (!TryGetEntry((VfxType)i, out _)) return false;
            }
            return true;
        }

#if UNITY_EDITOR
        /// <summary>Editör kurulum aracının tek bir efekt kaydını atamasını sağlar.</summary>
        public void SetEntry(VfxType type, VfxEntry entry)
        {
            switch (type)
            {
                case VfxType.Launch: launch = entry; break;
                case VfxType.ImpactEnemy: impactEnemy = entry; break;
                case VfxType.ImpactWall: impactWall = entry; break;
                case VfxType.Resolve: resolve = entry; break;
                case VfxType.ResolveCritical: resolveCritical = entry; break;
                case VfxType.Catch: catchEffect = entry; break;
                case VfxType.ImpactDash: impactDash = entry; break;
                case VfxType.ComboPair: comboPair = entry; break;
                case VfxType.ComboStraight: comboStraight = entry; break;
                case VfxType.ComboStraightChain: comboStraightChain = entry; break;
                case VfxType.ComboTriple: comboTriple = entry; break;
                case VfxType.DieCracked: dieCracked = entry; break;
                case VfxType.CrackedDiePulse: crackedDiePulse = entry; break;
                case VfxType.CrackedPickupRestored: crackedPickupRestored = entry; break;
                case VfxType.CrackedPickupExpired: crackedPickupExpired = entry; break;
                case VfxType.ShieldDeflect: shieldDeflect = entry; break;
                case VfxType.RicochetTrail: ricochetTrail = entry; break;
                case VfxType.SpinRing: spinRing = entry; break;
            }
            UnityEditor.EditorUtility.SetDirty(this);
        }

        /// <summary>ÜÇLÜ kombo tam ekran parlama varsayılanlarını uygular.</summary>
        public void SetTripleScreenFlashDefaults(bool enabled, float alpha, float duration, Color color)
        {
            enableTripleScreenFlash = enabled;
            tripleScreenFlashAlpha = Mathf.Clamp(alpha, 0f, 0.5f);
            tripleScreenFlashDuration = Mathf.Max(0.02f, duration);
            tripleScreenFlashColor = color;
            UnityEditor.EditorUtility.SetDirty(this);
        }
#endif
    }
}
