using NUnit.Framework;
using UnityEngine;

namespace Clube.Core.Tests
{
    /// <summary>GL974: a large boulder keeps its ground; no tree trunk stands inside its footprint.</summary>
    public class TreeBoulderTests
    {
        private const float Ground = 10f;
        private const int Seed = 5;
        private const float RockChance = 0.6f;
        private const float Voxel = 0.25f;
        private const int Cells = 40;

        private VoxelMaterial wood;
        private VoxelMaterial leaves;

        [SetUp]
        public void MakeMaterials()
        {
            wood = VoxelMaterial.Create(11, "Wood", VoxelMaterialCategory.Plant);
            leaves = VoxelMaterial.Create(12, "Leaves", VoxelMaterialCategory.Plant);
        }

        [TearDown]
        public void DestroyMaterials()
        {
            Object.DestroyImmediate(wood);
            Object.DestroyImmediate(leaves);
        }

        private TreeField Trees(FlatGenerator generator, BoulderField keepOff)
        {
            var settings = new TreeGeneration { Chance = 1f, CellSize = 10f, Wood = wood, Leaves = leaves };
            return new TreeField(settings, Seed, generator, null, keepOff);
        }

        // Trunks (and far-tree spots) over the test area that stand on a boulder's widest outline.
        private static int TrunksInBoulders(TreeField trees, BoulderField boulders, out int grown)
        {
            int inside = 0;
            grown = 0;
            for (int z = -Cells; z < Cells; z++)
            {
                for (int x = -Cells; x < Cells; x++)
                {
                    var cell = new Vector2Int(x, z);
                    if (trees.TryGetTree(cell, out Vector3 root, out _))
                    {
                        grown++;
                        if (boulders.Covers(new Vector2(root.x, root.z), 0f))
                        {
                            inside++;
                        }
                    }
                    if (trees.TryGetSpot(cell, out Vector2 spot) && boulders.Covers(spot, 0f))
                    {
                        inside++;
                    }
                }
            }
            return inside;
        }

        [Test]
        public void NoTreeTrunk_StandsInsideALargeBouldersFootprint()
        {
            var generator = new FlatGenerator(Ground);
            var boulders = new BoulderField(Seed, RockChance, Voxel, generator, 0);

            int before = TrunksInBoulders(Trees(generator, null), boulders, out int grownBefore);
            Assume.That(before, Is.GreaterThan(0), "Without the rule some trees land on boulders, so the test can fail.");

            int after = TrunksInBoulders(Trees(generator, boulders), boulders, out int grownAfter);
            Assert.That(after, Is.Zero, "The boulder keeps its ground.");
            Assert.That(grownAfter, Is.GreaterThan(grownBefore / 2), "Only the trees on boulders are skipped.");
            Assert.That(grownAfter, Is.LessThan(grownBefore));
        }

        [Test]
        public void Covers_EveryBouldersCentre()
        {
            var boulders = new BoulderField(Seed, RockChance, Voxel, new FlatGenerator(Ground), 0);
            int checkedBoulders = 0;
            for (int z = -5; z < 5; z++)
            {
                for (int x = -5; x < 5; x++)
                {
                    var parts = boulders.PartsIn(new Vector2Int(x, z));
                    if (parts.Count == 0)
                    {
                        continue;
                    }
                    checkedBoulders++;
                    var centre = new Vector2(parts[0].From.x, parts[0].From.z);
                    Assert.That(boulders.Covers(centre, 0f), Is.True);
                }
            }
            Assert.That(checkedBoulders, Is.GreaterThan(0));
        }
    }
}
