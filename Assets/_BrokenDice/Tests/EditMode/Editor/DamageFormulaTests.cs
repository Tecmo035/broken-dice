using System;
using System.Reflection;
using BrokenDice.Combat;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace BrokenDice.Tests.EditMode
{
    /// <summary>
    /// Hasar formülü (DamageCalculator), null çarpan varsayılanları ve
    /// CombatModifiers üzerinde Kader Payı (FateMultiplier) alan/özelliğinin bulunmadığını test eder.
    /// Formül: Max(1, RoundToInt((10 + Güç) × (1 + (sonuç − 1) × 0,2) × Eşya × Lütuf [× Kritik])).
    /// </summary>
    [TestFixture]
    public class DamageFormulaTests
    {
        private GameObject _modifiersGo;
        private CombatModifiers _modifiers;

        [SetUp]
        public void SetUp()
        {
            // Gizli ve kaydedilmeyen geçici nesne: açık sahneyi kirletmez (dirty işaretlemez)
            _modifiersGo = EditorUtility.CreateGameObjectWithHideFlags(
                "DamageFormulaTests_CombatModifiers", HideFlags.HideAndDontSave, typeof(CombatModifiers));
            _modifiers = _modifiersGo.GetComponent<CombatModifiers>();

            // EditMode'da Awake çağrılmaz; anlık değerler 0 kalmasın diye tabanı (1/1/2/0) elle yükle
            _modifiers.ResetToBase();
        }

        [TearDown]
        public void TearDown()
        {
            if (_modifiersGo != null)
            {
                UnityEngine.Object.DestroyImmediate(_modifiersGo);
                _modifiersGo = null;
                _modifiers = null;
            }
        }

        [Test]
        public void ResetToBase_LoadsNeutralDefaults()
        {
            // Taban değerler: Güç 0, Eşya 1, Lütuf 1, Kritik 2, kritik yüz bonusu 0
            Assert.AreEqual(0f, _modifiers.StrengthBonus);
            Assert.AreEqual(1f, _modifiers.ItemMultiplier);
            Assert.AreEqual(1f, _modifiers.BuffMultiplier);
            Assert.AreEqual(2f, _modifiers.CriticalMultiplier);
            Assert.AreEqual(0, _modifiers.CritFaceBonus);
        }

        [Test]
        public void Calculate_NonCriticalRollWithModifiers_MatchesExpectedFormula()
        {
            // (10 + 2) * (1 + (3 - 1) * 0.2) * 1.5 * 1.2 = 12 * 1.4 * 1.5 * 1.2 = 30.24 -> 30
            _modifiers.StrengthBonus = 2f;
            _modifiers.ItemMultiplier = 1.5f;
            _modifiers.BuffMultiplier = 1.2f;
            _modifiers.CriticalMultiplier = 2f;
            _modifiers.CritFaceBonus = 0;

            int damage = DamageCalculator.Calculate(3, 6, _modifiers, out bool isCritical);

            Assert.IsFalse(isCritical);
            Assert.AreEqual(30, damage);
        }

        [Test]
        public void Calculate_CriticalRollWithModifiers_AppliesCriticalMultiplier()
        {
            // (10 + 2) * (1 + (6 - 1) * 0.2) * 1.5 * 1.2 * 2 = 12 * 2.0 * 1.5 * 1.2 * 2 = 86.4 -> 86
            _modifiers.StrengthBonus = 2f;
            _modifiers.ItemMultiplier = 1.5f;
            _modifiers.BuffMultiplier = 1.2f;
            _modifiers.CriticalMultiplier = 2f;
            _modifiers.CritFaceBonus = 0;

            int damage = DamageCalculator.Calculate(6, 6, _modifiers, out bool isCritical);

            Assert.IsTrue(isCritical);
            Assert.AreEqual(86, damage);
        }

        [Test]
        public void Calculate_CustomCriticalMultiplier_IsUsed()
        {
            // d20, sonuç 20: 10 * (1 + 19 * 0.2) * 3 = 10 * 4.8 * 3 = 144
            _modifiers.CriticalMultiplier = 3f;

            int damage = DamageCalculator.Calculate(20, 20, _modifiers, out bool isCritical);

            Assert.IsTrue(isCritical);
            Assert.AreEqual(144, damage);
        }

        [Test]
        public void Calculate_NullModifiers_UsesDefaultValues()
        {
            // Güç=0, Eşya=1, Lütuf=1, Kritik=2 -> 10 * 1.4 * 1 * 1 = 14
            int damage = DamageCalculator.Calculate(3, 6, null, out bool isCritical);

            Assert.IsFalse(isCritical);
            Assert.AreEqual(14, damage);
        }

        [Test]
        public void Calculate_NullModifiersOnMaxFace_TriggersDefaultCriticalMultiplier()
        {
            // 10 * 2.0 * 1 * 1 * 2 = 40
            int damage = DamageCalculator.Calculate(6, 6, null, out bool isCritical);

            Assert.IsTrue(isCritical);
            Assert.AreEqual(40, damage);
        }

        [Test]
        public void Calculate_WithCritFaceBonus_LowersCriticalThreshold()
        {
            _modifiers.StrengthBonus = 0f;
            _modifiers.ItemMultiplier = 1f;
            _modifiers.BuffMultiplier = 1f;
            _modifiers.CriticalMultiplier = 2f;
            _modifiers.CritFaceBonus = 1;

            // d6 için CritFaceBonus=1 olduğundan 5 ve üstü kritik sayılmalı
            int critDamage = DamageCalculator.Calculate(5, 6, _modifiers, out bool roll5IsCrit);
            int normalDamage = DamageCalculator.Calculate(4, 6, _modifiers, out bool roll4IsCrit);

            Assert.IsTrue(roll5IsCrit);
            Assert.AreEqual(36, critDamage); // 10 * 1.8 * 2 = 36
            Assert.IsFalse(roll4IsCrit);
            Assert.AreEqual(16, normalDamage); // 10 * 1.6 = 16
        }

        // Kesin ikili değerlerle .5 durumu: Mathf.RoundToInt banker's rounding (en yakın çifte) yapar
        [TestCase(0.5f, 10)] // 10.5 -> 10
        [TestCase(1.5f, 12)] // 11.5 -> 12
        public void Calculate_HalfwayValues_UseBankersRounding(float strengthBonus, int expected)
        {
            _modifiers.StrengthBonus = strengthBonus;

            int damage = DamageCalculator.Calculate(1, 6, _modifiers, out bool isCritical);

            Assert.IsFalse(isCritical);
            Assert.AreEqual(expected, damage);
        }

        [Test]
        public void Calculate_ZeroMultiplier_ClampsDamageToMinimumOfOne()
        {
            _modifiers.StrengthBonus = 0f;
            _modifiers.ItemMultiplier = 0f;
            _modifiers.BuffMultiplier = 1f;
            _modifiers.CriticalMultiplier = 2f;
            _modifiers.CritFaceBonus = 0;

            int damage = DamageCalculator.Calculate(1, 6, _modifiers, out bool isCritical);

            Assert.IsFalse(isCritical);
            Assert.AreEqual(1, damage);
        }

        [Test]
        public void CombatModifiers_DoesNotHaveFateMultiplierPropertyOrField()
        {
            // Yansıma ile Kader Payı (FateMultiplier / fateMultiplier) özelliğinin ve alanının kaldırıldığını doğrula
            BindingFlags flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;
            Type type = typeof(CombatModifiers);

            Assert.IsNull(type.GetProperty("FateMultiplier", flags), "CombatModifiers üzerinde FateMultiplier özelliği olmamalı.");
            Assert.IsNull(type.GetField("fateMultiplier", flags), "CombatModifiers üzerinde fateMultiplier alanı olmamalı.");
            Assert.IsNull(type.GetField("<FateMultiplier>k__BackingField", flags), "FateMultiplier için arka plan alanı olmamalı.");
        }
    }
}
