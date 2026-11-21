using UnityEngine;

namespace BrokenDice.Dice
{
    /// <summary>
    /// Zarın o anki görsel yarıçapını, sonuç yüzündeki rakamın dünya konumunu ve
    /// düşman can barının üstündeki gösterim yüksekliğini hesaplayan saf yardımcı sınıf.
    /// </summary>
    public static class DieFacePositionUtility
    {
        /// <summary>
        /// Ölçeklenmemiş temel zar modelinin çapı (DiceVisualBuilder.TargetDieSize ile aynı: 0,45 birim).
        /// </summary>
        public const float BaseModelDiameter = 0.45f;

        /// <summary>Ölçeklenmemiş temel zar modelinin yarıçapı (0,225 birim).</summary>
        public const float BaseModelRadius = BaseModelDiameter * 0.5f;

        /// <summary>
        /// Zarın o anki dünya yarıçapını hesaplar:
        /// temel yarıçap × visualScale × sizeMultiplier × resultScale.
        /// Sıfır veya negatif çarpanlar güvenli varsayılan olarak 1 kabul edilir.
        /// </summary>
        public static float ComputeDieRadius(
            float baseRadius,
            float visualScale,
            float sizeMultiplier,
            float resultScale)
        {
            float safeBase = Mathf.Max(0f, baseRadius);
            float safeVisual = visualScale > 0f ? visualScale : 1f;
            float safeSize = sizeMultiplier > 0f ? sizeMultiplier : 1f;
            float safeResult = resultScale > 0f ? resultScale : 1f;
            return safeBase * safeVisual * safeSize * safeResult;
        }

        /// <summary>
        /// Sonuç yüzündeki rakamın dünya konumunu hesaplar:
        /// zar merkezi + (zar dünya dönüşü × yüz yerel yön vektörü).normalized × zar yarıçapı.
        /// </summary>
        public static Vector3 ComputeFaceWorldPosition(
            Vector3 dieCenter,
            Quaternion dieWorldRotation,
            Vector3 localFaceDirection,
            float baseRadius,
            float visualScale,
            float sizeMultiplier,
            float resultScale)
        {
            if (localFaceDirection.sqrMagnitude < 0.0001f) return dieCenter;

            float radius = ComputeDieRadius(baseRadius, visualScale, sizeMultiplier, resultScale);
            Vector3 worldDirection = (dieWorldRotation * localFaceDirection).normalized;
            return dieCenter + worldDirection * radius;
        }

        /// <summary>
        /// Zarın sonuç gösterimi sırasında düşman can barının üstünde duracağı dünya Y yüksekliğini hesaplar:
        /// can barı yüksekliği + zar yarıçapı + boşluk.
        /// </summary>
        public static float ComputeAboveHealthBarY(float healthBarWorldY, float dieRadius, float clearance)
        {
            return healthBarWorldY + Mathf.Max(0f, dieRadius) + Mathf.Max(0f, clearance);
        }
    }
}
