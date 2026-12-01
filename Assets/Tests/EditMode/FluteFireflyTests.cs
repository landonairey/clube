using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Clube.Core.Tests
{
    /// <summary>GL932-GL934: the flutes and their recipes, the biome tunes, and the fireflies' parcels and silver spots.</summary>
    public class FluteFireflyTests
    {
        private const string Config = "Assets/Config/";
        private static readonly string[] Woods = { "birch", "pine", "maple", "yew" };
        private static readonly string[] StickIds = { "stick", "pine-stick", "maple-stick", "yew-stick" };

        private ItemCatalog catalog;
        private PriceList prices;
        private ItemGroup knives;

        [OneTimeSetUp]
        public void Load()
        {
            catalog = AssetDatabase.LoadAssetAtPath<ItemCatalog>(Config + "Items/ItemCatalog.asset");
            prices = AssetDatabase.LoadAssetAtPath<PriceList>(Config + "Economy/Merchant prices.asset");
            knives = AssetDatabase.LoadAssetAtPath<ItemGroup>(Config + "Items/Carving knives (group).asset");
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

        private static bool AtWorkbench(Recipe recipe)
        {
            var bench = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Stations/Workbench.prefab");
            MonoBehaviour station = bench.GetComponents<MonoBehaviour>().Single(c => c.GetType().Name == "StationObject");
            SerializedProperty list = new SerializedObject(station).FindProperty("recipes");
            return Enumerable.Range(0, list.arraySize).Any(i => list.GetArrayElementAtIndex(i).objectReferenceValue == recipe);
        }

        private static bool AtStumps(Recipe recipe)
        {
            string guid = AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(recipe));
            string script = AssetDatabase.FindAssets("StumpWorktops t:MonoScript").Single();
            string scene = File.ReadAllText("Assets/Scenes/MapGen.unity");
            string block = scene.Split(new[] { "--- !u!" }, System.StringSplitOptions.None).Single(part => part.Contains(script));
            return block.Contains(guid);
        }

        [Test]
        public void EachFlute_IsCarvedFromAnyKnifeAndItsOwnStick_AtAStumpOrTheWorkbench()
        {
            Assert.IsNotNull(knives);
            for (int i = 0; i < Woods.Length; i++)
            {
                var flute = Item(Woods[i] + "-flute") as FluteDefinition;
                Assert.IsNotNull(flute, Woods[i] + " flute is a flute");
                Assert.AreSame(Item(StickIds[i]), flute.Wood);
                Assert.IsNotNull(flute.Icon, flute.Id + " has an icon");
                Assert.IsTrue(prices.TryGetLot(flute, out int coins, out _) && coins > 0, flute.Id + " is priced");
                Recipe recipe = Recipe($"Carve {Woods[i]} flute");
                Assert.AreSame(flute, recipe.Output.Item);
                Assert.AreEqual(1, recipe.Output.Count);
                Assert.AreEqual(2, recipe.Inputs.Count);
                Assert.AreSame(knives, recipe.Inputs[0].Group, "any carving knife");
                Assert.AreSame(Item(StickIds[i]), recipe.Inputs[1].Item);
                Assert.IsNull(recipe.Inputs[1].Group, "its own species' stick only");
                Assert.IsFalse(recipe.Takes(Item("common-stick")), "the Common Stick makes no flute");
                Assert.IsTrue(AtWorkbench(recipe), "at the workbench");
                Assert.IsTrue(AtStumps(recipe), "at a stump");
            }
        }

        [Test]
        public void CarvingAFlute_UsesUpTheKnifeAndTheStick()
        {
            Recipe recipe = Recipe("Carve yew flute");
            var station = new CraftingStation(StationKind.Worktop, new[] { recipe });
            station.Input.Add(Item("iron-carving-knife"), 1);
            station.Input.Add(Item("yew-stick"), 1);
            int strikes = 0;
            while (station.Output[0].IsEmpty && strikes < 100)
            {
                Assert.IsTrue(station.Strike());
                strikes++;
            }
            Assert.AreSame(Item("yew-flute"), station.Output[0].Item);
            for (int slot = 0; slot < station.Input.SlotCount; slot++)
            {
                Assert.IsTrue(station.Input[slot].IsEmpty, "knife and stick used up");
            }
        }

        [Test]
        public void CommonStick_CarvesNothing()
        {
            Recipe recipe = Recipe("Carve birch flute");
            var held = new Inventory(4);
            held.Add(Item("flint-carving-knife"), 1);
            held.Add(Item("common-stick"), 1);
            Assert.IsFalse(recipe.HasInputs(held));
        }

        [Test]
        public void EveryBiome_HasItsOwnTune()
        {
            string[] biomes =
            {
                BiomeDefinition.OceanName, BiomeDefinition.BeachName, BiomeDefinition.AlpineName, BiomeDefinition.DesertName,
                BiomeDefinition.SteppeName, BiomeDefinition.HighlandName, BiomeDefinition.ForestName, BiomeDefinition.GrasslandName,
            };
            var seen = new HashSet<string>();
            foreach (string biome in biomes)
            {
                FluteTune tune = FluteTunes.For(biome);
                Assert.AreEqual(biome, tune.Biome);
                string melody = string.Join(",", tune.Notes.Select(n => n.Semitone + ":" + n.Beats)) + "@" + tune.RootHz + "/" + tune.BeatSeconds;
                Assert.IsTrue(seen.Add(melody), biome + "'s tune is its own");
                Assert.That(tune.Seconds, Is.InRange(4f, 20f), biome);
            }
            Assert.AreEqual(BiomeDefinition.GrasslandName, FluteTunes.For("Nowhere").Biome, "no biome plays the grassland's");
        }

        [Test]
        public void FluteSynth_PlaysTheTuneOnce_AndLoopsWithoutAClick()
        {
            FluteTune tune = FluteTunes.For(BiomeDefinition.ForestName);
            float[] samples = FluteSynth.Play(tune, 1f, 7);
            Assert.AreEqual((int)(tune.Seconds * SoundSynth.SampleRate), samples.Length, 1);
            float peak = samples.Max(Mathf.Abs);
            Assert.That(peak, Is.InRange(0.3f, 0.601f));
            Assert.Less(Mathf.Abs(samples[0]), 0.02f, "starts silent");
            Assert.Less(Mathf.Abs(samples[samples.Length - 1]), 0.02f, "ends silent, so the loop has no seam");
            float[] lower = FluteSynth.Play(tune, 0.84f, 7);
            Assert.AreEqual(samples.Length, lower.Length, "pitch changes the key, not the length");
        }

        [Test]
        public void FireflyParcels_MarkOnce_AndSurviveText()
        {
            var parcels = new FireflyParcels();
            int marked = 0;
            parcels.Marked += _ => marked++;
            Assert.IsTrue(parcels.Mark(new Vector2Int(3, -2)));
            Assert.IsFalse(parcels.Mark(new Vector2Int(3, -2)), "already marked");
            Assert.IsTrue(parcels.Mark(new Vector2Int(-7, 11)));
            Assert.AreEqual(2, marked);
            string text = parcels.ToText();
            Assert.AreEqual("-7,11;3,-2", text);
            var restored = new FireflyParcels();
            restored.Restore(text + ";junk;1,x");
            Assert.IsTrue(restored.IsMarked(new Vector2Int(3, -2)) && restored.IsMarked(new Vector2Int(-7, 11)));
            Assert.AreEqual(2, restored.All.Count);
            Assert.IsFalse(restored.IsMarked(Vector2Int.zero));
            restored.Restore("");
            Assert.AreEqual(0, restored.All.Count);
        }

        [Test]
        public void FireflySpots_AreOnlyOverSilverCentredInTheParcel()
        {
            const byte silver = 9, copper = 8;
            var nodes = new List<OreNode>
            {
                new OreNode(0, silver, new Vector3(10f, 40f, 12f), Vector3.one, 0.5f, 0),
                new OreNode(1, copper, new Vector3(14f, 30f, 14f), Vector3.one, 0.5f, 0),
                new OreNode(0, silver, new Vector3(40f, 35f, 12f), Vector3.one, 0.5f, 0), // the next parcel over
                new OreNode(0, silver, new Vector3(2f, 5f, 30f), Vector3.one, 0.5f, 0),
            };
            var spots = new List<Vector2>();
            FireflySpots.Collect(nodes, silver, new Rect(0f, 0f, 32f, 32f), spots);
            CollectionAssert.AreEqual(new[] { new Vector2(10f, 12f), new Vector2(2f, 30f) }, spots);
            spots.Clear();
            FireflySpots.Collect(nodes, 77, new Rect(0f, 0f, 32f, 32f), spots);
            Assert.AreEqual(0, spots.Count, "no silver, no fireflies");
        }

        [Test]
        public void Night_ComesAtSunset_AndStaysTillDawn()
        {
            Assert.AreEqual(0f, DuskLight.Night(0.6f), 1e-5f, "not by day");
            Assert.AreEqual(1f, DuskLight.Night(-0.5f), 1e-5f, "deep night");
            Assert.AreEqual(1f, DuskLight.Night(-0.12f), 1e-5f, "soon after sunset");
            Assert.That(DuskLight.Night(-0.03f), Is.InRange(0.1f, 0.9f), "coming in as the sun sets");
        }
    }
}
