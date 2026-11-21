using UnityEngine;

namespace BrokenDice.UI
{
    /// <summary>
    /// Hasar sayılarının aynı düşmanda kısa sürede ayrışma ofsetini, ekran uzayında
    /// dümdüz dikey yükselişini ve zar yüzünden doğuş (pop) ölçek eğrisini hesaplayan saf yardımcı sınıf.
    /// </summary>
    public static class DamageNumberArcUtility
    {
        /// <summary>
        /// Aynı düşmanda kısa sürede çıkan sayıların ayrışma indeksine göre yatay yönünü döndürür.
        /// İlk sayı ortada kalır (0), sonrakiler sırayla sağ (+1) ve sol (-1) olur:
        /// 0 -> 0, 1 -> +1, 2 -> -1, 3 -> +1, 4 -> -1 ...
        /// </summary>
        public static int ComputeSeparationDirection(int separationIndex)
        {
            if (separationIndex <= 0) return 0;
            return (separationIndex % 2 == 1) ? 1 : -1;
        }

        /// <summary>
        /// Ayrışma indeksine göre ekran düzlemindeki sabit işaretli yatay ofseti (dünya birimi) döndürür:
        /// 0 -> 0, 1 -> +d, 2 -> -d, 3 -> +d, 4 -> -d ...
        /// </summary>
        public static float ComputeSignedSeparationOffset(int separationIndex, float separationDistance)
        {
            int direction = ComputeSeparationDirection(separationIndex);
            float safeDistance = Mathf.Max(0f, separationDistance);
            return direction * safeDistance;
        }

        /// <summary>
        /// Hasar sayısının ekran uzayında (kameranın up yönünde) dümdüz dikey yükselme mesafesini
        /// dünya birimi cinsinden hesaplar. Yatay hareket içermez.
        /// </summary>
        public static float ComputeVerticalRiseOffset(float age, float lifetime, float riseDistance)
        {
            float safeLifetime = Mathf.Max(0.001f, lifetime);
            float t = Mathf.Clamp01(age / safeLifetime);
            float eased = 1f - (1f - t) * (1f - t);
            return Mathf.Max(0f, riseDistance) * eased;
        }

        /// <summary>
        /// Zar sonucundan doğan hasar sayısı için başlangıç ölçeğinden normal boyuta (1.0)
        /// ease-out ve küçük bir taşmayla (overshoot) büyüyen pop çarpanını hesaplar.
        /// </summary>
        public static float ComputeDiePopScaleFactor(
            float age,
            float popDuration,
            float startScaleFactor,
            float overshoot)
        {
            float safeStart = Mathf.Max(0.01f, startScaleFactor);
            if (popDuration <= 0.0001f || age >= popDuration) return 1f;

            float u = Mathf.Clamp01(age / popDuration);
            float inv = 1f - u;
            float easeOut = 1f - inv * inv * inv;
            float safeOvershoot = Mathf.Max(0f, overshoot);

            // u = 0 ve u = 1'de sıfır, u = 2/3 civarında tepe (1.0) yapan yumuşak taşma kubbesi
            float overshootBump = 6.75f * u * u * inv;
            return Mathf.Lerp(safeStart, 1f, easeOut) + safeOvershoot * overshootBump;
        }
    }
}
