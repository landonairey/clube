using NUnit.Framework;
using UnityEngine;

namespace Clube.Core.Tests
{
    /// <summary>Free crafting (GL918): the cheat's rules at a <see cref="CraftingStation"/>.</summary>
    public class FreeCraftingTests
    {
        private ItemDefinition ore;
        private ItemDefinition bun;
        private ItemDefinition charcoal;
        private Recipe smelt;

        [SetUp]
        public void SetUp()
        {
            ore = ItemDefinition.Create("copper-ore", "Copper ore");
            bun = ItemDefinition.Create("copper-bun", "Copper bun", maxStack: 4);
            charcoal = ItemDefinition.Create("charcoal", "Charcoal");
            // A time recipe locked behind a level far off.
            smelt = Recipe.Create(StationKind.Furnace, new ItemAmount(bun, 2), RecipeWork.Time, 6f, new ItemAmount(ore, 8))
                .WithUnlock(SkillType.Smelting, 5);
        }

        [TearDown]
        public void TearDown()
        {
            CraftingCheats.Free = false;
            Object.DestroyImmediate(smelt);
            Object.DestroyImmediate(ore);
            Object.DestroyImmediate(bun);
            Object.DestroyImmediate(charcoal);
        }

        private CraftingStation Furnace()
        {
            return new CraftingStation(StationKind.Furnace, new[] { smelt }, burnsFuel: true) { Learner = new SkillSet(), Quality = 0.5f };
        }

        [Test]
        public void EveryRecipeShowsUnlocked_OnlyWhileFree()
        {
            CraftingStation station = Furnace();
            Assert.IsFalse(station.IsUnlocked(smelt));
            Assert.IsFalse(station.IsInSight(smelt));

            CraftingCheats.Free = true;
            Assert.IsTrue(station.IsUnlocked(smelt));
            Assert.IsTrue(station.IsInSight(smelt));

            CraftingCheats.Free = false;
            Assert.IsFalse(station.IsUnlocked(smelt));
        }

        [Test]
        public void EachStrikeMakesThePickedBatch_AtTopQuality_WithNothingLoaded()
        {
            CraftingStation station = Furnace();
            CraftingCheats.Free = true;
            Assert.IsFalse(station.Strike(), "Nothing picked.");

            station.Chosen = smelt;
            int completed = 0;
            station.Completed += _ => completed++;
            Assert.IsTrue(station.Strike());
            Assert.IsTrue(station.Strike());
            Assert.AreEqual(4, station.Output[0].Count, "The full count, whatever the station's efficiency.");
            Assert.AreEqual(1f, station.Output[0].Quality, 1e-4f);
            Assert.AreEqual(2, completed);
            Assert.IsFalse(station.Strike(), "The output is full.");
            Assert.AreEqual(4, station.Output[0].Count);
        }

        [Test]
        public void NothingLoadedIsUsedUp()
        {
            CraftingStation station = Furnace();
            station.Input.Add(ore, 8);
            station.Fuel.Add(charcoal, 3);
            CraftingCheats.Free = true;
            station.Chosen = smelt;

            station.Tick(100f);
            Assert.IsTrue(station.Strike());

            Assert.AreEqual(8, station.Input.Count(ore));
            Assert.AreEqual(3, station.Fuel.Count(charcoal));
            Assert.AreEqual(2, station.Output[0].Count);
        }

        [Test]
        public void SwitchedOff_TheStationNeedsItsInputsAgain()
        {
            var anvil = Recipe.Create(StationKind.Anvil, new ItemAmount(charcoal, 1), RecipeWork.Strikes, 1f, new ItemAmount(ore, 1));
            var station = new CraftingStation(StationKind.Anvil, new[] { anvil });
            CraftingCheats.Free = true;
            station.Chosen = anvil;
            Assert.IsTrue(station.Strike());

            CraftingCheats.Free = false;
            Assert.IsFalse(station.Strike(), "No ore loaded.");
            station.Input.Add(ore, 1);
            Assert.IsTrue(station.Strike());
            Assert.AreEqual(0, station.Input.Count(ore));
            Object.DestroyImmediate(anvil);
        }

        [Test]
        public void ItemSearch_MatchesEveryWordTyped_SortedByName()
        {
            ItemDefinition[] items =
            {
                ItemDefinition.Create("stone-birch-arrow", "Stone Birch Arrow"),
                ItemDefinition.Create("bone-birch-arrow", "Bone Birch Arrow"),
                ItemDefinition.Create("birch-stick", "Birch Stick"),
            };

            CollectionAssert.AreEqual(new[] { items[2], items[1], items[0] }, ItemSearch.Matching(items, ""));
            CollectionAssert.AreEqual(new[] { items[1] }, ItemSearch.Matching(items, "arrow BON"));
            CollectionAssert.AreEqual(new[] { items[2], items[1], items[0] }, ItemSearch.Matching(items, "irc"));
            CollectionAssert.IsEmpty(ItemSearch.Matching(items, "bow"));
            foreach (ItemDefinition item in items)
            {
                Object.DestroyImmediate(item);
            }
        }
    }
}
