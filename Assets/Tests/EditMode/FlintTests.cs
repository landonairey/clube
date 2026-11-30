using NUnit.Framework;
using Unity.Mathematics;
using UnityEditor;
using UnityEngine;

namespace Clube.Core.Tests
{
    /// <summary>
    /// Flint (GL906): clusters only inside limestone bands, about 5% of the small rocks in rivers, the flint tools between
    /// bone and copper, flint arrows' damage, and flint worth more than bone.
    /// </summary>
    public class FlintTests
    {
        private const string ItemsFolder = "Assets/Config/Items";

        private VoxelMaterial stone, limestone, sandstone, flint;
        private ItemCatalog catalog;
        private PriceList prices;

        [OneTimeSetUp]
        public void SetUp()
        {
            stone = VoxelMaterial.Create(0, "Stone");
            limestone = VoxelMaterial.Create(35, "Limestone");
            sandstone = VoxelMaterial.Create(40, "Sandstone");
            flint = VoxelMaterial.Create(49, "Flint");
            limestone.WithNodules(flint, 0.4f);
            catalog = AssetDatabase.LoadAssetAtPath<ItemCatalog>(ItemsFolder + "/ItemCatalog.asset");
            prices = AssetDatabase.LoadAssetAtPath<PriceList>("Assets/Config/Economy/Merchant prices.asset");
        }

        [OneTimeTearDown]
        public void TearDown()
        {
            foreach (VoxelMaterial material in new[] { stone, limestone, sandstone, flint })
            {
                Object.DestroyImmediate(material);
            }
        }

        private RockStrata Strata()
        {
            var settings = new CliffSettings();
            settings.Strata.Add(new StratumDefinition(sandstone, 3f));
            settings.Strata.Add(new StratumDefinition(limestone, 4f));
            settings.Strata.Add(new StratumDefinition(stone, 2f));
            return settings.ToStrata(1234);
        }

        [Test]
        public void FlintClusters_LieOnlyInLimestoneBands()
        {
            RockStrata strata = Strata();
            Assert.AreEqual(flint.Id, strata.Nodules[1], "the limestone band carries its nodules");
            Assert.AreEqual(0f, strata.NoduleShares[0], "sandstone has none");
            int flintSamples = 0, limestoneSamples = 0;
            for (float z = 0f; z < 40f; z += 0.25f)
            {
                for (float y = -9f; y < 9f; y += 0.25f)
                {
                    for (float x = 0f; x < 12f; x += 0.25f)
                    {
                        var at = new float3(x, y, z);
                        float shift = strata.ShiftAt(x, z);
                        byte rock = strata.RockAt(at, shift);
                        byte band = strata.BandAt(y + shift);
                        if (rock == flint.Id)
                        {
                            flintSamples++;
                            Assert.AreEqual(limestone.Id, band, $"flint at {at} lies in limestone");
                        }
                        else
                        {
                            Assert.AreEqual(band, rock, "outside a cluster the rock is the band's");
                            limestoneSamples += band == limestone.Id ? 1 : 0;
                        }
                    }
                }
            }
            Assert.Greater(flintSamples, 50, "clusters are found");
            float share = flintSamples / (float)(flintSamples + limestoneSamples);
            Assert.That(share, Is.InRange(0.005f, 0.06f), "small clusters, a little of the limestone");
        }

