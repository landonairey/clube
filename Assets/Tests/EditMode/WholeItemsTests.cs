using NUnit.Framework;

namespace Clube.Core.Tests
{
    /// <summary>GL910: pearls are counted in whole items; a part of one (an old save's) rounds down.</summary>
    public class WholeItemsTests
    {
        private static ItemDefinition Pearl()
        {
            return ItemDefinition.Create("pearl", "Pearl").WithWholeItems();
        }

        [Test]
        public void AStackOfAWholeItemHoldsNoPart()
        {
            ItemDefinition pearl = Pearl();
            var stack = new ItemStack(pearl, 3, part: 0.6f);
            Assert.AreEqual(3, stack.Count);
            Assert.AreEqual(3f, stack.Amount, 1e-6f);
            Assert.IsTrue(new ItemStack(pearl, 0, part: 0.7f).IsEmpty);

            ItemDefinition clay = ItemDefinition.Create("clay", "Clay");
            Assert.AreEqual(2.5f, new ItemStack(clay, 2, part: 0.5f).Amount, 1e-6f);
        }

        [Test]
        public void AddingAPartOfAWholeItemAddsOnlyTheWholeOnes()
        {
            ItemDefinition pearl = Pearl();
            var items = new Inventory(4);
            items.Add(pearl, 2, part: 0.5f);
            items.Add(pearl, 0, part: 0.9f);
            Assert.AreEqual(2f, items[0].Amount, 1e-6f);
            Assert.IsTrue(items[1].IsEmpty);
        }

        [Test]
        public void FractionalPearlsInAnOldSaveRoundDown()
        {
            ItemDefinition pearl = Pearl();
            var save = new StackSave { Item = "pearl", Count = 4, Part = 0.75f, Quality = 1f };
            ItemStack restored = StackSaving.Restore(save, id => id == "pearl" ? pearl : null, null);
            Assert.AreSame(pearl, restored.Item);
            Assert.AreEqual(4f, restored.Amount, 1e-6f);

            var onlyPart = new StackSave { Item = "pearl", Count = 0, Part = 0.4f, Quality = 1f };
            Assert.IsTrue(StackSaving.Restore(onlyPart, id => pearl, null).IsEmpty);
        }
    }
}
