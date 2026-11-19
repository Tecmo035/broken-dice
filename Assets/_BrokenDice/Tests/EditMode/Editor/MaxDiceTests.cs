using System.Collections.Generic;
using BrokenDice.Boons;
using BrokenDice.Core;
using NUnit.Framework;

namespace BrokenDice.Tests.EditMode
{
    /// <summary>
    /// Maksimum zar tavanı (AbsoluteMaxDice = 5) kurallarını hem GrantPermanentDie
    /// hem de Dayanıklılık (Vitality) üzerinden test eder.
    /// </summary>
    [TestFixture]
    public class MaxDiceTests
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
        public void GrantPermanentDie_CalledTenTimesAfterReset_NeverExceedsFiveAndReturnsFalseAtCap()
        {
            Assert.AreEqual(1, Loadout.DieFaces.Count);
            Assert.AreEqual(5, Loadout.AbsoluteMaxDice);

            for (int i = 0; i < 10; i++)
            {
                bool wasBelowCap = Loadout.DieFaces.Count < Loadout.AbsoluteMaxDice;
                bool granted = Loadout.GrantPermanentDie(4, "test");

                if (wasBelowCap)
                {
                    Assert.IsTrue(granted, $"Zar sayısı tavanın altındayken ({i + 1}. çağrı) ekleme başarılı olmalıydı.");
                }
                else
                {
                    Assert.IsFalse(granted, $"Zar sayısı 5 iken ({i + 1}. çağrı) GrantPermanentDie false dönmeliydi.");
                }

                Assert.LessOrEqual(Loadout.DieFaces.Count, Loadout.AbsoluteMaxDice);
            }

            Assert.AreEqual(5, Loadout.DieFaces.Count);
            Assert.IsFalse(Loadout.GrantPermanentDie(4, "test"));
            Assert.AreEqual(5, Loadout.DieFaces.Count);
        }

        [Test]
        public void SetVitalityTo20_AtCap_DoesNotExceedMaxDice()
        {
            // Önce zar tavanını doldur (1 → 5)
            for (int i = 0; i < 4; i++)
            {
                Assert.IsTrue(Loadout.GrantPermanentDie(4, "test"));
            }

            Assert.AreEqual(5, Loadout.DieFaces.Count);

            // Dayanıklılık 20'ye çıkarıldığında tavan aşılmamalı
            PlayerStats.Set(StatType.Vitality, 20);

            Assert.LessOrEqual(Loadout.DieFaces.Count, Loadout.AbsoluteMaxDice);
            Assert.AreEqual(5, Loadout.DieFaces.Count);
            // Tavandayken verilemeyen eşikler de tüketilmiş sayılır
            Assert.AreEqual(2, PlayerStats.VitalityDiceGranted);
        }

        [Test]
        public void SetVitalityTo20_FromReset_CountRemainsWithinMaxDice()
        {
            PlayerStats.Set(StatType.Vitality, 20);

            Assert.LessOrEqual(Loadout.DieFaces.Count, Loadout.AbsoluteMaxDice);
            Assert.AreEqual(3, Loadout.DieFaces.Count);
        }

        [Test]
        public void SetVitalityTo15_WhenAlreadyAtFourDice_CapsAtFive()
        {
            // Başlangıçtaki 1 zara 3 zar daha ekleyerek 4 zara ulaş
            for (int i = 0; i < 3; i++)
            {
                Assert.IsTrue(Loadout.GrantPermanentDie(4, "test"));
            }

            Assert.AreEqual(4, Loadout.DieFaces.Count);

            // Vitality 15 normalde +2 zar hakkı verir; ancak 4 zar varken sadece 1 eklenip 5'te durmalı
            PlayerStats.Set(StatType.Vitality, 15);

            Assert.AreEqual(5, Loadout.DieFaces.Count);
            Assert.AreEqual(2, PlayerStats.VitalityDiceGranted);
        }
    }
}
