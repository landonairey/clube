using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace Clube.Core.Tests
{
    /// <summary>
    /// GL849: the tutorial's quarry pit on seed 1 had thin stone walls of uncut ground across its floor, one right in front of
    /// the spawn, and a tree drawn in stone. GL989: the sunken yard is gone; the pit is cut into the land instead.
    /// </summary>
    public class QuarryPitTests
    {
        private const float Voxel = 0.25f;
        private const float Iso = 0.5f;

        private readonly List<Object> made = new List<Object>();

        [TearDown]
        public void TearDown()
        {
            foreach (Object thing in made)
            {
                Object.DestroyImmediate(thing);
            }
            made.Clear();
        }

        private static World NewWorld()
        {
            return new World(new Vector3Int(16, 16, 16), Voxel, samples => new ByteVoxelStorage(samples));
        }

        // Loads every chunk a box of ground needs, from a height to another.
        private static void LoadAround(World world, ITerrainGenerator generator, Rect box, float low, float high)
        {
            WorldGrid grid = world.Grid;
            Vector3Int min = grid.WorldToChunk(new Vector3(box.xMin - 1f, low, box.yMin - 1f));
            Vector3Int max = grid.WorldToChunk(new Vector3(box.xMax + 1f, high, box.yMax + 1f));
            for (int x = min.x; x <= max.x; x++)
            {
                for (int y = min.y; y <= max.y; y++)
                {
                    for (int z = min.z; z <= max.z; z++)
                    {
                        world.Load(new Vector3Int(x, y, z), generator);
                    }
                }
            }
        }

        private static bool Solid(World world, float x, float y, float z)
        {
            return (world.GetDensity(world.Grid.WorldToNearestSample(new Vector3(x, y, z))) ?? 0f) >= Iso;
        }

        [Test]
        public void TilesSharingAnEdgeOnARowOfSamples_BothLevelIt()
        {
            // Seed 1's pit (Crowworth Village): floor (152, 800.25) 40 x 52 m, sunk to 41.5 m; with its 3 m ramp the writer
            // cuts it into 20 rows of 2.9 m tiles, and the edges at 811.75, 826.25 and 840.75 fall on rows of samples.
            // Rounding put each of those rows a hair outside both tiles, and the land stood there at its own height.
            const float floor = 41.5f, land = 47.5f, ramp = 3f;
            var area = new Rect(152f, 800.25f, 40f, 52f);
            var outer = Rect.MinMaxRect(area.xMin - ramp, area.yMin - ramp, area.xMax + ramp, area.yMax + ramp);
            int deep = Mathf.CeilToInt(outer.height / SettlementWriter.TileSize);
            var strip = Rect.MinMaxRect(170f, outer.yMin, 174f, outer.yMax);
            World world = NewWorld();
            LoadAround(world, new FlatGenerator(land), strip, floor - 2f, land + 6f);

            for (int j = 0; j < deep; j++)
            {
                // The writer's own split of its rows (SettlementWriter's constructor).
                var box = new Rect(outer.xMin, outer.yMin + j * outer.height / deep, outer.width, outer.height / deep);
                GroundLeveling.Level(world, null, new GroundLeveling.Area
                {
                    Centre = box.center, Half = box.size * 0.5f, Natural = (x, z) => land, Headroom = 3f,
                    Surface = (x, z, ground) => floor,
                    Inside = (x, z) => x >= strip.xMin && x <= strip.xMax && SettlementSite.Beyond(area, new Vector2(x, z)) < ramp,
                }, Iso);
            }

            for (float z = area.yMin; z <= area.yMax; z += Voxel)
            {
                Assert.IsFalse(Solid(world, 172f, floor + 1f, z), $"no ground standing on the floor at z {z}");
                Assert.IsTrue(Solid(world, 172f, floor - 0.5f, z), $"the floor itself at z {z}");
            }
        }

        [Test]
        public void TheQuarryPit_IsCutIntoTheLand_UnderItsSoil_AndTheLandRoundItIsLeft()
        {
            // GL989: no sunken yard; the writer cuts the open pit into the land beside the company's level ground.
            VoxelMaterial grass = VoxelMaterial.Create(1, "Grass"), stone = VoxelMaterial.Create(2, "Stone"), oak = VoxelMaterial.Create(3, "Oak boards"),
                maple = VoxelMaterial.Create(4, "Maple boards");
            made.AddRange(new Object[] { grass, stone, oak, maple });
            MaterialRegistry registry = MaterialRegistry.Create(grass, stone, oak, maple);
            made.Add(registry);
            const float land = 40f;
            var generator = new FlatGenerator(land);
            var rules = new SettlementSiteRules();
            var village = new PlannedSettlement
            {
                Index = 3, Type = SettlementType.Defaults().Find(t => t.Id == "village"), Position = new Vector2(1000f, 1000f), Name = "Test quarry",
                Population = 6, IsQuarry = true,
            };
            village.Shops.Add(new PlannedShop { Specialty = EconomySpecialty.Defaults()[0], Reason = "test" });
            SettlementSite site = SettlementLayout.Plan(village, 32f, rules, (x, z) => land, voxel: Voxel);
            QuarryYard yard = site.Quarry;
            Assert.IsNotNull(yard);
            TerracedPit pit = yard.Pit;
            Assert.AreEqual(CompanyWork.PitStartLevel, yard.PitLevel, "level land needs only the starting depth");
            var street = new RoadClassDefinition { Class = RoadClass.Footpath, Width = 2.5f, Surface = "Grass", GradeLength = 8f, MaxCut = 8f, Shoulder = 0.75f };
            var writer = new SettlementWriter(site, street, street);
            var materials = new SettlementWriter.Materials { Bank = stone, Stone = stone, Boards = oak, Trim = maple };
            World world = NewWorld();
            float rim = pit.Rim(yard.PitLevel);
            var box = new Rect(pit.Centre - Vector2.one * (rim + 2f), Vector2.one * (rim + 2f) * 2f);
            LoadAround(world, generator, box, pit.Floor(yard.PitLevel) - 2f, land + 6f);

            for (int i = 0; i < writer.Pieces; i++)
            {
                if (writer.KindOf(i) == 0 && writer.Footprint(i).Overlaps(box))
                {
                    writer.Write(world, registry, materials, (x, z) => land, Iso, i);
                }
            }

            float floor = pit.Floor(yard.PitLevel);
            Assert.LessOrEqual(floor, land - CompanyWork.PitSoil, "the floor is under the grass and dirt");
            for (float d = -pit.FloorReach + 0.5f; d <= pit.FloorReach - 0.5f; d += 0.5f)
            {
                Assert.IsFalse(Solid(world, pit.Centre.x + d, floor + 0.5f, pit.Centre.y), $"open over the floor at {d}");
                Assert.IsTrue(Solid(world, pit.Centre.x + d, floor - 0.5f, pit.Centre.y), $"the floor itself at {d}");
            }
            // A bench halfway out stands at its own height, and past the rim the land is as it was.
            float half = (pit.FloorReach + rim) * 0.5f;
            float bench = pit.GroundAt(pit.Centre + new Vector2(half, 0f), yard.PitLevel);
            Assert.IsFalse(Solid(world, pit.Centre.x + half, bench + 0.5f, pit.Centre.y));
            Assert.IsTrue(Solid(world, pit.Centre.x + half, bench - 0.5f, pit.Centre.y));
            Assert.IsTrue(Solid(world, pit.Centre.x + rim + 1.5f, land - 0.5f, pit.Centre.y), "the land past the rim");
            Assert.IsFalse(Solid(world, pit.Centre.x + rim + 1.5f, land + 0.5f, pit.Centre.y));
        }
    }
}
