using System;
using System.Collections.Generic;
using System.Reflection;
using BrokenDice.Boons;
using BrokenDice.Core;
using NUnit.Framework;
using UnityEngine;

namespace BrokenDice.Tests.EditMode
{
    /// <summary>
    /// 1-1 ilk kez bitirildiğinde 2. kalıcı zarın (d4, "1-1 hikâye zarı") verilmesini,
    /// tekrar bitirişte verilmemesini, 5 zar tavanının korunmasını, geliştirici koşusunda
    /// verilmemesini ve eski kayıt dosyalarının uyumluluğunu test eder.
    /// </summary>
    [TestFixture]
    public class FirstDungeonDieTests
    {
        private List<int> _savedDieFaces;
        private List<RelicDefinition> _savedOwnedRelics;
        private List<RelicDefinition> _savedEquippedRelics;

        private int _savedHighestUnlocked;
        private List<int> _savedShards;
        private List<BoonDefinition> _savedFacePowers;
        private List<BoonDefinition> _savedChosenFacePowers;
        private bool _savedFirstDungeonDieGranted;

        [SetUp]
        public void SetUp()
        {
            // Mevcut statik Loadout ve GameProgress durumunu yedekle
            _savedDieFaces = new List<int>(Loadout.DieFaces);
            _savedOwnedRelics = new List<RelicDefinition>(Loadout.OwnedRelics);
            _savedEquippedRelics = new List<RelicDefinition>(Loadout.EquippedRelics);

            _savedHighestUnlocked = GameProgress.HighestUnlockedDungeon;
            _savedShards = new List<int>(GameProgress.Shards);
            _savedFacePowers = new List<BoonDefinition>(GameProgress.FacePowers);
            _savedChosenFacePowers = new List<BoonDefinition>(GameProgress.ChosenFacePowers);
            _savedFirstDungeonDieGranted = GameProgress.FirstDungeonDieGranted;

            Loadout.Reset();
            GameProgress.Reset();
        }

        [TearDown]
        public void TearDown()
        {
            // Statik durumu sıfırla ve test öncesi kopyaları geri yükle
            Loadout.Reset();
            GameProgress.Reset();

            Loadout.DieFaces.Clear();
            Loadout.DieFaces.AddRange(_savedDieFaces);
            Loadout.OwnedRelics.Clear();
            Loadout.OwnedRelics.AddRange(_savedOwnedRelics);
            Loadout.EquippedRelics.Clear();
            Loadout.EquippedRelics.AddRange(_savedEquippedRelics);

            GameProgress.Load(
                _savedHighestUnlocked,
                _savedShards,
                _savedFacePowers,
                _savedChosenFacePowers,
                _savedFirstDungeonDieGranted);
        }

        [Test]
        public void CompleteDungeon_FirstCompletionOf1_1_GrantsOneD4DieAndMarksFlag()
        {
            Assert.AreEqual(1, Loadout.DieFaces.Count);
            Assert.IsFalse(GameProgress.FirstDungeonDieGranted);

            bool granted = GameProgress.CompleteDungeon(GameProgress.FirstStoryDieDungeonNumber, false, 0, isDevRun: false);

            Assert.IsTrue(granted);
            Assert.AreEqual(2, Loadout.DieFaces.Count);
            CollectionAssert.AreEqual(new[] { 4, 4 }, Loadout.DieFaces);
            Assert.IsTrue(GameProgress.FirstDungeonDieGranted);
            Assert.AreEqual(2, GameProgress.HighestUnlockedDungeon);
        }

        [Test]
        public void CompleteDungeon_SecondCompletionOf1_1_DoesNotGrantAgain()
        {
            // İlk bitirişte 2. zar verilir
            bool firstGranted = GameProgress.CompleteDungeon(GameProgress.FirstStoryDieDungeonNumber, false, 0, isDevRun: false);
            Assert.IsTrue(firstGranted);
            Assert.AreEqual(2, Loadout.DieFaces.Count);

            // İkinci bitirişte tekrar zar verilmemeli
            bool secondGranted = GameProgress.CompleteDungeon(GameProgress.FirstStoryDieDungeonNumber, false, 0, isDevRun: false);

            Assert.IsFalse(secondGranted);
            Assert.AreEqual(2, Loadout.DieFaces.Count);
            Assert.IsTrue(GameProgress.FirstDungeonDieGranted);
        }

