using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace Clube.Core.Tests
{
    /// <summary>GL980: the minimap's base map is read from the world's data, edits included.</summary>
    public class MinimapSurfaceTests
    {
        private const float Iso = 0.5f;
        private const float Level = 4.3f;

        private World world;
        private MaterialRegistry materials;
        private VoxelMaterial grass, ore;

        [SetUp]
        public void SetUp()
        {
            grass = VoxelMaterial.Create(0, "Grass");
            ore = VoxelMaterial.Create(1, "Copper ore", VoxelMaterialCategory.Ore);
            materials = MaterialRegistry.Create(grass, ore);
            world = new World(new Vector3Int(8, 8, 8), 1f);
            var flat = new FlatGenerator(Level);
            for (int x = 0; x < 2; x++)
            {
                for (int y = 0; y < 2; y++)
                {
                    for (int z = 0; z < 2; z++)
                    {
                        world.Load(new Vector3Int(x, y, z), flat);
                    }
                }
            }
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(materials);
            Object.DestroyImmediate(grass);
            Object.DestroyImmediate(ore);
        }

        private MinimapSurface Read(Vector2 origin, int side = 8)
        {
            var surface = new MinimapSurface(side, 1f);
            SlicedWork.RunToEnd(surface.Read(world, materials, new FlatGenerator(Level), origin, Iso, 2));
            return surface;
        }

        [Test]
        public void FlatGround_ReadsAtItsHeight()
        {
            MinimapSurface surface = Read(new Vector2(2f, 2f));
            foreach (float height in surface.Heights)
            {
                Assert.AreEqual(Level, height, 0.3f);
            }
            Assert.That(surface.Features, Has.All.EqualTo(MapFeature.None));
        }

        [Test]
        public void RaisedGround_WaterAndOre_Show()
        {
            // A pillar two samples over the ground at (5, 5), water a sample deep at (3, 3), ore on top at (6, 3).
            world.SetDensity(new Vector3Int(5, 5, 5), 1f);
            world.SetDensity(new Vector3Int(5, 6, 5), 1f);
            world.SetWater(new Vector3Int(3, 5, 3), 1f);
            world.SetMaterial(new Vector3Int(6, 4, 3), ore.Id);

            MinimapSurface surface = Read(Vector2.zero);
            Assert.Greater(surface.Heights[5 * 8 + 5], Level + 1.5f, "the edit shows in the height");
            Assert.Greater(surface.Ground[3 * 8 + 3].a, 0, "standing water");
            Assert.AreEqual(0, surface.Ground[1 * 8 + 1].a, "dry ground");
            Assert.AreEqual(MapFeature.Ore, surface.Features[3 * 8 + 6]);
        }

        [Test]
        public void UnloadedGround_IsUnexplored()
        {
            MinimapSurface surface = Read(new Vector2(12f, 4f));
            Assert.AreEqual(MapFeature.None, surface.Features[0], "x 12.5 is in a loaded chunk");
            Assert.AreEqual(MapFeature.Unexplored, surface.Features[7], "x 19.5 is past the loaded chunks");
            Assert.AreEqual(Level, surface.Heights[7], 1e-4f, "at the generated height");
        }

        [Test]
        public void CurvedGeneratedGround_IsNotBoulderBetweenItsLookUps()
        {
            // GL997: the generated height dips 3 m at every fourth column (where it is looked up) and meets the real
            // ground in between. The line between the look-ups undercuts the ground there by up to 3 m, but only the
            // columns really 3 m over the generated ground are boulders.
            var surface = new MinimapSurface(9, 1f);
            SlicedWork.RunToEnd(surface.Read(world, materials, new Scallops(), Vector2.zero, Iso, 2));
            for (int z = 0; z < 8; z++)
            {
                Assert.AreNotEqual(MapFeature.Boulder, surface.Features[z * 9 + 2], "x 2.5: on the generated ground");
                Assert.AreNotEqual(MapFeature.Boulder, surface.Features[z * 9 + 6], "x 6.5: on the generated ground");
                Assert.AreEqual(MapFeature.Boulder, surface.Features[z * 9 + 4], "x 4.5: 3 m over the generated ground");
            }
        }

        [Test]
        public void Boulders_StayPut_WhenTheOriginMoves()
        {
            // GL997: the map is read again round the player as they walk; what it marks must not jump with the origin.
            var here = new MinimapSurface(9, 1f);
            SlicedWork.RunToEnd(here.Read(world, materials, new Scallops(), Vector2.zero, Iso, 2));
            var moved = new MinimapSurface(9, 1f);
            SlicedWork.RunToEnd(moved.Read(world, materials, new Scallops(), new Vector2(2f, 1f), Iso, 2));
            for (int z = 0; z < 7; z++)
            {
                for (int x = 0; x < 7; x++)
                {
                    Assert.AreEqual(here.Features[(z + 1) * 9 + x + 2], moved.Features[z * 9 + x], $"at x {x + 2.5f}, z {z + 1.5f}");
                }
            }
        }

        // Level 3 m down at x 0.5, 4.5, 8.5..., back up to Level half-way between.
        private sealed class Scallops : HeightfieldGenerator<ScallopHeight>
        {
            public Scallops() : base(new ScallopHeight()) { }
        }

        private struct ScallopHeight : IHeightField
        {
            public float Height(float x, float z)
            {
                return Level - 3f + 3f * Mathf.Abs(Mathf.Sin(Mathf.PI * (x - 0.5f) / 4f));
            }
        }

        [Test]
        public void Canvas_StampsBoxesDiscsAndTowns()
        {
            var surface = new MinimapSurface(8, 1f);
            SlicedWork.RunToEnd(surface.Read(world, materials, new FlatGenerator(Level), Vector2.zero, Iso, 2));
            var canvas = new MinimapFeatureCanvas(16, 0.5f);
            canvas.CopyFrom(surface);

            // A 3 x 1 building turned a quarter: it runs north-south.
            canvas.StampBox(new Vector2(4f, 4f), new Vector2(3f, 1f), 90f, MapFeature.Building);
            Assert.AreEqual(MapFeature.Building, canvas.At(new Vector2(4.1f, 5.2f)));
            Assert.AreEqual(MapFeature.None, canvas.At(new Vector2(5.2f, 4.1f)));

            // A bush doesn't paint over the building, and a tiny one still marks its cell.
            canvas.StampDisc(new Vector2(4.1f, 4.1f), 0.6f, MapFeature.Bush);
            Assert.AreEqual(MapFeature.Building, canvas.At(new Vector2(4.1f, 4.1f)));
            canvas.StampDisc(new Vector2(1.1f, 1.1f), 0.05f, MapFeature.Bush);
            Assert.AreEqual(MapFeature.Bush, canvas.At(new Vector2(1.1f, 1.1f)));

            // A triangle of wall: inside is town, outside isn't.
            canvas.StampTown(new List<Vector2> { new Vector2(0f, 0f), new Vector2(8f, 0f), new Vector2(0f, 8f) });
            Assert.IsTrue(canvas.Town[canvas.Side * 2 + 2]);
            Assert.IsFalse(canvas.Town[canvas.Side * 14 + 14]);
        }
    }
}
