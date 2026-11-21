using System;
using BrokenDice.Dice;
using BrokenDice.EditorTools;
using BrokenDice.VFX;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace BrokenDice.Tests.EditMode
{
    /// <summary>
    /// VfxLibrary'nin 1. ve 2. faz tüm efekt türlerinin atanmış ve parçacık bütçesi içinde olduğunu,
    /// prefab bileşenlerinin doğru bağlandığını ve VfxPool'un nesneleri geri dönüştürdüğünü doğrulayan EditMode testleri.
    /// </summary>
    [TestFixture]
    public class VfxTests
    {
        private const int MaxParticlesBudget = 40;
        private const string DiePrefabPath = "Assets/_BrokenDice/Prefabs/Dice/Die.prefab";
        private const string CrackedDiePrefabPath = "Assets/_BrokenDice/Prefabs/Dice/CrackedDie.prefab";
        private const string PlayerPrefabPath = "Assets/_BrokenDice/Prefabs/Player.prefab";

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
        public void VfxLibrary_AllEffectsAreAssignedAndWithinBudget()
        {
            Assert.IsNotNull(library, $"VfxLibrary bulunamadı: {VfxBuilder.LibraryPath}");
            Assert.That(library.IntensityMultiplier, Is.InRange(0f, 2f), "Genel yoğunluk çarpanı 0–2 aralığında olmalı.");
            Assert.That(library.TripleScreenFlashAlpha, Is.InRange(0f, 0.5f), "ÜÇLÜ ekran parlaması alfası düşük ve ayarlanabilir aralıkta olmalı.");
            Assert.Greater(library.TripleScreenFlashDuration, 0f, "ÜÇLÜ ekran parlaması süresi sıfırdan büyük olmalı.");

            VfxType[] allTypes = (VfxType[])Enum.GetValues(typeof(VfxType));
            Assert.AreEqual(VfxLibrary.EffectCount, allTypes.Length, $"VfxLibrary {VfxLibrary.EffectCount} efekt türü içermeli.");
            Assert.IsTrue(library.HasAllEffectsAssigned(), "VfxLibrary.HasAllEffectsAssigned() true dönmeli.");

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
        public void VfxPrefabs_ListenersAndLibraryReferencesAreWired()
        {
            GameObject diePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(DiePrefabPath);
            Assert.IsNotNull(diePrefab, $"Die prefab bulunamadı: {DiePrefabPath}");
            DieVfx dieVfx = diePrefab.GetComponent<DieVfx>();
            Assert.IsNotNull(dieVfx, "Die prefabında DieVfx bileşeni yok.");
            SerializedObject dieSo = new SerializedObject(dieVfx);
            Assert.IsNotNull(dieSo.FindProperty("die").objectReferenceValue, "DieVfx.die atanmamış.");
            Assert.AreSame(library, dieSo.FindProperty("vfxLibrary").objectReferenceValue, "DieVfx.vfxLibrary kütüphaneye bağlı değil.");
            Assert.IsFalse(dieSo.FindProperty("showSpinRing").boolValue, "DieVfx.showSpinRing varsayılan olarak false olmalı.");

            GameObject crackedPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(CrackedDiePrefabPath);
            Assert.IsNotNull(crackedPrefab, $"CrackedDie prefab bulunamadı: {CrackedDiePrefabPath}");
            CrackedDieVfx crackedVfx = crackedPrefab.GetComponent<CrackedDieVfx>();
            Assert.IsNotNull(crackedVfx, "CrackedDie prefabında CrackedDieVfx bileşeni yok.");
            SerializedObject crackedSo = new SerializedObject(crackedVfx);
            Assert.IsNotNull(crackedSo.FindProperty("pickup").objectReferenceValue, "CrackedDieVfx.pickup atanmamış.");
            Assert.AreSame(library, crackedSo.FindProperty("vfxLibrary").objectReferenceValue, "CrackedDieVfx.vfxLibrary kütüphaneye bağlı değil.");

            GameObject playerPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefabPath);
            Assert.IsNotNull(playerPrefab, $"Player prefab bulunamadı: {PlayerPrefabPath}");
            DiceHandVfx handVfx = playerPrefab.GetComponent<DiceHandVfx>();
            Assert.IsNotNull(handVfx, "Player prefabında DiceHandVfx bileşeni yok.");
            SerializedObject handSo = new SerializedObject(handVfx);
            Assert.IsNotNull(handSo.FindProperty("diceHand").objectReferenceValue, "DiceHandVfx.diceHand atanmamış.");
            Assert.AreSame(library, handSo.FindProperty("vfxLibrary").objectReferenceValue, "DiceHandVfx.vfxLibrary kütüphaneye bağlı değil.");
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
        public void VfxPool_LineScheduledAndLoopEffectsRecycleCleanly()
        {
            GameObject poolGo = new GameObject("TestVfxPoolPhase2");
            try
            {
                VfxPool pool = poolGo.AddComponent<VfxPool>();
                pool.InitialPoolSize = 2;
                pool.MaxPoolSize = 6;

                // Seken Zar çizgisi havuzdan gelip 0,15 sn sonunda dönmeli
                PooledVfx line = pool.SpawnLine(library, VfxType.RicochetTrail, Vector3.zero, Vector3.forward * 3f);
                Assert.IsNotNull(line, "RicochetTrail havuzdan üretilemedi.");
                Assert.AreEqual(1, pool.GetActiveCount());
                pool.Tick(0.20f);
                Assert.AreEqual(0, pool.GetActiveCount(), "Süresi dolan çizgi havuza dönmedi.");

                // Zamanlanmış SERİ zinciri gecikme sonrası tetiklenip havuza dönmeli
                pool.ScheduleLine(library, VfxType.ComboStraightChain, Vector3.zero, Vector3.right * 2f, 0.05f);
                Assert.AreEqual(1, pool.GetScheduledCount());
                pool.Tick(0.06f);
                Assert.AreEqual(0, pool.GetScheduledCount());
                Assert.AreEqual(1, pool.GetActiveCount());
                pool.Tick(0.50f);
                Assert.AreEqual(0, pool.GetActiveCount());

                // Döngüsel dönme halkası elle Return edilene kadar aktif kalıp sonra dönmeli
                PooledVfx ring = pool.SpawnLoop(library, VfxType.SpinRing, Vector3.up, Quaternion.identity);
                Assert.IsNotNull(ring, "SpinRing havuzdan üretilemedi.");
                pool.Tick(2.5f);
                Assert.AreEqual(1, pool.GetActiveCount(), "Döngüsel dönme halkası elle Return edilmeden kapanmamalı.");
                pool.Return(ring);
                Assert.AreEqual(0, pool.GetActiveCount(), "Return sonrası dönme halkası havuza dönmeli.");
            }
            finally
            {
                VfxPool pool = poolGo.GetComponent<VfxPool>();
                if (pool != null) pool.Clear();
                Object.DestroyImmediate(poolGo);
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
