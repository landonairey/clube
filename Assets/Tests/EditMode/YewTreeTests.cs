using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Unity.Mathematics;
using UnityEditor;
using UnityEngine;

namespace Clube.Core.Tests
{
    /// <summary>The yew (GL902): a species row above maple, in every game world's tree settings, with its wood and boards.</summary>
    public class YewTreeTests
    {
        private const string Config = "Assets/Config/";
        private const int Seed = 7;
        private static readonly string[] Worlds =
            { "MapGenWorldConfig", "WorldLabWorldConfig", "ProceduralWorldLabWorldConfig", "TutorialWorldConfig", "MenuWorldConfig" };

        private sealed class FixedClimate : ITreeClimate
        {
            private readonly float temperature;

            public FixedClimate(float temperature)
            {
                this.temperature = temperature;
            }

            public float TreeDensityAt(float x, float z) => 1f;
            public float MapleShareAt(float x, float z, float fallback) => fallback;
            public float TemperatureAt(float x, float z) => temperature;
        }

        private static VoxelMaterial Material(string name)
        {
            var material = AssetDatabase.LoadAssetAtPath<VoxelMaterial>(Config + "Materials/" + name + ".asset");
            Assert.IsNotNull(material, name);
            return material;
        }

        private static TreeGeneration Trees(string world)
        {
            var config = AssetDatabase.LoadAssetAtPath<WorldConfig>(Config + world + ".asset");
            Assert.IsNotNull(config, world);
            return config.Terrain.Trees;
        }

        [Test]
        public void EveryGameWorld_HasAYewRow_OfItsOwnMaterials_ShortAndBroadleaf([ValueSource(nameof(Worlds))] string world)
        {
            TreeSpecies yew = Trees(world).MoreSpecies.SingleOrDefault(s => s != null && s.Name == "Yew");
            Assert.IsNotNull(yew, world + " grows yews");
            Assert.That(yew.CanGrow);
            Assert.That(yew.Form, Is.EqualTo(TreeForm.Broadleaf));
            Assert.AreSame(Material("Yew wood"), yew.Wood);
            Assert.AreSame(Material("Yew needles"), yew.Leaves);
            Assert.AreSame(Material("Yew stump"), yew.Stump);
            Assert.That(yew.Height, Is.EqualTo(new Vector2(8f, 18f)));
            Assert.That(yew.TrunkRadius, Is.EqualTo(0.5f));
            // About 3% everywhere: no climate preference.
            foreach (float temperature in new[] { float.NaN, -10f, 0f, 8f, 20f, 35f })
            {
                Assert.That(yew.ShareAt(temperature), Is.EqualTo(0.03f).Within(1e-5f), $"{world} at {temperature} degrees");
            }
        }

        [Test]
        public void YewWood_TakesATierFourAxeAndWoodcuttingFour_OneStepAboveMaple()
        {
            VoxelMaterial yew = Material("Yew wood"), maple = Material("Maple wood"), pine = Material("Pine wood");
            Assert.That(yew.ToolTier, Is.EqualTo(4));
            Assert.That(yew.RequiredSkill, Is.EqualTo(SkillType.Woodcutting));
            Assert.That(yew.RequiredLevel, Is.EqualTo(4));
            Assert.That(maple.ToolTier, Is.EqualTo(3));
            Assert.That(maple.RequiredLevel, Is.EqualTo(3));
            Assert.That(pine.RequiredLevel, Is.EqualTo(2));
            Assert.That(Material("Yew stump").ToolTier, Is.EqualTo(4));
        }

        [Test]
        public void YewMaterials_AreAppendedAtTheEndOfTheRegistry_WithTextures()
        {
            var registry = AssetDatabase.LoadAssetAtPath<MaterialRegistry>(Config + "Materials/MaterialRegistry.asset");
            string[] names = { "Yew wood", "Yew needles", "Yew stump", "Yew boards" };
            string[] appendedLater = { "Flint", "Pulverized cassiterite", "Pulverized chalcopyrite", "Pulverized malachite", "Pulverized magnetite", "Pulverized hematite", "Pulverized silver ore", "Pulverized gold ore" }; // GL906, GL984
            int highestBefore = registry.Materials.Where(m => m != null && !names.Contains(m.DisplayName) && !appendedLater.Contains(m.DisplayName)).Max(m => m.Id);
            for (int i = 0; i < names.Length; i++)
            {
                VoxelMaterial material = Material(names[i]);
                Assert.That(material.Id, Is.EqualTo(highestBefore + 1 + i), names[i]);
                Assert.AreSame(material, registry.Get(material.Id), names[i]);
                Assert.IsNotNull(material.Albedo, names[i] + " has a texture");
            }
        }

        [Test]
        public void Yews_AreAboutThreePercentOfTrees_WarmOrCold()
        {
            TreeGeneration settings = Trees("MapGenWorldConfig");
            int kind = 2 + settings.MoreSpecies.FindIndex(s => s != null && s.Name == "Yew");
            ITreeClimate before = settings.Climate;
            try
            {
                foreach (ITreeClimate climate in new ITreeClimate[] { null, new FixedClimate(25f), new FixedClimate(8f) })
                {
                    settings.Climate = climate;
                    int yews = 0;
                    for (int cell = 0; cell < 4000; cell++)
                    {
                        yews += TreeShape.KindOf(Seed, new Vector2Int(cell % 80, cell / 80), settings) == kind ? 1 : 0;
                    }
                    Assert.That(yews, Is.InRange(80, 160), "About 3% of 4000 trees");
                }
            }
            finally
            {
                settings.Climate = before;
            }
        }

