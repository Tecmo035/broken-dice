using System;
using BrokenDice.EditorTools;
using BrokenDice.VFX;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace BrokenDice.Tests.EditMode
{
    /// <summary>
    /// VfxLibrary'nin 6 efektinin tamamının atanmış olduğunu ve VfxPool'un
    /// havuza dönen efekt nesnesini yeniden verdiğini doğrulayan EditMode testleri.
    /// </summary>
    [TestFixture]
    public class VfxTests
    {
        private const int MaxParticlesBudget = 40;
        private VfxLibrary library;

        [OneTimeSetUp]
        public void OneTimeSetUp()
        {
            library = AssetDatabase.LoadAssetAtPath<VfxLibrary>(VfxBuilder.LibraryPath);
            if (library == null || !library.HasAllEffectsAssigned())
            {
                library = VfxBuilder.EnsureLibrary();
            }
        }

        [Test]
        public void VfxLibrary_AllSixEffectsAreAssignedAndWithinBudget()
        {
            Assert.IsNotNull(library, $"VfxLibrary bulunamadı: {VfxBuilder.LibraryPath}");
            Assert.That(library.IntensityMultiplier, Is.InRange(0f, 2f), "Genel yoğunluk çarpanı 0–2 aralığında olmalı.");

            VfxType[] allTypes = (VfxType[])Enum.GetValues(typeof(VfxType));
            Assert.AreEqual(VfxLibrary.EffectCount, allTypes.Length, "VfxLibrary 6 efekt türü içermeli.");

            for (int i = 0; i < allTypes.Length; i++)
            {
                VfxType type = allTypes[i];
                Assert.IsTrue(library.TryGetEntry(type, out VfxEntry entry), $"{type} efekti kütüphanede atanmamış.");
                Assert.IsNotNull(entry.Prefab, $"{type} efektinin prefabı boş.");
                Assert.Greater(entry.Scale, 0f, $"{type} boyutu sıfırdan büyük olmalı.");
                Assert.Greater(entry.Duration, 0f, $"{type} süresi sıfırdan büyük olmalı.");
                Assert.IsNotNull(entry.Prefab.GetComponent<PooledVfx>(), $"{type} prefabında PooledVfx bileşeni yok.");

                ParticleSystem[] systems = entry.Prefab.GetComponentsInChildren<ParticleSystem>(true);
                Assert.Greater(systems.Length, 0, $"{type} prefabında ParticleSystem yok.");

                int totalMaxParticles = 0;
                for (int s = 0; s < systems.Length; s++)
                {
                    totalMaxParticles += systems[s].main.maxParticles;
                }

                Assert.LessOrEqual(totalMaxParticles, MaxParticlesBudget,
                    $"{type} toplam parçacık bütçesi ({totalMaxParticles}) sınırı ({MaxParticlesBudget}) aşıyor.");
            }
        }

        [Test]
        public void VfxPool_ReturnsSameObjectAfterRelease()
        {
            GameObject poolGo = new GameObject("TestVfxPool");
            GameObject prefab = new GameObject("TestVfxPrefab");
            try
            {
                prefab.AddComponent<ParticleSystem>();
                prefab.AddComponent<PooledVfx>();
                prefab.SetActive(false);

                VfxPool pool = poolGo.AddComponent<VfxPool>();
                pool.InitialPoolSize = 2;
                pool.MaxPoolSize = 4;

                PooledVfx first = pool.Spawn(prefab, Vector3.zero, Quaternion.identity, Color.yellow, 1f, 0.25f, 1f);
                Assert.IsNotNull(first, "Havuz ilk efekti üretemedi.");
                Assert.IsTrue(first.gameObject.activeSelf, "Aktif efekt görünür olmalı.");
                Assert.AreEqual(1, pool.GetActiveCount());

                // Süre dolunca otomatik havuza dönmeli
                pool.Tick(0.30f);
                Assert.IsFalse(first.gameObject.activeSelf, "Süresi dolan efekt pasif olmalı.");
                Assert.AreEqual(0, pool.GetActiveCount());
                Assert.AreEqual(1, pool.GetAvailableCount(prefab));

                // İkinci istek yeni nesne üretmek yerine aynı nesneyi geri vermeli
                PooledVfx second = pool.Spawn(prefab, Vector3.one, Quaternion.identity, Color.white, 1.2f, 0.25f, 1f);
                Assert.AreSame(first, second, "VfxPool havuza dönen aynı nesneyi geri vermedi.");
                Assert.AreEqual(1, pool.GetCreatedCount(prefab), "Havuz gereksiz yere ikinci nesne üretti.");

                // Elle Return sonrası da aynı nesne dönmeli
                pool.Return(second);
                Assert.AreEqual(1, pool.GetAvailableCount(prefab));

                PooledVfx third = pool.Spawn(prefab, Vector3.up, Quaternion.identity, Color.white, 1f, 0.25f, 1f);
                Assert.AreSame(first, third, "Return sonrası aynı nesne geri verilmedi.");
                Assert.AreEqual(1, pool.GetCreatedCount(prefab));
            }
            finally
            {
                VfxPool pool = poolGo.GetComponent<VfxPool>();
                if (pool != null) pool.Clear();
                Object.DestroyImmediate(poolGo);
                Object.DestroyImmediate(prefab);
            }
        }

        [Test]
        public void VfxPool_RespectsMaxPoolSizeAndRecyclesOldest()
        {
            GameObject poolGo = new GameObject("TestVfxPoolCap");
            GameObject prefab = new GameObject("TestVfxPrefabCap");
            try
            {
                prefab.AddComponent<ParticleSystem>();
                prefab.AddComponent<PooledVfx>();
                prefab.SetActive(false);

                VfxPool pool = poolGo.AddComponent<VfxPool>();
                pool.InitialPoolSize = 1;
                pool.MaxPoolSize = 2;

                PooledVfx a = pool.Spawn(prefab, Vector3.zero, Quaternion.identity, Color.white, 1f, 1f, 1f);
                PooledVfx b = pool.Spawn(prefab, Vector3.right, Quaternion.identity, Color.white, 1f, 1f, 1f);
                PooledVfx c = pool.Spawn(prefab, Vector3.up, Quaternion.identity, Color.white, 1f, 1f, 1f);

                Assert.AreEqual(2, pool.GetCreatedCount(prefab), "Havuz MaxPoolSize üst sınırını aşmamalı.");
                Assert.AreEqual(2, pool.GetActiveCount(), "Aktif sayısı üst sınırı aşmamalı.");
                Assert.AreSame(a, c, "Üst sınırda en eski aktif nesne geri dönüştürülmeli.");
                Assert.AreNotSame(b, c);
            }
            finally
            {
                VfxPool pool = poolGo.GetComponent<VfxPool>();
                if (pool != null) pool.Clear();
                Object.DestroyImmediate(poolGo);
                Object.DestroyImmediate(prefab);
            }
        }
    }
}
