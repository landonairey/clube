using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Clube.Core.Tests
{
    /// <summary>GL929-GL931: leather straps, gut, the cordage group and the five carving knives.</summary>
    public class CordageKnifeTests
    {
        private const string Config = "Assets/Config/";
        private static readonly string[] Materials = { "flint", "copper", "bronze", "iron", "steel" };

        private ItemCatalog catalog;
        private PriceList prices;
        private ItemGroup cordage;

        [OneTimeSetUp]
        public void Load()
        {
            catalog = AssetDatabase.LoadAssetAtPath<ItemCatalog>(Config + "Items/ItemCatalog.asset");
            prices = AssetDatabase.LoadAssetAtPath<PriceList>(Config + "Economy/Merchant prices.asset");
            cordage = AssetDatabase.LoadAssetAtPath<ItemGroup>(Config + "Items/Cordage (group).asset");
        }

        private ItemDefinition Item(string id)
        {
            ItemDefinition item = catalog.Find(id);
            Assert.IsNotNull(item, "the item " + id);
            return item;
        }

        private static Recipe Recipe(string name)
        {
            var recipe = AssetDatabase.LoadAssetAtPath<Recipe>($"{Config}Recipes/{name}.asset");
            Assert.IsNotNull(recipe, name);
            return recipe;
        }

        // Whether the workbench prefab's station lists the recipe.
        private static bool AtWorkbench(Recipe recipe)
        {
            var bench = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Stations/Workbench.prefab");
            MonoBehaviour station = bench.GetComponents<MonoBehaviour>().Single(c => c.GetType().Name == "StationObject");
            SerializedProperty list = new SerializedObject(station).FindProperty("recipes");
            return Enumerable.Range(0, list.arraySize).Any(i => list.GetArrayElementAtIndex(i).objectReferenceValue == recipe);
        }

        // Whether MapGen's stumps offer the recipe, read from the scene file by the recipe's guid.
        private static bool AtStumps(Recipe recipe)
        {
            string guid = AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(recipe));
            string script = AssetDatabase.FindAssets("StumpWorktops t:MonoScript").Single();
            string scene = File.ReadAllText("Assets/Scenes/MapGen.unity");
            string block = scene.Split(new[] { "--- !u!" }, System.StringSplitOptions.None).Single(part => part.Contains(script));
            return block.Contains(guid);
        }

        [Test]
        public void Gut_IsInAboutThreeCarcassesInTen_OnePiece()
        {
            foreach (AnimalSpecies species in AnimalSpeciesTable.All)
            {
                var random = new System.Random(930);
                var loot = new List<AnimalLoot>();
                const int carcasses = 4000;
                int held = 0;
                for (int i = 0; i < carcasses; i++)
                {
                    loot.Clear();
                    species.RollDrops(random, loot);
                    foreach (AnimalLoot each in loot.Where(l => l.ItemId == AnimalSpeciesTable.GutId))
                    {
                        Assert.AreEqual(1, each.Count);
                        held++;
                    }
                }
                Assert.That((float)held / carcasses, Is.EqualTo(0.3f).Within(0.03f), species.Id);
            }
        }

        [Test]
        public void Cordage_IsStringTwineStrapsAndGut_EachPricedWithAnIcon()
        {
            Assert.IsNotNull(cordage);
            CollectionAssert.AreEqual(new[] { Item("string"), Item("twine"), Item("leather-straps"), Item("gut") }, cordage.Members);
            foreach (ItemDefinition item in cordage.Members)
            {
                Assert.IsNotNull(item.Icon, item.Id + " has an icon");
                Assert.IsTrue(prices.TryGetLot(item, out int coins, out _) && coins > 0, item.Id + " is priced");
            }
        }

        [Test]
        public void OneLeather_MakesFourStraps_AtAStumpOrTheWorkbench()
        {
            Recipe recipe = Recipe("Cut leather straps");
            Assert.AreEqual(StationKind.Worktop, recipe.Station);
            Assert.AreEqual(1, recipe.Inputs.Count);
            Assert.AreSame(Item("leather"), recipe.Inputs[0].Item);
            Assert.AreEqual(1, recipe.Inputs[0].Count);
            Assert.AreSame(Item("leather-straps"), recipe.Output.Item);
            Assert.AreEqual(4, recipe.Output.Count);
            Assert.IsTrue(AtWorkbench(recipe), "at the workbench");
            Assert.IsTrue(AtStumps(recipe), "at a stump");
        }

        [TestCase("flint", "flint", true)]
        [TestCase("copper", "copper-ingot", true)]
        [TestCase("bronze", "bronze-ingot", true)]
        [TestCase("iron", "iron-ingot", false)]
        [TestCase("steel", "steel-ingot", false)]
        public void AKnife_TakesItsMaterialAndAnyCordage_AtItsStations(string material, string inputId, bool atStumps)
        {
            Recipe recipe = Recipe($"Make {material} carving knife");
            Assert.AreEqual(StationKind.Worktop, recipe.Station);
            Assert.AreSame(Item(material + "-carving-knife"), recipe.Output.Item);
            Assert.AreEqual(1, recipe.Output.Count);
            Assert.AreEqual(2, recipe.Inputs.Count);
            Assert.AreSame(Item(inputId), recipe.Inputs[0].Item);
            Assert.AreEqual(1, recipe.Inputs[0].Count);
            Assert.AreSame(cordage, recipe.Inputs[1].Group);
            Assert.AreEqual(1, recipe.Inputs[1].Count);
            Assert.IsTrue(AtWorkbench(recipe), "at the workbench");
            Assert.AreEqual(atStumps, AtStumps(recipe), "at a stump");
        }

        [Test]
        public void TheKnives_AreToolsRankedByMaterial_InTheKnifeGroup()
        {
            ToolDefinition[] knives = Materials.Select(m => Item(m + "-carving-knife") as ToolDefinition).ToArray();
            float lastValue = 0f;
            for (int i = 0; i < knives.Length; i++)
            {
                ToolDefinition knife = knives[i];
                Assert.IsNotNull(knife, Materials[i] + " knife is a tool");
                Assert.AreEqual(1, knife.MaxStack);
                Assert.IsNotNull(knife.Icon, knife.Id + " has an icon");
                Assert.IsTrue(prices.TryGetLot(knife, out int coins, out int lot) && coins > 0, knife.Id + " is priced");
                float value = (float)coins / lot;
                Assert.Greater(value, lastValue, knife.Id + " is worth more");
                lastValue = value;
                if (i > 0)
                {
                    Assert.Greater(knife.MaxHits, knives[i - 1].MaxHits, knife.Id + " lasts longer");
                    Assert.Greater(knife.Power, knives[i - 1].Power, knife.Id + " hits harder");
                }
            }
            var group = AssetDatabase.LoadAssetAtPath<ItemGroup>(Config + "Items/Carving knives (group).asset");
            CollectionAssert.AreEqual(knives, group.Members);
        }
    }
}
