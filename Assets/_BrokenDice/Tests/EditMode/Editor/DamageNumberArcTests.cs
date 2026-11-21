using BrokenDice.UI;
using NUnit.Framework;
using UnityEngine;

namespace BrokenDice.Tests.EditMode
{
    /// <summary>
    /// Hasar sayılarının sabit ayrışma ofsetini, dümdüz dikey yükselişini ve zar yüzünden
    /// doğuş (pop) ölçek eğrisini doğrulayan EditMode testleri.
    /// </summary>
    [TestFixture]
    public class DamageNumberArcTests
    {
        [Test]
        public void ComputeSignedSeparationOffset_CentersFirstAndAlternatesRightLeftWithFixedDistance()
        {
            float distance = 0.4f;

            // Sırayla: 0 -> 0 (orta), 1 -> +d (sağ), 2 -> -d (sol), 3 -> +d (sağ), 4 -> -d (sol), 5 -> +d (sağ)
            float[] expectedOffsets = { 0f, distance, -distance, distance, -distance, distance };
            int[] expectedDirections = { 0, 1, -1, 1, -1, 1 };

            for (int i = 0; i < expectedOffsets.Length; i++)
            {
                int direction = DamageNumberArcUtility.ComputeSeparationDirection(i);
                float signedOffset = DamageNumberArcUtility.ComputeSignedSeparationOffset(i, distance);

                Assert.AreEqual(expectedDirections[i], direction,
                    $"Ayrışma indeksi {i} için beklenen yön {expectedDirections[i]} olmalıydı.");
                Assert.That(signedOffset, Is.EqualTo(expectedOffsets[i]).Within(0.0001f),
                    $"Ayrışma indeksi {i} için beklenen sabit ofset {expectedOffsets[i]}, hesaplanan {signedOffset}.");
            }

            // Negatif indeks veya negatif mesafe güvenli biçimde sıfır döndürmeli
            Assert.AreEqual(0, DamageNumberArcUtility.ComputeSeparationDirection(-3));
            Assert.That(DamageNumberArcUtility.ComputeSignedSeparationOffset(-2, distance), Is.EqualTo(0f).Within(0.0001f));
            Assert.That(DamageNumberArcUtility.ComputeSignedSeparationOffset(1, -0.5f), Is.EqualTo(0f).Within(0.0001f));
        }

        [Test]
        public void ComputeDiePopAndVerticalRise_StartAtOriginOvershootBrieflyAndSettleCleanly()
        {
            float popDuration = 0.12f;
            float startFactor = 0.4f;
            float overshoot = 0.12f;

            // Doğuş anında başlangıç ölçeğinde olmalı
            float atStart = DamageNumberArcUtility.ComputeDiePopScaleFactor(0f, popDuration, startFactor, overshoot);
            Assert.That(atStart, Is.EqualTo(startFactor).Within(0.0001f));

            // Pop sırasında ease-out ile normal boyutun (1.0) hafifçe üstüne taşmalı
            float peak = 0f;
            for (int step = 1; step < 20; step++)
            {
                float age = popDuration * (step / 20f);
                float factor = DamageNumberArcUtility.ComputeDiePopScaleFactor(age, popDuration, startFactor, overshoot);
                if (factor > peak) peak = factor;
            }
            Assert.Greater(peak, 1f, "Zar yüzünden pop büyürken normal boyutun hafifçe üstüne taşmalı.");
            Assert.LessOrEqual(peak, 1f + overshoot + 0.0001f, "Taşma beklenen üst sınırı aşmamalı.");

            // Süre dolunca tam normal boyuta (1.0) oturmalı
            float atEnd = DamageNumberArcUtility.ComputeDiePopScaleFactor(popDuration, popDuration, startFactor, overshoot);
            float afterEnd = DamageNumberArcUtility.ComputeDiePopScaleFactor(popDuration * 2f, popDuration, startFactor, overshoot);
            Assert.That(atEnd, Is.EqualTo(1f).Within(0.0001f));
            Assert.That(afterEnd, Is.EqualTo(1f).Within(0.0001f));

            // Dikey yükselme sıfırdan başlayıp tekdüze artmalı ve ömür sonunda riseDistance değerine ulaşmalı
            float lifetime = 0.8f;
            float riseDistance = 1.4f;
            float riseAtStart = DamageNumberArcUtility.ComputeVerticalRiseOffset(0f, lifetime, riseDistance);
            float riseAtMid = DamageNumberArcUtility.ComputeVerticalRiseOffset(lifetime * 0.5f, lifetime, riseDistance);
            float riseAtEnd = DamageNumberArcUtility.ComputeVerticalRiseOffset(lifetime, lifetime, riseDistance);

            Assert.That(riseAtStart, Is.EqualTo(0f).Within(0.0001f));
            Assert.Greater(riseAtMid, riseAtStart);
            Assert.Less(riseAtMid, riseAtEnd);
            Assert.That(riseAtEnd, Is.EqualTo(riseDistance).Within(0.0001f));
        }
    }
}
