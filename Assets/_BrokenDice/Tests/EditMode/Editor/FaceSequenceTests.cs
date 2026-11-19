using System.Collections.Generic;
using BrokenDice.Boons;
using BrokenDice.Core;
using NUnit.Framework;

namespace BrokenDice.Tests.EditMode
{
    /// <summary>
    /// Zar yüz sırası (FaceSequence), NextFace zinciri ve UpgradeFace davranışlarını test eder.
    /// </summary>
    [TestFixture]
    public class FaceSequenceTests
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
        public void FaceSequence_MatchesExactExpectedOrder()
        {
            int[] expected = { 4, 6, 8, 10, 12, 20 };

            CollectionAssert.AreEqual(expected, Loadout.FaceSequence);
        }

        [TestCase(4, 6)]
        [TestCase(6, 8)]
        [TestCase(8, 10)]
        [TestCase(10, 12)]
        [TestCase(12, 20)]
        [TestCase(20, -1)]
        public void NextFace_ReturnsNextFaceOrMinusOneAtCap(int currentFace, int expectedNext)
        {
            Assert.AreEqual(expectedNext, Loadout.NextFace(currentFace));
        }

        [Test]
        public void NextFace_FullChain_Traverses4To20ThenStops()
        {
            List<int> chain = new List<int>();
            int face = Loadout.StartingFaces;

            while (face > 0)
            {
                chain.Add(face);
                face = Loadout.NextFace(face);
            }

            CollectionAssert.AreEqual(new[] { 4, 6, 8, 10, 12, 20 }, chain);
            Assert.AreEqual(-1, Loadout.NextFace(20));
        }

        [TestCase(14)]
        [TestCase(16)]
        [TestCase(18)]
        public void FaceSequence_DoesNotContainIntermediateUnsupportedFaces(int unsupportedFace)
        {
            // Unity'nin NUnit sürümünde Does.Contain yalnızca string alır; koleksiyon için CollectionAssert kullanılır
            CollectionAssert.DoesNotContain(Loadout.FaceSequence, unsupportedFace);
        }

        [TestCase(4, 0)]
        [TestCase(6, 1)]
        [TestCase(8, 2)]
        [TestCase(10, 3)]
        [TestCase(12, 4)]
        [TestCase(20, 5)]
        public void FaceIndex_ReturnsExpectedZeroBasedIndex(int face, int expectedIndex)
        {
            Assert.AreEqual(expectedIndex, Loadout.FaceIndex(face));
        }

        [Test]
        public void UpgradeFace_FromReset_StepsThrough6To20AndReturnsFalseOnSixthCall()
        {
            // Başlangıçta tek bir d4 zarı olmalı
            Assert.AreEqual(1, Loadout.DieFaces.Count);
            Assert.AreEqual(4, Loadout.DieFaces[0]);

            int[] expectedProgression = { 6, 8, 10, 12, 20 };
            for (int i = 0; i < expectedProgression.Length; i++)
            {
                bool upgraded = Loadout.UpgradeFace(0);
                Assert.IsTrue(upgraded, $"{i + 1}. yükseltme başarılı olmalıydı.");
                Assert.AreEqual(expectedProgression[i], Loadout.DieFaces[0]);
            }

            // 6. çağrıda zar zaten d20 olduğu için yükseltilememeli
            bool sixthCall = Loadout.UpgradeFace(0);
            Assert.IsFalse(sixthCall);
            Assert.AreEqual(20, Loadout.DieFaces[0]);
        }

        [TestCase(-1)]
        [TestCase(1)]
        [TestCase(10)]
        public void UpgradeFace_InvalidIndex_ReturnsFalse(int invalidIndex)
        {
            Assert.IsFalse(Loadout.UpgradeFace(invalidIndex));
            Assert.AreEqual(4, Loadout.DieFaces[0]);
        }
    }
}
