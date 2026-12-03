using UnityEngine;

namespace BrokenDice.Audio
{
    /// <summary>Sesin gittiği kanal (ayarlardaki ses kaydırıcıları ve AudioMixer grupları buna göre).</summary>
    public enum SoundBus
    {
        Efekt,
        Muzik,
        Ambiyans,
        Arayuz
    }

    /// <summary>
    /// Bir ses olayı: birden çok klipten rastgele biri, rastgele seviye ve perde, aynı anda en fazla kaç kez,
    /// 2D ya da 3D. Klip yoksa olay sessizce geçer (hata vermez). Klipler sonradan sürüklenip bırakılır.
    /// </summary>
    [CreateAssetMenu(menuName = "Broken Dice/Ses Olayı", fileName = "Ses_Yeni")]
    public class SoundEvent : ScriptableObject
    {
        [Tooltip("Çalınacak klipler; her çalışta biri rastgele seçilir (art arda aynısı gelmez).")]
        [SerializeField] private AudioClip[] clips = new AudioClip[0];

        [Tooltip("Ses seviyesi aralığı (her çalışta rastgele).")]
        [SerializeField] private Vector2 volume = new Vector2(0.85f, 1f);

        [Tooltip("Perde aralığı (hafif rastgele perde farkı).")]
        [SerializeField] private Vector2 pitch = new Vector2(0.95f, 1.05f);

        [Tooltip("Aynı anda en fazla kaç kez çalabilir (0 = sınırsız).")]
        [SerializeField, Min(0)] private int maxInstances = 4;

        [Tooltip("Aynı olay en erken kaç saniye sonra yeniden çalabilir.")]
        [SerializeField, Min(0f)] private float cooldown = 0.03f;

        [Tooltip("3D ses mi? (Konumdan duyulur; kapalıysa her yerden aynı.)")]
        [SerializeField] private bool spatial;

        [Tooltip("3D seste tam duyulduğu ve tamamen kaybolduğu mesafeler.")]
        [SerializeField] private Vector2 distance = new Vector2(4f, 40f);

        [Tooltip("Hangi kanala gider?")]
        [SerializeField] private SoundBus bus = SoundBus.Efekt;

        [Tooltip("Döngü (müzik ve ambiyans için).")]
        [SerializeField] private bool loop;

        public SoundBus Bus => bus;
        public bool Spatial => spatial;
        public bool Loop => loop;
        public int MaxInstances => maxInstances;
        public float Cooldown => cooldown;
        public float MinDistance => distance.x;
        public float MaxDistance => distance.y;
        public bool HasClips
        {
            get
            {
                if (clips == null) return false;
                foreach (AudioClip c in clips) if (c != null) return true;
                return false;
            }
        }

        private int lastIndex = -1;

        /// <summary>Rastgele bir klip seçer (birden çok varsa art arda aynısını vermez). Klip yoksa null.</summary>
        public AudioClip PickClip()
        {
            if (clips == null || clips.Length == 0) return null;
            int count = clips.Length;
            for (int attempt = 0; attempt < 4; attempt++)
            {
                int i = Random.Range(0, count);
                if (count > 1 && i == lastIndex) continue;
                if (clips[i] == null) continue;
                lastIndex = i;
                return clips[i];
            }
            foreach (AudioClip c in clips) if (c != null) return c;
            return null;
        }

        public float PickVolume() => Random.Range(Mathf.Min(volume.x, volume.y), Mathf.Max(volume.x, volume.y));
        public float PickPitch() => Random.Range(Mathf.Min(pitch.x, pitch.y), Mathf.Max(pitch.x, pitch.y));

        /// <summary>Kısayol: olayı çalar (3D ise konumda).</summary>
        public void Play(Vector3 position) => SoundManager.Play(this, position);
        public void Play() => SoundManager.Play(this, null);

#if UNITY_EDITOR
        /// <summary>Editör: yeni oluşturulan olayın varsayılan ayarları.</summary>
        public void EditorSetup(SoundBus newBus, bool isSpatial, bool isLoop, int max)
        {
            bus = newBus;
            spatial = isSpatial;
            loop = isLoop;
            maxInstances = max;
            if (isLoop) pitch = Vector2.one;
        }
#endif
    }
}
