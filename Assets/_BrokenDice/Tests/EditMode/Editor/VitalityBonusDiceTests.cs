using System.Collections.Generic;
using BrokenDice.Boons;
using BrokenDice.Core;
using NUnit.Framework;

namespace BrokenDice.Tests.EditMode
{
    /// <summary>
    /// Dayanıklılık (Vitality) eşiklerinden kazanılan kalıcı bonus zar hesaplamasını
    /// ve SyncVitalityDice tek seferlik hak tüketimini test eder.
    /// </summary>
    [TestFixture]
    public class VitalityBonusDiceTests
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

        [TestCase(5, 0)]
        [TestCase(9, 0)]
        [TestCase(10, 1)]
        [TestCase(14, 1)]
        [TestCase(15, 2)]
        [TestCase(20, 2)]
        public void VitalityBonusDice_ReturnsExpectedBonusForLevel(int vitality, int expectedBonusDice)
        {
            Assert.AreEqual(expectedBonusDice, PlayerStats.VitalityBonusDice(vitality));
        }

        [Test]
        public void VitalityThresholds_GrantDiceOncePerThresholdAndRepeatedSyncAddsNone()
        {
            // Reset sonrası 1 başlangıç zarı ve 0 tüketilmiş Dayanıklılık zarı olmalı
            Assert.AreEqual(1, Loadout.DieFaces.Count);
            Assert.AreEqual(0, PlayerStats.VitalityDiceGranted);

            // 10. seviyede ilk bonus zar eklenmeli
            PlayerStats.Set(StatType.Vitality, 10);
            Assert.AreEqual(2, Loadout.DieFaces.Count);
            Assert.AreEqual(1, PlayerStats.VitalityDiceGranted);

            // 14. seviyede yeni eşik açılmadığı için zar sayısı değişmemeli
            PlayerStats.Set(StatType.Vitality, 14);
            Assert.AreEqual(2, Loadout.DieFaces.Count);
            Assert.AreEqual(1, PlayerStats.VitalityDiceGranted);

            // 15. seviyede ikinci bonus zar eklenmeli
            PlayerStats.Set(StatType.Vitality, 15);
            Assert.AreEqual(3, Loadout.DieFaces.Count);
            Assert.AreEqual(2, PlayerStats.VitalityDiceGranted);

            // Tekrar SyncVitalityDice() çağrılması yeni zar eklememeli
            bool addedAgain = PlayerStats.SyncVitalityDice();
            Assert.IsFalse(addedAgain);
            Assert.AreEqual(3, Loadout.DieFaces.Count);
            Assert.AreEqual(2, PlayerStats.VitalityDiceGranted);
        }

        [Test]
        public void SetVitality_SameThresholdTwiceOrAfterLowering_DoesNotGrantAgain()
        {
            PlayerStats.Set(StatType.Vitality, 10);
            Assert.AreEqual(2, Loadout.DieFaces.Count);

            // Aynı seviyeye tekrar set etmek yeni zar vermemeli
            PlayerStats.Set(StatType.Vitality, 10);
            Assert.AreEqual(2, Loadout.DieFaces.Count);

            // Seviye düşürülüp (geliştirici paneli vb.) tekrar 10'a çıkarılınca eşik ikinci kez verilmemeli
            PlayerStats.Set(StatType.Vitality, 5);
            PlayerStats.Set(StatType.Vitality, 10);
            Assert.AreEqual(2, Loadout.DieFaces.Count);
            Assert.AreEqual(1, PlayerStats.VitalityDiceGranted);
        }

        [Test]
        public void SyncVitalityDice_AfterReloadWithConsumedCounter_AddsNoDice()
        {
            // Kayıttan yükleme benzetimi: Dayanıklılık 15, iki eşik zaten tüketilmiş, 3 zar
            PlayerStats.Load(5, 5, 5, 15);
            PlayerStats.LoadVitalityDiceGranted(2);
            Loadout.Load(new[] { 4, 4, 4 }, null, null);

            bool added = PlayerStats.SyncVitalityDice();

            Assert.IsFalse(added);
            Assert.AreEqual(3, Loadout.DieFaces.Count);
            Assert.AreEqual(2, PlayerStats.VitalityDiceGranted);
        }

        [Test]
        public void SyncVitalityDice_AtCap_ConsumesThresholdsWithoutAddingDice()
        {
            // Zar tavanı doluyken eşikler tüketilmiş sayılmalı, zar eklenmemeli
            Loadout.Load(new[] { 4, 4, 4, 4, 4 }, null, null);
            PlayerStats.Load(5, 5, 5, 15);

            bool added = PlayerStats.SyncVitalityDice();

            Assert.IsFalse(added);
            Assert.AreEqual(Loadout.AbsoluteMaxDice, Loadout.DieFaces.Count);
            Assert.AreEqual(2, PlayerStats.VitalityDiceGranted);
        }
    }
}
