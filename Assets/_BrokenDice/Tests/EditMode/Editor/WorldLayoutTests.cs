using BrokenDice.Dungeons;
using NUnit.Framework;

namespace BrokenDice.Tests.EditMode
{
    /// <summary>
    /// Dünya düzeni yardımcılarını test eder: bölüm numarası ↔ dünya/sıra dönüşümü ve
    /// eski düzenden (ör. dünya başına 5 bölüm) yeni düzene (9 bölüm) kayıt göçü.
    /// </summary>
    [TestFixture]
    public class WorldLayoutTests
    {
        [TestCase(1, 1, 1)]
        [TestCase(9, 1, 9)]
        [TestCase(10, 2, 1)]
        [TestCase(18, 2, 9)]
        public void WorldAndIndex_NineDungeonsPerWorld(int number, int world, int index)
        {
            Assert.AreEqual(world, WorldGenerator.WorldOf(number, 9));
            Assert.AreEqual(index, WorldGenerator.IndexInWorld(number, 9));
        }

        [TestCase(1, 1)]   // 1-1 → 1-1
        [TestCase(3, 5)]   // 1-3 → 1-5 (orantılı)
        [TestCase(4, 7)]   // 1-4 → 1-7
        [TestCase(5, 9)]   // 1-5 boss → 1-9 boss
        [TestCase(6, 10)]  // 2-1 → 2-1
        [TestCase(10, 18)] // 2-5 boss → 2-9 boss
        [TestCase(11, 19)] // 3-1 → 3-1
        public void Remap_FiveToNine_KeepsWorldAndBoss(int oldNumber, int expected)
        {
            Assert.AreEqual(expected, WorldGenerator.RemapDungeonNumber(oldNumber, 5, 9));
        }

        [Test]
        public void Remap_SameLayout_Unchanged()
        {
            for (int n = 1; n <= 30; n++) Assert.AreEqual(n, WorldGenerator.RemapDungeonNumber(n, 9, 9));
        }

        [Test]
        public void Remap_NeverMovesToAnotherWorld()
        {
            for (int n = 1; n <= 25; n++)
            {
                int mapped = WorldGenerator.RemapDungeonNumber(n, 5, 9);
                Assert.AreEqual(WorldGenerator.WorldOf(n, 5), WorldGenerator.WorldOf(mapped, 9), $"Bölüm {n}");
            }
        }
    }
}
