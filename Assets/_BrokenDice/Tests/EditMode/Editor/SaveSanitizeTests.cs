using System;
using System.Collections.Generic;
using BrokenDice.Boons;
using BrokenDice.Core;
using NUnit.Framework;

namespace BrokenDice.Tests.EditMode
{
    /// <summary>
    /// Kayıt yükleme sırasındaki zar düzeltmelerini (Loadout.Load) ve
    /// yüz yuvarlama kuralını (Loadout.SnapFace) test eder.
    /// </summary>
    [TestFixture]
    public class SaveSanitizeTests
    {
        private List<int> _savedDieFaces;
        private List<RelicDefinition> _savedOwnedRelics;
        private List<RelicDefinition> _savedEquippedRelics;
        private int _savedStrength;
        private int _savedAgility;
        private int _savedIntellect;
        private int _savedVitality;
        private int _savedVitalityDiceGranted;

        [SetUp]
        public void SetUp()
        {
            // Mevcut statik Loadout ve PlayerStats durumunu yedekle
            _savedDieFaces = new List<int>(Loadout.DieFaces);
            _savedOwnedRelics = new List<RelicDefinition>(Loadout.OwnedRelics);
            _savedEquippedRelics = new List<RelicDefinition>(Loadout.EquippedRelics);

            _savedStrength = PlayerStats.Strength;
            _savedAgility = PlayerStats.Agility;
            _savedIntellect = PlayerStats.Intellect;
            _savedVitality = PlayerStats.Vitality;
            _savedVitalityDiceGranted = PlayerStats.VitalityDiceGranted;

            Loadout.Reset();
            PlayerStats.Reset();
        }

        [TearDown]
        public void TearDown()
        {
            // Statik durumu sıfırla ve test öncesi kopyaları geri yükle
            Loadout.Reset();
            PlayerStats.Reset();

            Loadout.DieFaces.Clear();
            Loadout.DieFaces.AddRange(_savedDieFaces);
            Loadout.OwnedRelics.Clear();
            Loadout.OwnedRelics.AddRange(_savedOwnedRelics);
            Loadout.EquippedRelics.Clear();
            Loadout.EquippedRelics.AddRange(_savedEquippedRelics);

            PlayerStats.Load(_savedStrength, _savedAgility, _savedIntellect, _savedVitality);
            PlayerStats.LoadVitalityDiceGranted(_savedVitalityDiceGranted);
        }

        [Test]
        public void Load_ExceedingMaxDiceAndUnsupportedFace_TrimsToFiveAndSnapsFaces()
        {
            Loadout.Load(new[] { 6, 14, 4, 4, 4, 4 }, null, null);

            Assert.AreEqual(5, Loadout.DieFaces.Count);
            CollectionAssert.AreEqual(new[] { 6, 12, 4, 4, 4 }, Loadout.DieFaces);
        }

        [Test]
        public void Load_UnsupportedAndOutOfRangeFaces_SnapsEachFaceToValidSequence()
        {
            Loadout.Load(new[] { 16, 18, 25, 2 }, null, null);

            Assert.AreEqual(4, Loadout.DieFaces.Count);
            CollectionAssert.AreEqual(new[] { 12, 12, 20, 4 }, Loadout.DieFaces);
        }

        [Test]
        public void Load_EmptyFaceList_EnsuresAtLeastOneStartingD4()
        {
            Loadout.Load(Array.Empty<int>(), null, null);

            Assert.AreEqual(Loadout.StartingDice, Loadout.DieFaces.Count);
            CollectionAssert.AreEqual(new[] { Loadout.StartingFaces }, Loadout.DieFaces);
        }

        [Test]
        public void Load_NullFaceList_EnsuresAtLeastOneStartingD4()
        {
            Loadout.Load(null, null, null);

            Assert.AreEqual(Loadout.StartingDice, Loadout.DieFaces.Count);
            CollectionAssert.AreEqual(new[] { Loadout.StartingFaces }, Loadout.DieFaces);
        }

        [TestCase(14, 12)]
        [TestCase(16, 12)]
        [TestCase(18, 12)]
        [TestCase(7, 6)]
        [TestCase(25, 20)]
        [TestCase(2, 4)]
        [TestCase(20, 20)]
        [TestCase(4, 4)]
        [TestCase(0, 4)]
        public void SnapFace_SnapsToNearestLowerOrEqualSupportedFace(int inputFace, int expectedFace)
        {
            Assert.AreEqual(expectedFace, Loadout.SnapFace(inputFace));
        }
    }
}