        [Test]
        public void AFlintCluster_IsSmall_AndInsideItsCell()
        {
            RockStrata strata = Strata();
            // With every cell holding one, points on the cells' faces are never inside a nodule: each lies wholly in its cell.
            int inside = 0;
            for (float a = -10f; a < 10f; a += 0.125f)
            {
                for (float b = -10f; b < 10f; b += 0.125f)
                {
                    for (int k = -8; k <= 8; k++)
                    {
                        float face = k * RockStrata.NoduleCell;
                        Assert.IsFalse(strata.InNodule(new float3(face, a, b), 1f), "x face");
                        Assert.IsFalse(strata.InNodule(new float3(a, face, b), 1f), "y face");
                        Assert.IsFalse(strata.InNodule(new float3(a, b, face), 1f), "z face");
                    }
                    inside += strata.InNodule(new float3(a, b, 1f), 1f) ? 1 : 0;
                }
            }
            Assert.Greater(inside, 100, "nodules are there between the faces");
            Assert.That(RockStrata.NoduleMaxRadius * 2f, Is.LessThanOrEqualTo(RockStrata.NoduleCell), "one fits a cell");
            Assert.That(RockStrata.NoduleMaxRadius * 2f, Is.LessThanOrEqualTo(1.25f), "a cluster is small: at most five voxels across");
        }

        [Test]
        public void AboutFivePercentOfRiverRocks_AreFlint()
        {
            const int seed = 77;
            const float chance = 0.004f;
            int stones = 0, flintStones = 0;
            for (int z = 0; z < 2000; z++)
            {
                for (int x = 0; x < 2000; x++)
                {
                    var column = new int2(x, z);
                    if (!ChunkFillKernel.TryRockClusterStart(seed, column, chance, out int2 start) || !math.all(start == column))
                    {
                        continue;
                    }
                    stones++;
                    flintStones += ChunkFillKernel.RollsRiverRock(seed, column, 0.05f) ? 1 : 0;
                }
            }
            Assert.Greater(stones, 5000);
            Assert.That(flintStones / (float)stones, Is.InRange(0.04f, 0.06f));
        }

        [Test]
        public void AStoneOfSeveralColumns_IsOneMaterial()
        {
            const int seed = 5;
            const float chance = 0.01f;
            int checkedStones = 0;
            for (int z = 0; z < 400; z++)
            {
                for (int x = 0; x < 400; x++)
                {
                    var column = new int2(x, z);
                    if (!ChunkFillKernel.TryRockClusterStart(seed, column, chance, out int2 start))
                    {
                        continue;
                    }
                    Assert.That(ChunkFillKernel.RockRise(seed, column, chance), Is.GreaterThanOrEqualTo(1), "a small stone's column is rock");
                    Assert.IsTrue(ChunkFillKernel.TryRockClusterStart(seed, start, chance, out int2 again) && math.all(again == start),
                        "its start column starts it, so every column of the stone rolls the same");
                    checkedStones += math.all(start == column) ? 0 : 1;
                }
            }
            Assert.Greater(checkedStones, 50, "some stones cover more than one column");
        }

        [Test]
        public void FlintAssets_AreMinedLikeLimestone_PickedUpLikeStone_AndLaidInRivers()
        {
            var flintAsset = AssetDatabase.LoadAssetAtPath<VoxelMaterial>("Assets/Config/Materials/Flint.asset");
            var limestoneAsset = AssetDatabase.LoadAssetAtPath<VoxelMaterial>("Assets/Config/Materials/Limestone.asset");
            var stoneAsset = AssetDatabase.LoadAssetAtPath<VoxelMaterial>("Assets/Config/Materials/Stone.asset");
            Assert.AreSame(flintAsset, limestoneAsset.Nodules, "limestone holds flint");
            Assert.AreEqual(limestoneAsset.ToolTier, flintAsset.ToolTier, "mined at limestone's tier");
            Assert.That(flintAsset.PickUpPieceSize, Is.GreaterThanOrEqualTo(stoneAsset.PickUpPieceSize), "a loose piece is picked up by hand");
            Assert.AreEqual("flint", flintAsset.Drop.Id);
            var registry = AssetDatabase.LoadAssetAtPath<MaterialRegistry>("Assets/Config/Materials/MaterialRegistry.asset");
            Assert.AreSame(flintAsset, registry.Get(flintAsset.Id));

            var config = AssetDatabase.LoadAssetAtPath<WorldConfig>("Assets/Config/MapGenWorldConfig.asset");
            Assert.AreSame(flintAsset, config.Terrain.Layers.RiverRock);
            Assert.AreEqual(0.05f, config.Terrain.Layers.RiverRockShare, 1e-4f);
        }

