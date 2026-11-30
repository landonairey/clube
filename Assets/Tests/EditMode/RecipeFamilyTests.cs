using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace Clube.Core.Tests
{
    /// <summary>GL920: recipes in a family are one station entry, picked by a dropdown per axis.</summary>
    public class RecipeFamilyTests
    {
        private readonly List<Object> made = new List<Object>();
        private ItemDefinition stone, flint, birch, yew, stoneHead, flintHead;
        private RecipeFamily heads, arrows;
        private Recipe knapStone, knapFlint, birchPlain, birchStone, yewPlain, yewStone, bow;

        private T Keep<T>(T item) where T : Object
        {
            made.Add(item);
            return item;
        }

        private ItemDefinition Item(string id) => Keep(ItemDefinition.Create(id, id));

        [SetUp]
        public void SetUp()
        {
            stone = Item("stone");
            flint = Item("flint");
            birch = Item("stick");
            yew = Item("yew-stick");
            stoneHead = Item("stone-arrowhead");
            flintHead = Item("flint-arrowhead");
            heads = Keep(RecipeFamily.Create("Arrowheads", "Material"));
            arrows = Keep(RecipeFamily.Create("Arrows", "Arrowhead", "Stick"));
            knapStone = Make(stoneHead, 4, heads, new[] { "Stone" }, (stone, 1));
            knapFlint = Make(flintHead, 8, heads, new[] { "Flint" }, (flint, 1));
            birchPlain = Make(Item("birch-arrow"), 4, arrows, new[] { "None", "Birch" }, (birch, 1));
            birchStone = Make(Item("birch-stone-arrow"), 4, arrows, new[] { "Stone", "Birch" }, (birch, 1), (stoneHead, 4));
            yewPlain = Make(Item("yew-arrow"), 4, arrows, new[] { "None", "Yew" }, (yew, 1));
            yewStone = Make(Item("yew-stone-arrow"), 4, arrows, new[] { "Stone", "Yew" }, (yew, 1), (stoneHead, 4));
            bow = Make(Item("bow"), 1, null, new string[0], (birch, 3));
        }

        private Recipe Make(ItemDefinition output, int count, RecipeFamily family, string[] choices, params (ItemDefinition Item, int Count)[] inputs)
        {
            var amounts = new ItemAmount[inputs.Length];
            for (int i = 0; i < inputs.Length; i++)
            {
                amounts[i] = new ItemAmount(inputs[i].Item, inputs[i].Count);
            }
            Recipe recipe = Keep(Recipe.Create(StationKind.Worktop, new ItemAmount(output, count), RecipeWork.Strikes, 3f, amounts));
            return family != null ? recipe.WithFamily(family, choices) : recipe;
        }

        [TearDown]
        public void TearDown()
        {
            foreach (Object item in made)
            {
                Object.DestroyImmediate(item);
            }
            made.Clear();
        }

        private CraftingStation Bench() => new CraftingStation(StationKind.Worktop,
            new[] { bow, knapStone, knapFlint, birchPlain, birchStone, yewPlain, yewStone }, 4);

        [Test]
        public void Station_ListsOneEntryPerFamily_ItsFirstRecipe()
        {
            CraftingStation bench = Bench();
            CollectionAssert.AreEqual(new[] { bow, knapStone, birchPlain }, bench.ListedRecipes());
            CollectionAssert.AreEqual(new[] { knapStone, knapFlint }, bench.Choices(knapStone));
            CollectionAssert.AreEqual(new[] { birchPlain, birchStone, yewPlain, yewStone }, bench.Choices(birchPlain));
            Assert.AreSame(birchPlain, bench.Listed(yewStone));
            Assert.AreSame(bow, bench.Listed(bow));
        }

        [Test]
        public void EachStation_OffersOnlyTheFamilyRecipesItCanWork()
        {
            // The anvil's Arrowheads entry lists only its own (metal) recipes; here, a station given only flint knapping.
            var other = new CraftingStation(StationKind.Worktop, new[] { knapFlint });
            CollectionAssert.AreEqual(new[] { knapFlint }, other.ListedRecipes());
            CollectionAssert.AreEqual(new[] { knapFlint }, other.Choices(knapFlint));
        }

        [Test]
        public void Options_EachOnce_InOrder()
        {
            var members = new[] { birchPlain, birchStone, yewPlain, yewStone };
            CollectionAssert.AreEqual(new[] { "None", "Stone" }, RecipeFamily.Options(members, 0));
            CollectionAssert.AreEqual(new[] { "Birch", "Yew" }, RecipeFamily.Options(members, 1));
        }

        [Test]
        public void Pick_KeepsTheOtherAxes()
        {
            var members = new[] { birchPlain, birchStone, yewPlain, yewStone };
            Assert.AreSame(yewStone, RecipeFamily.Pick(members, yewPlain, 0, "Stone"), "yew stays yew");
            Assert.AreSame(birchStone, RecipeFamily.Pick(members, yewStone, 1, "Birch"), "stone stays stone");
            Assert.AreSame(knapFlint, RecipeFamily.Pick(new[] { knapStone, knapFlint }, knapStone, 0, "Flint"));
            Assert.IsNull(RecipeFamily.Pick(members, birchPlain, 0, "Steel"));
        }

        [Test]
        public void VariantFor_PrefersACompleteSet()
        {
            CraftingStation bench = Bench();
            var items = new Inventory(8);
            items.Add(yew, 2);
            items.Add(stoneHead, 2);
            Assert.AreSame(yewPlain, bench.VariantFor(birchPlain, items), "two stone arrowheads aren't four: plain yew arrows");
            items.Add(stoneHead, 2);
            Assert.AreSame(yewStone, bench.VariantFor(birchPlain, items));
            items.Add(flint, 1);
            Assert.AreSame(knapStone, bench.VariantFor(knapStone, new Inventory(2)), "nothing held: the first");
            Assert.AreSame(knapFlint, bench.VariantFor(knapStone, items));
        }

        [Test]
        public void CanFill_CountsHeldAndLoaded()
        {
            CraftingStation bench = Bench();
            var items = new Inventory(8);
            items.Add(birch, 1);
            Assert.IsTrue(bench.CanFill(birchPlain, items));
            Assert.IsFalse(bench.CanFill(birchStone, items));
            bench.Input.Add(stoneHead, 4);
            Assert.IsTrue(bench.CanFill(birchStone, items));
        }

        [Test]
        public void EachChoice_MakesItsOwnItemAndCount()
        {
            CraftingStation bench = Bench();
            bench.Chosen = knapFlint;
            bench.Input.Add(flint, 1);
            for (int i = 0; i < 10 && bench.Output[0].IsEmpty; i++)
            {
                bench.Strike();
            }
            Assert.AreSame(flintHead, bench.Output[0].Item);
            Assert.AreEqual(8, bench.Output[0].Count);
        }
    }
}
