using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Clube.Core.Tests
{
    /// <summary>GL903: the game's species sticks, the whittling recipe and the "any stick" inputs, as assets.</summary>
    public class SpeciesStickAssetTests
    {
        private const string Config = "Assets/Config/";
        private static readonly string[] StickIds = { "stick", "pine-stick", "maple-stick", "yew-stick" };

        private ItemCatalog catalog;
        private PriceList prices;
        private ItemGroup sticks;

        [OneTimeSetUp]
        public void Load()
        {
            catalog = AssetDatabase.LoadAssetAtPath<ItemCatalog>(Config + "Items/ItemCatalog.asset");
            prices = AssetDatabase.LoadAssetAtPath<PriceList>(Config + "Economy/Merchant prices.asset");
            sticks = AssetDatabase.LoadAssetAtPath<ItemGroup>(Config + "Items/Sticks (group).asset");
        }

        private ItemDefinition Item(string id)
        {
            ItemDefinition item = catalog.Find(id);
            Assert.IsNotNull(item, "the item " + id);
            return item;
        }

        [Test]
        public void OldStickId_IsTheBirchStick()
        {
            ItemDefinition birch = AssetDatabase.LoadAssetAtPath<ItemDefinition>(Config + "Items/Stick.asset");
            Assert.AreEqual("stick", birch.Id, "Old saves load their sticks by this id.");
            Assert.AreEqual("Birch stick", birch.DisplayName);
            Assert.AreSame(birch, Item("stick"));
        }

        [Test]
        public void StickGroup_HoldsTheFourSpecies_InTierOrder()
        {
            Assert.IsNotNull(sticks);
            CollectionAssert.AreEqual(StickIds.Append("common-stick").ToArray(), sticks.Members.Select(item => item.Id).ToArray());
        }

        [Test]
        public void CommonStick_IsAWorseStickThanBirch()
        {
            ItemDefinition common = Item("common-stick");
            Assert.AreEqual("Common stick", common.DisplayName);
            Assert.AreEqual(ItemType.Organic, common.Type);
            Assert.AreEqual(0.8f, common.GatheredQuality, 1e-4f);
            Assert.AreEqual(1f, Item("stick").GatheredQuality, 1e-4f);
            Assert.Less(prices.PriceOf(new ItemStack(common, 12), 12), prices.PriceOf(new ItemStack(Item("stick"), 12), 12));
        }

        [Test]
        public void NoBowOrArrowRecipe_TakesACommonStick()
        {
            ItemDefinition common = Item("common-stick");
            int found = 0;
            foreach (string guid in AssetDatabase.FindAssets("t:Recipe", new[] { Config + "Recipes" }))
            {
                var recipe = AssetDatabase.LoadAssetAtPath<Recipe>(AssetDatabase.GUIDToAssetPath(guid));
                if (recipe.Output.Item is BowDefinition || recipe.Output.Item is ArrowDefinition)
                {
                    found++;
                    Assert.IsFalse(recipe.Takes(common), recipe.name);
                }
            }
            Assert.Greater(found, 30);
        }

        [Test]
        public void EachWood_WhittlesItsOwnStick()
        {
            var whittle = AssetDatabase.LoadAssetAtPath<Recipe>(Config + "Recipes/Whittle sticks.asset");
            var station = new CraftingStation(StationKind.Worktop, new[] { whittle });
            string[] woods = { "wood", "pine-wood", "maple-wood", "yew-wood" };
            for (int i = 0; i < woods.Length; i++)
            {
                ItemDefinition wood = Item(woods[i]);
                Recipe made = station.Recipes.Single(recipe => recipe.Takes(wood));
                Assert.AreSame(Item(StickIds[i]), made.Output.Item, woods[i]);
            }
        }

        [Test]
        public void EveryRecipeThatTakesSticks_TakesAnyStick()
        {
            int found = 0;
            foreach (string guid in AssetDatabase.FindAssets("t:Recipe", new[] { Config + "Recipes" }))
            {
                var recipe = AssetDatabase.LoadAssetAtPath<Recipe>(AssetDatabase.GUIDToAssetPath(guid));
                if (recipe.Output.Item is BowDefinition || recipe.Output.Item is ArrowDefinition || recipe.Output.Item is FluteDefinition)
                {
                    continue; // GL904, GL932: a bow, an arrow's shaft and a flute are one species (ArcheryTests, FluteFireflyTests)
                }
                foreach (ItemAmount input in recipe.Inputs)
                {
                    if (input.Item != null && sticks.Contains(input.Item))
                    {
                        found++;
                        Assert.AreSame(sticks, input.Group, recipe.name);
                    }
                }
            }
            Assert.Greater(found, 20, "The torch, the charcoal and the tools all take sticks.");
        }

        [Test]
        public void HigherTierSticks_SellForMore()
        {
            float last = 0f;
            foreach (string id in StickIds)
            {
                float price = prices.PriceOf(new ItemStack(Item(id), 1), 1);
                Assert.Greater(price, last, id);
                last = price;
            }
        }
    }
}