        [Test]
        public void Seed1_YewsGrowOnTheMapGenMap_AboutThreePercentOfItsTrees()
        {
            WorldConfig config = Object.Instantiate(AssetDatabase.LoadAssetAtPath<WorldConfig>(Config + "MapGenWorldConfig.asset"));
            try
            {
                TerrainSettings terrain = config.Terrain;
                terrain.Generator = TerrainGeneratorType.BoundedMap;
                terrain.Seed = 1;
                ITerrainGenerator map = TerrainGenerators.Create(terrain);
                TreeField field = TreeField.Create(terrain, map);
                int yew = 2 + field.Settings.MoreSpecies.FindIndex(s => s != null && s.Name == "Yew");
                // 49 squares of 200 m spread over the map (its middle is mostly the bare peak).
                int all = 0, yews = 0;
                for (int i = 0; i < 49; i++)
                {
                    var area = new Rect(-2100f + 600f * (i % 7), -2100f + 600f * (i / 7), 200f, 200f);
                    for (int kind = 0; kind < field.Settings.KindCount; kind++)
                    {
                        int count = field.CountKind(area, kind);
                        all += count;
                        yews += kind == yew ? count : 0;
                    }
                }
                UnityEngine.Debug.Log($"GL902 MapGen seed 1: {yews} yews of {all} trees");
                Assert.That(all, Is.GreaterThan(300), $"Trees across the map: {all}");
                Assert.That(yews / (float)all, Is.InRange(0.015f, 0.05f), $"{yews} yews of {all} trees");
            }
            finally
            {
                Object.DestroyImmediate(config);
            }
        }

        [Test]
        public void AYew_IsBuiltOfYewWoodAndNeedles_OnItsOwnStump_EightToEighteenMetresTall()
        {
            TreeGeneration settings = Trees("MapGenWorldConfig");
            int kind = 2 + settings.MoreSpecies.FindIndex(s => s != null && s.Name == "Yew");
            byte wood = Material("Yew wood").Id, needles = Material("Yew needles").Id, stump = Material("Yew stump").Id;
            ITreeClimate before = settings.Climate;
            settings.Climate = null;
            try
            {
                var parts = new List<TreePart>();
                int built = 0;
                for (int cell = 0; cell < 4000 && built < 5; cell++)
                {
                    var at = new Vector2Int(cell % 80, cell / 80);
                    if (TreeShape.KindOf(Seed, at, settings) != kind)
                    {
                        continue;
                    }
                    built++;
                    parts.Clear();
                    TreeShape.Build(Seed, at, new float3(0f, 2f, 0f), settings, parts);
                    Assert.That(parts.TrueForAll(p => p.Material == wood || p.Material == needles || p.Material == stump), "Only yew materials.");
                    Assert.That(parts[0].Material, Is.EqualTo(stump));
                    Assert.That(parts.Count(p => p.Material == needles), Is.GreaterThan(0));
                    Assert.That(TreeShape.HeightOf(Seed, at, settings), Is.InRange(1f, 18.001f));
                }
                Assert.That(built, Is.GreaterThan(0));

                TreeMaterials felling = TreeMaterials.From(settings);
                Assert.That(felling.IsWood(wood) && felling.IsLeaves(needles) && felling.IsStump(stump));
            }
            finally
            {
                settings.Climate = before;
            }
        }

        [Test]
        public void YewBoards_AreSawnLikeMapleBoards_AndYewSellsForTheMostOfAnyWood()
        {
            var catalog = AssetDatabase.LoadAssetAtPath<ItemCatalog>(Config + "Items/ItemCatalog.asset");
            var prices = AssetDatabase.LoadAssetAtPath<PriceList>(Config + "Economy/Merchant prices.asset");
            ItemDefinition yewWood = catalog.Find("yew-wood"), yewBoards = catalog.Find("yew-boards");
            Assert.IsNotNull(yewWood);
            Assert.IsNotNull(yewBoards);
            Assert.AreSame(yewWood, Material("Yew wood").Drop);
            Assert.AreSame(yewBoards, Material("Yew boards").Drop);

            var saw = AssetDatabase.LoadAssetAtPath<Recipe>(Config + "Recipes/Saw oak boards.asset");
            Recipe variant = saw.SwapVariants().SingleOrDefault(r => r.Takes(yewWood));
            Assert.IsNotNull(variant, "Yew wood saws into boards");
            Assert.AreSame(yewBoards, variant.Output.Item);

            int Price(string id)
            {
                Assert.That(prices.TryGetPrice(catalog.Find(id), out int coins), id);
                return coins;
            }
            foreach (string wood in new[] { "wood", "pine-wood", "maple-wood" })
            {
                Assert.That(Price("yew-wood"), Is.GreaterThan(Price(wood)), wood);
            }
            Assert.That(Price("yew-boards"), Is.GreaterThan(Price("maple-boards")));
            Assert.That(Price("yew-boards"), Is.GreaterThan(Price("oak-boards")));
        }
    }
}
