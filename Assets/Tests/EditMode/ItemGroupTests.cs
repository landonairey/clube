using NUnit.Framework;
using UnityEngine;

namespace Clube.Core.Tests
{
    /// <summary>GL903: a recipe input that takes any of a group of items (any stick), next to exact inputs.</summary>
    public class ItemGroupTests
    {
        private ItemDefinition birch;
        private ItemDefinition pine;
        private ItemDefinition maple;
        private ItemDefinition yew;
        private ItemDefinition stone;
        private ItemDefinition pick;
        private ItemDefinition bow;
        private ItemGroup sticks;
        private Recipe makePick;
        private Recipe makeBow;

        [SetUp]
        public void SetUp()
        {
            birch = ItemDefinition.Create("stick", "Birch stick");
            pine = ItemDefinition.Create("pine-stick", "Pine stick");
            maple = ItemDefinition.Create("maple-stick", "Maple stick");
            yew = ItemDefinition.Create("yew-stick", "Yew stick");
            stone = ItemDefinition.Create("stone", "Stone");
            pick = ItemDefinition.Create("stone-pick", "Stone pick", maxStack: 1);
            bow = ItemDefinition.Create("yew-bow", "Yew bow", maxStack: 1);
            sticks = ItemGroup.Create("Stick", birch, pine, maple, yew);
            makePick = Recipe.Create(StationKind.Worktop, new ItemAmount(pick, 1), RecipeWork.Strikes, 2f,
                new ItemAmount(stone, 1), new ItemAmount(sticks, 3));
            makeBow = Recipe.Create(StationKind.Worktop, new ItemAmount(bow, 1), RecipeWork.Strikes, 2f, new ItemAmount(yew, 3));
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(makePick);
            Object.DestroyImmediate(makeBow);
            Object.DestroyImmediate(sticks);
            foreach (ItemDefinition item in new[] { birch, pine, maple, yew, stone, pick, bow })
            {
                Object.DestroyImmediate(item);
            }
        }

        [Test]
        public void GroupInput_AcceptsEveryMember_AndNothingElse()
        {
            ItemAmount input = makePick.Inputs[1];
            Assert.IsTrue(input.Accepts(birch) && input.Accepts(pine) && input.Accepts(maple) && input.Accepts(yew));
            Assert.IsFalse(input.Accepts(stone));
            Assert.IsFalse(input.Accepts(null));
            Assert.AreSame(birch, input.Item, "The first member stands for the group.");
            Assert.AreEqual("Stick", input.DisplayName);
            Assert.IsTrue(makePick.Takes(yew) && makePick.Takes(stone));
        }

        [Test]
        public void ExactInput_TakesOnlyItsOwnItem()
        {
            Assert.IsTrue(makeBow.Takes(yew));
            Assert.IsFalse(makeBow.Takes(birch), "A yew bow needs yew sticks.");
            var held = new Inventory(4);
            held.Add(birch, 2);
            held.Add(yew, 2);
            Assert.IsFalse(makeBow.HasInputs(held), "Two yew sticks are short, whatever else is held.");
            held.Add(yew, 1);
            Assert.IsTrue(makeBow.HasInputs(held));
        }

        [Test]
        public void GroupInput_CountsAMixOfSpecies()
        {
            var held = new Inventory(4);
            held.Add(stone, 1);
            held.Add(birch, 1);
            held.Add(maple, 1);
            Assert.IsFalse(makePick.HasInputs(held), "Two sticks of three.");
            held.Add(pine, 1);
            Assert.IsTrue(makePick.HasInputs(held), "Birch, maple and pine make three sticks.");
            Assert.AreEqual(3, held.Count(makePick.Inputs[1]));
        }

        [Test]
        public void Station_LoadsAndCraftsWithMixedSticks_AndUsesUpExactlyTheCount()
        {
            var station = new CraftingStation(StationKind.Worktop, new[] { makePick }, inputSlots: 5);
            var player = new Inventory(8);
            player.Add(stone, 1);
            player.Add(pine, 2);
            player.Add(yew, 2);
            station.Chosen = makePick;
            station.LoadFor(makePick, player);
            Assert.AreEqual(4, station.Input.Count(makePick.Inputs[1]), "Every stick goes in (a full load).");
            for (int strikes = 0; strikes < 50 && station.Strike(); strikes++) { }
            Assert.AreEqual(1, station.Output.Count(pick), "Made from pine and yew sticks.");
            Assert.AreEqual(1, station.Input.Count(makePick.Inputs[1]), "Three of the four sticks were used.");
        }

        [Test]
        public void Station_ExactInput_DoesNotStartOnOtherSpecies()
        {
            var station = new CraftingStation(StationKind.Worktop, new[] { makeBow });
            station.Input.Add(birch, 3);
            Assert.IsFalse(station.Strike(), "Birch sticks don't make a yew bow.");
            station.Input.Add(yew, 3);
            for (int strikes = 0; strikes < 50 && station.Strike(); strikes++) { }
            Assert.AreEqual(1, station.Output.Count(bow));
            Assert.AreEqual(3, station.Input.Count(birch), "The birch sticks are untouched.");
        }

        [Test]
        public void SwapOutputs_WhittleEachWoodIntoItsOwnStick()
        {
            ItemDefinition birchWood = ItemDefinition.Create("wood", "Birch wood");
            ItemDefinition yewWood = ItemDefinition.Create("yew-wood", "Yew wood");
            Recipe whittle = Recipe.Create(StationKind.Worktop, new ItemAmount(birch, 4), RecipeWork.Strikes, 1f, new ItemAmount(birchWood, 1))
                .WithSwap(birchWood, yewWood, 1.6f, yew);
            var station = new CraftingStation(StationKind.Worktop, new[] { whittle });
            Assert.AreEqual(2, station.Recipes.Count);
            Assert.AreSame(birch, station.Recipes[0].Output.Item);
            Assert.AreSame(yew, station.Recipes[1].Output.Item, "Yew wood whittles into yew sticks.");
            Assert.AreEqual(4, station.Recipes[1].Output.Count);
            Object.DestroyImmediate(whittle);
            Object.DestroyImmediate(birchWood);
            Object.DestroyImmediate(yewWood);
        }

        [Test]
        public void APickedGroupMember_IsTheOnlyOneLoaded()
        {
            // GL966: the Stick dropdown set to maple loads maple sticks, and sends birch ones back.
            var station = new CraftingStation(StationKind.Worktop, new[] { makePick });
            var items = new Inventory(10);
            items.Add(stone, 1);
            items.Add(birch, 3);
            items.Add(maple, 3);
            station.LoadFor(makePick, items);
            station.SetGroupPick(sticks, maple);

            station.LoadFor(makePick, items);

            Assert.AreEqual(3, station.Input.Count(maple));
            Assert.AreEqual(0, station.Input.Count(birch));
            Assert.AreEqual(3, items.Count(birch));
            Assert.IsTrue(station.CanFill(makePick, items));
        }
    }
}
