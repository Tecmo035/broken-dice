using BrokenDice.Core;
using BrokenDice.Dice;
using BrokenDice.EditorTools;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace BrokenDice.Tests.EditMode
{
    /// <summary>
    /// DiceVisualLibrary'nin 6 zar türünü (d4..d20), her rakamın birim yön vektörlerini
    /// ve model ölçeklendirmesini doğrulayan EditMode testleri.
    /// </summary>
    [TestFixture]
    public class DiceVisualLibraryTests
    {
        private DiceVisualLibrary library;

        [OneTimeSetUp]
        public void OneTimeSetUp()
        {
            library = AssetDatabase.LoadAssetAtPath<DiceVisualLibrary>(DiceVisualBuilder.LibraryPath);
            if (library == null)
            {
                library = DiceVisualBuilder.EnsureLibrary();
            }
        }

        [Test]
        public void Library_ContainsAllSixDiceWithPrefabsAndMaterials()
        {
            Assert.IsNotNull(library, $"DiceVisualLibrary bulunamadı: {DiceVisualBuilder.LibraryPath}");

            foreach (int faces in Loadout.FaceSequence)
            {
                Assert.IsTrue(library.TryGetEntry(faces, out DiceVisualEntry entry), $"D{faces} kaydı kütüphanede yok.");
                Assert.IsNotNull(entry.ModelPrefab, $"D{faces} model prefabı atanmamış.");
                Assert.IsNotNull(entry.Material, $"D{faces} normal materyali atanmamış.");
                Assert.IsNotNull(entry.CrackedMaterial, $"D{faces} çatlak materyali atanmamış.");
            }
        }

        [TestCase(4)]
        [TestCase(6)]
        [TestCase(8)]
        [TestCase(10)]
        [TestCase(12)]
        [TestCase(20)]
        public void FaceDirections_AllValuesPresentAndUnitLength(int faces)
        {
            Assert.IsNotNull(library, "DiceVisualLibrary yüklenemedi.");
            Assert.IsTrue(library.TryGetEntry(faces, out DiceVisualEntry entry), $"D{faces} kaydı bulunamadı.");
            Assert.IsNotNull(entry.FaceDirections, $"D{faces} yön dizisi null.");
            Assert.AreEqual(faces, entry.FaceDirections.Length, $"D{faces} yön dizisi uzunluğu {faces} olmalı.");

            for (int value = 1; value <= faces; value++)
            {
                Vector3 raw = entry.FaceDirections[value - 1];
                Assert.That(raw.magnitude, Is.EqualTo(1f).Within(0.001f),
                    $"D{faces} değeri {value} birim vektör değil (uzunluk: {raw.magnitude}).");

                Assert.IsTrue(library.TryGetFaceDirection(faces, value, out Vector3 dir),
                    $"D{faces} değeri {value} TryGetFaceDirection ile alınamadı.");
                Assert.That(dir.magnitude, Is.EqualTo(1f).Within(0.001f),
                    $"D{faces} değeri {value} dönen vektör birim değil.");
            }
        }

        [TestCase(4)]
        [TestCase(6)]
        [TestCase(8)]
        [TestCase(10)]
        [TestCase(12)]
        [TestCase(20)]
        public void FaceDirections_AllValuesAreDistinct(int faces)
        {
            Assert.IsNotNull(library, "DiceVisualLibrary yüklenemedi.");
            Assert.IsTrue(library.TryGetEntry(faces, out DiceVisualEntry entry), $"D{faces} kaydı bulunamadı.");

            for (int i = 0; i < faces; i++)
            {
                for (int j = i + 1; j < faces; j++)
                {
                    float dot = Vector3.Dot(entry.FaceDirections[i], entry.FaceDirections[j]);
                    Assert.Less(dot, 0.99f,
                        $"D{faces} zarında {i + 1} ve {j + 1} değerlerinin yönleri çakışıyor (dot={dot:F4}).");
                }
            }
        }

        [TestCase(4)]
        [TestCase(6)]
        [TestCase(8)]
        [TestCase(10)]
        [TestCase(12)]
        [TestCase(20)]
        public void ModelPrefab_HasTargetScaleAndNoColliders(int faces)
        {
            Assert.IsNotNull(library, "DiceVisualLibrary yüklenemedi.");
            Assert.IsTrue(library.TryGetEntry(faces, out DiceVisualEntry entry), $"D{faces} kaydı bulunamadı.");

            GameObject instance = Object.Instantiate(entry.ModelPrefab, Vector3.zero, Quaternion.identity);
            try
            {
                Assert.AreEqual(0, instance.GetComponentsInChildren<Collider>(true).Length,
                    $"D{faces} model prefabında collider bulunmamalı.");

                MeshRenderer[] renderers = instance.GetComponentsInChildren<MeshRenderer>(true);
                Assert.Greater(renderers.Length, 0, $"D{faces} model prefabında MeshRenderer yok.");

                Bounds bounds = renderers[0].bounds;
                for (int i = 1; i < renderers.Length; i++) bounds.Encapsulate(renderers[i].bounds);

                float maxDim = Mathf.Max(bounds.size.x, Mathf.Max(bounds.size.y, bounds.size.z));
                Assert.That(maxDim, Is.InRange(0.40f, 0.50f),
                    $"D{faces} en büyük boyutu ~{DiceVisualBuilder.TargetDieSize} olmalı (ölçülen: {maxDim:F4}).");
            }
            finally
            {
                Object.DestroyImmediate(instance);
            }
        }

        [Test]
        public void TryGetEntry_UnsupportedFaceCount_ReturnsFalse()
        {
            Assert.IsNotNull(library, "DiceVisualLibrary yüklenemedi.");
            Assert.IsFalse(library.TryGetEntry(14, out _));
            Assert.IsFalse(library.TryGetEntry(100, out _));
        }
    }
}
