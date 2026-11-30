using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Clube.Core.Tests
{
    /// <summary>GL904: bows, arrowheads and arrows: their tuning order, the generated assets and their recipe counts.</summary>
    public class ArcheryTests
    {
        private const string Config = "Assets/Config/";
        private static readonly string[] StickIds = { "stick", "pine-stick", "maple-stick", "yew-stick" };

        private ItemCatalog catalog;
        private PriceList prices;
        private List<Recipe> bench;
        private List<Recipe> anvil;

        [OneTimeSetUp]
        public void Load()
        {
            catalog = AssetDatabase.LoadAssetAtPath<ItemCatalog>(Config + "Items/ItemCatalog.asset");
            prices = AssetDatabase.LoadAssetAtPath<PriceList>(Config + "Economy/Merchant prices.asset");
            bench = StationRecipes("Assets/Prefabs/Stations/Workbench.prefab");
            anvil = StationRecipes("Assets/Prefabs/Stations/Anvil.prefab");
        }

        // The recipes a station prefab offers, read from its serialized list.
        private static List<Recipe> StationRecipes(string prefab)
        {
            var root = AssetDatabase.LoadAssetAtPath<GameObject>(prefab);
            Assert.IsNotNull(root, prefab);
            foreach (MonoBehaviour component in root.GetComponents<MonoBehaviour>())
            {
                if (component != null && component.GetType().Name == "StationObject")
                {
                    SerializedProperty list = new SerializedObject(component).FindProperty("recipes");
                    var recipes = new List<Recipe>();
                    for (int i = 0; i < list.arraySize; i++)
                    {
                        recipes.Add(list.GetArrayElementAtIndex(i).objectReferenceValue as Recipe);
                    }
                    return recipes;
                }
            }
            Assert.Fail(prefab + " has no station");
            return null;
        }

        private ItemDefinition Item(string id)
        {
            ItemDefinition item = catalog.Find(id);
            Assert.IsNotNull(item, "the item " + id);
            return item;
        }

        [Test]
        public void ArrowDamage_RisesWithTip_ThenALittleWithShaft()
        {
            ArcheryWood[] woods = ArcheryTuning.Woods;
            ArcheryTip[] tips = ArcheryTuning.Tips;
            for (int w = 0; w < woods.Length; w++)
            {
                for (int t = 1; t < tips.Length; t++)
                {
                    Assert.Greater(ArcheryTuning.ArrowDamage(woods[w], tips[t]), ArcheryTuning.ArrowDamage(woods[w], tips[t - 1]), $"{woods[w].Name}: {tips[t].Name}");
                }
            }
            for (int t = 0; t < tips.Length; t++)
            {
                for (int w = 1; w < woods.Length; w++)
                {
                    float better = ArcheryTuning.ArrowDamage(woods[w], tips[t]), worse = ArcheryTuning.ArrowDamage(woods[w - 1], tips[t]);
                    Assert.Greater(better, worse, $"{tips[t].Name}: {woods[w].Name}");
                }
            }
            // Mostly the tip: the best shaft adds less than two steps of tip (flint, GL906, sits close between bone and copper).
            float shaftSpan = woods[woods.Length - 1].ShaftBonus - woods[0].ShaftBonus;
            for (int t = 2; t < tips.Length; t++)
            {
                Assert.Less(shaftSpan, tips[t].Damage - tips[t - 2].Damage, "the shaft's bonus is small against the tip's");
            }
        }

        [Test]
        public void BowRangeAndSpeed_RiseFromBirchToYew()
        {
            ArcheryWood[] woods = ArcheryTuning.Woods;
            CollectionAssert.AreEqual(new[] { "Birch", "Pine", "Maple", "Yew" }, woods.Select(wood => wood.Name).ToArray());
            for (int w = 1; w < woods.Length; w++)
            {
                Assert.Greater(woods[w].Range, woods[w - 1].Range);
                Assert.Greater(woods[w].ArrowSpeed, woods[w - 1].ArrowSpeed);
            }
        }

        [Test]
        public void Bows_AreAssets_WithTheirWoodsRange()
        {
            for (int w = 0; w < ArcheryTuning.Woods.Length; w++)
            {
                ArcheryWood wood = ArcheryTuning.Woods[w];
                var bow = Item(wood.Name.ToLowerInvariant() + "-bow") as BowDefinition;
                Assert.IsNotNull(bow, wood.Name + " bow is a bow");
                Assert.AreSame(Item(StickIds[w]), bow.Wood);
                Assert.AreEqual(wood.Range, bow.Range);
                Assert.AreEqual(wood.ArrowSpeed, bow.ArrowSpeed);
                Assert.AreEqual(wood.Shots, bow.MaxHits, bow.DisplayName + " wears out");
                Assert.AreEqual(1, bow.MaxStack);
                Assert.IsTrue(prices.TryGetPrice(bow, out int coins) && coins > 0, bow.DisplayName + " is priced");
            }
        }

        [Test]
        public void EachBow_TakesThreeOfItsOwnSticks_AndStringOrTwine_AtTheWorkbench()
        {
            var station = new CraftingStation(StationKind.Worktop, bench);
            List<Recipe> bows = station.Recipes.Where(recipe => recipe.Output.Item is BowDefinition).ToList();
            Assert.AreEqual(8, bows.Count, "4 bows, each with a string and a twine variant");
            ItemDefinition stringItem = Item("string"), twine = Item("twine");
            for (int w = 0; w < StickIds.Length; w++)
            {
                List<Recipe> made = bows.Where(recipe => ((BowDefinition)recipe.Output.Item).Wood == Item(StickIds[w])).ToList();
                Assert.AreEqual(2, made.Count, StickIds[w]);
                foreach (Recipe recipe in made)
                {
                    Assert.AreEqual(StationKind.Worktop, recipe.Station);
                    Assert.AreEqual(1, recipe.Output.Count);
                    ItemAmount sticks = recipe.Inputs.Single(input => input.Item == Item(StickIds[w]));
                    Assert.AreEqual(3, sticks.Count);
                    Assert.IsNull(sticks.Group, "an exact species, not any stick");
                    Assert.AreEqual(2, recipe.Inputs.Count);
                }
                Assert.IsTrue(made.Any(recipe => recipe.Inputs.Any(input => input.Item == stringItem && input.Count == 1)), "with string");
                Assert.IsTrue(made.Any(recipe => recipe.Inputs.Any(input => input.Item == twine && input.Count == 1)), "with twine");
            }
        }

        [TestCase("stone-arrowhead", "stone", 4, StationKind.Worktop)]
        [TestCase("bone-arrowhead", "bone", 6, StationKind.Worktop)]
        [TestCase("flint-arrowhead", "flint", 8, StationKind.Worktop)]
        [TestCase("copper-arrowhead", "copper-ingot", 24, StationKind.Anvil)]
        [TestCase("bronze-arrowhead", "bronze-ingot", 24, StationKind.Anvil)]
        [TestCase("iron-arrowhead", "iron-ingot", 24, StationKind.Anvil)]
        [TestCase("steel-arrowhead", "steel-ingot", 24, StationKind.Anvil)]
        public void Arrowheads_MakeTheUsersCounts_AtTheirStation(string arrowheadId, string inputId, int makes, StationKind kind)
        {
            ItemDefinition arrowhead = Item(arrowheadId);
            List<Recipe> offered = kind == StationKind.Anvil ? anvil : bench;
            Recipe recipe = offered.Single(r => r.Output.Item == arrowhead);
            Assert.AreEqual(kind, recipe.Station);
            Assert.AreEqual(makes, recipe.Output.Count);
            Assert.AreEqual(1, recipe.Inputs.Count);
            Assert.AreSame(Item(inputId), recipe.Inputs[0].Item);
            Assert.AreEqual(1, recipe.Inputs[0].Count);
            Assert.Greater(arrowhead.MaxStack, 1);
            Assert.IsTrue(prices.TryGetLot(arrowhead, out int coins, out _) && coins > 0, arrowheadId + " is priced");
        }

        [Test]
        public void Stations_ListOneArrowheadsAndOneArrowsEntry_WithDropdowns()
        {
            // GL920: the workbench lists one Arrowheads entry (stone, bone, flint) and one Arrows entry (8 tips x 4 sticks);
            // the anvil one Arrowheads entry of the metals.
            var workbench = new CraftingStation(StationKind.Worktop, bench);
            var forge = new CraftingStation(StationKind.Anvil, anvil);
            var benchHeads = workbench.ListedRecipes().Where(r => r.Family != null && r.Family.DisplayName == "Arrowheads").ToList();
            var benchArrows = workbench.ListedRecipes().Where(r => r.Family != null && r.Family.DisplayName == "Arrows").ToList();
            var anvilHeads = forge.ListedRecipes().Where(r => r.Family != null && r.Family.DisplayName == "Arrowheads").ToList();
            Assert.AreEqual(1, benchHeads.Count);
            Assert.AreEqual(1, benchArrows.Count);
            Assert.AreEqual(1, anvilHeads.Count);
            Assert.IsFalse(workbench.ListedRecipes().Any(r => r.Family == null && (r.Output.Item is ArrowDefinition || r.Output.Item.Id.EndsWith("-arrowhead"))),
                "no arrow or arrowhead recipe listed apart");

            List<Recipe> heads = workbench.Choices(benchHeads[0]);
            CollectionAssert.AreEqual(new[] { "Stone", "Bone", "Flint" }, RecipeFamily.Options(heads, 0));
            CollectionAssert.AreEqual(new[] { "Copper", "Bronze", "Iron", "Steel" }, RecipeFamily.Options(forge.Choices(anvilHeads[0]), 0));
            Assert.AreEqual(8, RecipeFamily.Pick(heads, null, 0, "Flint").Output.Count);

            List<Recipe> arrows = workbench.Choices(benchArrows[0]);
            Assert.AreEqual(32, arrows.Count);
            CollectionAssert.AreEqual(new[] { "None", "Stone", "Bone", "Flint", "Copper", "Bronze", "Iron", "Steel" }, RecipeFamily.Options(arrows, 0));
            CollectionAssert.AreEqual(new[] { "Birch", "Pine", "Maple", "Yew" }, RecipeFamily.Options(arrows, 1));
            Recipe yewSteel = RecipeFamily.Pick(arrows, RecipeFamily.Pick(arrows, null, 1, "Yew"), 0, "Steel");
            Assert.AreEqual("yew-steel-arrow", yewSteel.Output.Item.Id);
            Assert.AreEqual(4, yewSteel.Output.Count);
        }

        [Test]
        public void ThirtyTwoArrows_EachFourFromAStickAndFourArrowheads()
        {
            var arrows = catalog.Items.OfType<ArrowDefinition>().ToList();
            Assert.AreEqual(32, arrows.Count);
            Assert.AreEqual(32, arrows.Select(arrow => arrow.Id).Distinct().Count());
            for (int w = 0; w < ArcheryTuning.Woods.Length; w++)
            {
                ArcheryWood wood = ArcheryTuning.Woods[w];
                foreach (ArcheryTip tip in ArcheryTuning.Tips)
                {
                    var arrow = Item(ArcheryTuning.ArrowId(wood, tip)) as ArrowDefinition;
                    Assert.IsNotNull(arrow, ArcheryTuning.ArrowName(wood, tip));
                    Assert.AreSame(Item(StickIds[w]), arrow.Shaft);
                    Assert.AreEqual(tip.IsPlain, arrow.IsPlain);
                    Assert.AreEqual(ArcheryTuning.ArrowDamage(wood, tip), arrow.Damage, 1e-4f);
                    Assert.Greater(arrow.MaxStack, 1, "arrows stack");
                    Assert.IsTrue(prices.TryGetLot(arrow, out int coins, out _) && coins > 0, arrow.DisplayName + " is priced");

                    Recipe recipe = bench.Single(r => r.Output.Item == arrow);
                    Assert.AreEqual(StationKind.Worktop, recipe.Station);
                    Assert.AreEqual(4, recipe.Output.Count);
                    Assert.AreEqual(1, recipe.Inputs.Single(input => input.Item == arrow.Shaft).Count);
                    if (tip.IsPlain)
                    {
                        Assert.AreEqual(1, recipe.Inputs.Count, "a plain wooden arrow is the stick alone");
                    }
                    else
                    {
                        Assert.AreEqual(2, recipe.Inputs.Count);
                        Assert.AreEqual(4, recipe.Inputs.Single(input => input.Item == arrow.Tip).Count);
                        Assert.AreSame(Item(tip.Name.ToLowerInvariant() + "-arrowhead"), arrow.Tip);
                    }
                }
            }
            ArrowDefinition best = arrows.OrderByDescending(arrow => arrow.Damage).First();
            Assert.AreEqual("yew-steel-arrow", best.Id, "yew and steel make the best arrow");
        }

        [Test]
        public void Arrows_AreNamedPointFirst()
        {
            ArcheryWood birch = ArcheryTuning.Woods[0], yew = ArcheryTuning.Woods[3];
            ArcheryTip plain = ArcheryTuning.Tips[0], steel = ArcheryTuning.Tips[7];
            Assert.AreEqual("Birch Arrow", Item(ArcheryTuning.ArrowId(birch, plain)).DisplayName);
            Assert.AreEqual("Stone Birch Arrow", Item("birch-stone-arrow").DisplayName);
            Assert.AreEqual("Steel Yew Arrow", Item(ArcheryTuning.ArrowId(yew, steel)).DisplayName);
            foreach (ArcheryWood wood in ArcheryTuning.Woods)
            {
                foreach (ArcheryTip tip in ArcheryTuning.Tips)
                {
                    Assert.AreEqual(ArcheryTuning.ArrowName(wood, tip), Item(ArcheryTuning.ArrowId(wood, tip)).DisplayName);
                }
            }
        }

        [Test]
        public void Arrows_StackByKind()
        {
            ArrowDefinition birchStone = ArrowDefinition.Create("birch-stone-arrow", "Birch stone arrow", null, null, 7f);
            ArrowDefinition yewSteel = ArrowDefinition.Create("yew-steel-arrow", "Yew steel arrow", null, null, 30f);
            var inventory = new Inventory(4);
            inventory.Add(birchStone, 4);
            inventory.Add(yewSteel, 4);
            inventory.Add(birchStone, 4);
            Assert.AreEqual(8, inventory.Count(birchStone));
            Assert.AreEqual(4, inventory.Count(yewSteel));
            int used = Enumerable.Range(0, inventory.SlotCount).Count(slot => !inventory[slot].IsEmpty);
            Assert.AreEqual(2, used, "one stack of each kind");
            Object.DestroyImmediate(birchStone);
            Object.DestroyImmediate(yewSteel);
        }
    }
}