        [Test]
        public void CompleteDungeon_AtMaxDiceCap_DoesNotExceedFiveAndReturnsFalse()
        {
            // 5 zar tavanını doldur
            Loadout.Load(new[] { 4, 6, 8, 10, 12 }, null, null);
            Assert.AreEqual(Loadout.AbsoluteMaxDice, Loadout.DieFaces.Count);

            bool granted = GameProgress.CompleteDungeon(GameProgress.FirstStoryDieDungeonNumber, false, 0, isDevRun: false);

            Assert.IsFalse(granted);
            Assert.AreEqual(Loadout.AbsoluteMaxDice, Loadout.DieFaces.Count);
            CollectionAssert.AreEqual(new[] { 4, 6, 8, 10, 12 }, Loadout.DieFaces);
        }

        [Test]
        public void CompleteDungeon_InDevRun_DoesNotGrantDieAndDoesNotMarkFlag()
        {
            // Geliştirici koşusunda 1-1 bitirildiğinde zar verilmemeli ve bayrak yazılmamalı
            bool devGranted = GameProgress.CompleteDungeon(GameProgress.FirstStoryDieDungeonNumber, false, 0, isDevRun: true);

            Assert.IsFalse(devGranted);
            Assert.AreEqual(1, Loadout.DieFaces.Count);
            Assert.IsFalse(GameProgress.FirstDungeonDieGranted);
            Assert.AreEqual(1, GameProgress.HighestUnlockedDungeon);

            // Geliştirici koşusundan sonra normal 1-1 bitirildiğinde hak korunmuş olmalı ve zar verilmeli
            bool normalGranted = GameProgress.CompleteDungeon(GameProgress.FirstStoryDieDungeonNumber, false, 0, isDevRun: false);

            Assert.IsTrue(normalGranted);
            Assert.AreEqual(2, Loadout.DieFaces.Count);
            Assert.IsTrue(GameProgress.FirstDungeonDieGranted);
        }

        [Test]
        public void TryGrantFirstDungeonDie_NonFirstDungeon_DoesNotGrantOrMarkFlag()
        {
            bool granted = GameProgress.TryGrantFirstDungeonDie(2, isDevRun: false);

            Assert.IsFalse(granted);
            Assert.AreEqual(1, Loadout.DieFaces.Count);
            Assert.IsFalse(GameProgress.FirstDungeonDieGranted);
        }

        [TestCase(1, false, false, 1, true)]
        [TestCase(1, false, false, 4, true)]
        [TestCase(1, true, false, 2, false)]
        [TestCase(1, false, false, 5, false)]
        [TestCase(1, false, true, 1, false)]
        [TestCase(2, false, false, 1, false)]
        public void ShouldGrantFirstDungeonDie_EvaluatesPureDecisionRules(
            int dungeonNumber,
            bool alreadyGranted,
            bool isDevRun,
            int currentDiceCount,
            bool expected)
        {
            bool actual = GameProgress.ShouldGrantFirstDungeonDie(dungeonNumber, alreadyGranted, isDevRun, currentDiceCount);
            Assert.AreEqual(expected, actual);
        }

        [Test]
        public void Load_WithFirstDungeonDieAlreadyGranted_PreventsRegrant()
        {
            Loadout.Load(new[] { 4, 4 }, null, null);
            GameProgress.Load(2, null, null, null, firstDungeonDieGranted: true);

            bool granted = GameProgress.CompleteDungeon(GameProgress.FirstStoryDieDungeonNumber, false, 0, isDevRun: false);

            Assert.IsFalse(granted);
            Assert.AreEqual(2, Loadout.DieFaces.Count);
        }

        [Test]
        public void SaveData_OldJsonWithoutFirstDungeonDieGranted_DeserializesAsFalse()
        {
            // Eski sürüm kaydında firstDungeonDieGranted alanı bulunmaz; varsayılan false okunmalı
            const string legacyJson = "{\"version\":1,\"currency\":50,\"highestUnlocked\":2,\"dieFaces\":[4]}";

            Type saveDataType = typeof(SaveSystem).GetNestedType("SaveData", BindingFlags.NonPublic);
            Assert.IsNotNull(saveDataType, "SaveSystem.SaveData türü bulunamadı.");

            object deserialized = JsonUtility.FromJson(legacyJson, saveDataType);
            Assert.IsNotNull(deserialized);

            FieldInfo flagField = saveDataType.GetField("firstDungeonDieGranted", BindingFlags.Public | BindingFlags.Instance);
            Assert.IsNotNull(flagField, "SaveData üzerinde firstDungeonDieGranted alanı bulunamadı.");
            Assert.AreEqual(false, flagField.GetValue(deserialized));
        }
    }
}
