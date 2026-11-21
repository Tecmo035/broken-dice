using BrokenDice.Dice;
using BrokenDice.EditorTools;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace BrokenDice.Tests.EditMode
{
    /// <summary>
    /// Hasar sayısının zar yüzündeki doğuş konumunu ve can barı üstü gösterim yüksekliğini
    /// hesaplayan saf yardımcı fonksiyonları doğrulayan EditMode testleri.
    /// </summary>
    [TestFixture]
    public class DieFacePositionTests
    {
        [Test]
        public void ComputeFaceWorldPosition_DirectionTimesRadius_MatchesExpectedWorldPoint()
        {
            Vector3 dieCenter = new Vector3(2f, 3.5f, -1f);
            // Zarı Y ekseninde 90 derece döndür: yerel +Z yönü dünyada +X olur
            Quaternion rotation = Quaternion.Euler(0f, 90f, 0f);
            // Birim olmayan yön vektörü verilse bile normalize edilerek kullanılmalı
            Vector3 localDir = new Vector3(0f, 0f, 3f);
            float baseRadius = 0.25f;

            Vector3 result = DieFacePositionUtility.ComputeFaceWorldPosition(
                dieCenter,
                rotation,
                localDir,
                baseRadius,
                visualScale: 1f,
                sizeMultiplier: 1f,
                resultScale: 1f);

            Vector3 expected = dieCenter + Vector3.right * baseRadius;
            Assert.That(result.x, Is.EqualTo(expected.x).Within(0.0001f));
            Assert.That(result.y, Is.EqualTo(expected.y).Within(0.0001f));
            Assert.That(result.z, Is.EqualTo(expected.z).Within(0.0001f));
        }

        [Test]
        public void ComputeFaceWorldPosition_AppliesVisualSizeAndResultScaleMultipliers()
        {
            Vector3 dieCenter = new Vector3(1f, 2f, 3f);
            Quaternion rotation = Quaternion.identity;
            Vector3 localDir = Vector3.up;

            float baseRadius = DieFacePositionUtility.BaseModelRadius; // 0,225
            float visualScale = 1.6f;
            float sizeMultiplier = 1.25f;
            float resultScale = 1.15f;

            // Beklenen yarıçap = 0,225 * 1,6 * 1,25 * 1,15 = 0,5175
            float expectedRadius = baseRadius * visualScale * sizeMultiplier * resultScale;
            float actualRadius = DieFacePositionUtility.ComputeDieRadius(baseRadius, visualScale, sizeMultiplier, resultScale);
            Assert.That(actualRadius, Is.EqualTo(expectedRadius).Within(0.0001f));

            Vector3 facePos = DieFacePositionUtility.ComputeFaceWorldPosition(
                dieCenter,
                rotation,
                localDir,
                baseRadius,
                visualScale,
                sizeMultiplier,
                resultScale);

            Vector3 expectedPos = dieCenter + Vector3.up * expectedRadius;
            Assert.That(facePos.x, Is.EqualTo(expectedPos.x).Within(0.0001f));
            Assert.That(facePos.y, Is.EqualTo(expectedPos.y).Within(0.0001f));
            Assert.That(facePos.z, Is.EqualTo(expectedPos.z).Within(0.0001f));

            // Sıfır veya negatif çarpanlar 1 olarak kabul edilmeli
            float fallbackRadius = DieFacePositionUtility.ComputeDieRadius(baseRadius, 0f, -2f, 0f);
            Assert.That(fallbackRadius, Is.EqualTo(baseRadius).Within(0.0001f));
        }

        [Test]
        public void ComputeFaceWorldPosition_WithDiceVisualLibrary_FacesCameraAtScaledRadius()
        {
            DiceVisualLibrary library = AssetDatabase.LoadAssetAtPath<DiceVisualLibrary>(DiceVisualBuilder.LibraryPath);
            if (library == null) library = DiceVisualBuilder.EnsureLibrary();
            Assert.IsNotNull(library, "DiceVisualLibrary yüklenemedi.");

            Assert.IsTrue(library.TryGetEntry(6, out DiceVisualEntry entry), "D6 kaydı bulunamadı.");
            Assert.IsTrue(library.TryGetFaceOrientation(6, 6, out Vector3 localDir, out Vector3 localUp), "D6 6 yüzü yönü alınamadı.");

            // İzometrik kameranın tersi (kameraya bakan yön)
            Quaternion camRot = Quaternion.Euler(50f, 45f, 0f);
            Vector3 toCamera = -(camRot * Vector3.forward);
            Vector3 camUp = camRot * Vector3.up;

            // ThrownDie.BeginResultDisplay ile aynı yönelim hesabı
            Quaternion localBasis = Quaternion.LookRotation(localDir, localUp);
            Quaternion targetBasis = Quaternion.LookRotation(toCamera, camUp);
            Quaternion dieWorldRot = targetBasis * Quaternion.Inverse(localBasis);

            Vector3 dieCenter = new Vector3(4f, 3.1f, -2f);
            Vector3 facePos = DieFacePositionUtility.ComputeFaceWorldPosition(
                dieCenter,
                dieWorldRot,
                localDir,
                DieFacePositionUtility.BaseModelRadius,
                library.VisualScale,
                entry.SizeMultiplier,
                library.ResultScale);

            float expectedRadius = DieFacePositionUtility.BaseModelRadius * library.VisualScale * entry.SizeMultiplier * library.ResultScale;
            Vector3 expectedPos = dieCenter + toCamera.normalized * expectedRadius;

            Assert.That(Vector3.Distance(facePos, expectedPos), Is.LessThan(0.001f),
                $"Doğuş konumu kameraya dönük sonuç yüzünde olmalı (beklenen: {expectedPos}, hesaplanan: {facePos}).");
        }

        [Test]
        public void ComputeAboveHealthBarY_ScalesWithEnemyHeightAndDieRadius()
        {
            float dieRadius = 0.414f;
            float clearance = 0.3f;

            float normalEnemyY = DieFacePositionUtility.ComputeAboveHealthBarY(2.4f, dieRadius, clearance);
            float bossEnemyY = DieFacePositionUtility.ComputeAboveHealthBarY(3.6f, dieRadius, clearance);

            Assert.That(normalEnemyY, Is.EqualTo(2.4f + dieRadius + clearance).Within(0.0001f));
            Assert.That(bossEnemyY, Is.EqualTo(3.6f + dieRadius + clearance).Within(0.0001f));
            Assert.Greater(bossEnemyY, normalEnemyY);
        }
    }
}