        private ToolDefinition Tool(string id) => (ToolDefinition)catalog.Find(id);

        [Test]
        public void FlintTools_RankBetweenBoneAndCopper()
        {
            ToolDefinition boneAxe = Tool("bone-hand-axe"), flintAxe = Tool("flint-hand-axe");
            Assert.Greater(flintAxe.Power, boneAxe.Power, "hand axe power");
            Assert.Greater(flintAxe.MaxHits, boneAxe.MaxHits, "hand axe durability");
            Assert.GreaterOrEqual(flintAxe.HitsPerSecond, boneAxe.HitsPerSecond, "hand axe speed");

            ToolDefinition bone = Tool("bone-hatchet"), flintHatchet = Tool("flint-hatchet"), copper = Tool("copper-hatchet");
            Assert.That(flintHatchet.Power, Is.GreaterThan(bone.Power).And.LessThan(copper.Power), "power");
            Assert.That(flintHatchet.MaxHits, Is.GreaterThan(bone.MaxHits).And.LessThan(copper.MaxHits), "durability");
            Assert.That(flintHatchet.HitsPerSecond, Is.GreaterThan(bone.HitsPerSecond).And.LessThan(copper.HitsPerSecond), "speed");
            Assert.That(flintHatchet.Tier, Is.GreaterThanOrEqualTo(bone.Tier).And.LessThanOrEqualTo(copper.Tier), "tier");

            var recipe = AssetDatabase.LoadAssetAtPath<Recipe>("Assets/Config/Recipes/Make flint hatchet.asset");
            Assert.AreSame(flintHatchet, recipe.Output.Item);
            Assert.AreEqual(StationKind.Worktop, recipe.Station);
            Assert.IsTrue(System.Linq.Enumerable.Any(recipe.Inputs, input => input.Item == flintAxe), "made from the flint hand axe, as the bone hatchet from the bone one");
        }

        [Test]
        public void FlintArrows_HitBetweenBoneAndCopper()
        {
            ArcheryTip boneTip = System.Array.Find(ArcheryTuning.Tips, t => t.Name == "Bone");
            ArcheryTip flintTip = System.Array.Find(ArcheryTuning.Tips, t => t.Name == "Flint");
            ArcheryTip copperTip = System.Array.Find(ArcheryTuning.Tips, t => t.Name == "Copper");
            Assert.AreEqual(12f, flintTip.Damage);
            Assert.That(flintTip.Damage, Is.GreaterThan(boneTip.Damage).And.LessThan(copperTip.Damage));
            foreach (ArcheryWood wood in ArcheryTuning.Woods)
            {
                var arrow = (ArrowDefinition)catalog.Find(ArcheryTuning.ArrowId(wood, flintTip));
                Assert.IsNotNull(arrow, wood.Name);
                Assert.AreEqual(ArcheryTuning.ArrowDamage(wood, flintTip), arrow.Damage, 1e-4f);
            }
        }

        [TestCase("flint", "bone")]
        [TestCase("flint-hand-axe", "bone-hand-axe")]
        [TestCase("flint-hatchet", "bone-hatchet")]
        [TestCase("flint-arrowhead", "bone-arrowhead")]
        [TestCase("yew-flint-arrow", "yew-bone-arrow")]
        public void Flint_SellsForMoreThanBone(string flintId, string boneId)
        {
            Assert.Greater(Value(catalog.Find(flintId)), Value(catalog.Find(boneId)));
        }

        private float Value(ItemDefinition item)
        {
            Assert.IsTrue(prices.TryGetLot(item, out int coins, out int lot), item.Id + " is priced");
            return coins / (float)Mathf.Max(1, lot);
        }
    }
}
