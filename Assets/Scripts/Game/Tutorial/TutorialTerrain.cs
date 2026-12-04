using Clube.Core;
using UnityEngine;

namespace Clube.Game
{
    /// <summary>
    /// The tutorial map's terrain touches, written through the world's edit path once the ground has streamed in
    /// (GL545, GL547): the crew's terraced open pit (GL900, GL989), a short stone wall from each side of the warehouse into
    /// the mountain, and rock instead of grass at the mountain's foot. All only add to the ground or empty it, so they can be
    /// run again as more of it loads. On the bounded map (GL734, GL989) the settlement's writer has already levelled the
    /// company's ground and cut the pit into the land; only the pit is carved again there (it changes nothing that is
    /// already dug), since no mountain closes the yard in.
    /// </summary>
    public static class TutorialTerrain
    {
        private const float WallHeight = 4f;
        private const float WallThickness = 1.5f;
        // How far into the mountain each wall runs past the fields' side.
        private const float WallInto = 3f;

        // The mountain's grass reaches this far up and out from the fields' edge; past it the face is already rock.
        private const float FootHeight = 5f;
        private const float FootReach = 8f;

        /// <summary>
        /// The crew's terraced open pit on the Tutorial map (map space, GL900): north of the warehouse in the fields, its rim
        /// inside them. GL989: a wide floor, started deep enough that it is stone. On the bounded map the quarry's own
        /// (<see cref="QuarryYard.MapPit"/>) is used, its rim at the land's height.
        /// </summary>
        public static readonly TerracedPit Pit = new TerracedPit(CompanyWork.PitCentre, CompanyWork.Ground, CompanyWork.PitRim, CompanyWork.PitFloor);

        /// <summary>
        /// Stamps the walls, turns the mountain's foot to stone and carves the pit to its starting level. Map space.
        /// </summary>
        /// <param name="origin">Where the map space's origin is in the world's own space: zero on the Tutorial map, the quarry's offset on the bounded map.</param>
        /// <param name="pit">The pit in map space.</param>
        /// <param name="level">The pit's starting level.</param>
        public static void Apply(WorldView world, Vector3 origin, TerracedPit pit, int level)
        {
            MaterialRegistry materials = world.Config.Materials;
            if (materials == null || world.World == null)
            {
                return;
            }
            float iso = world.Config.IsoLevel;
            // GL989: the walls and the stone foot belong to the Tutorial map's mountain; the bounded map has neither.
            if (origin == Vector3.zero)
            {
                VoxelMaterial wall = materials.Find("Loose stone");
                VoxelMaterial stone = materials.Find("Stone");
                if (wall != null)
                {
                    StampWalls(world.World, wall.Id, iso);
                }
                if (stone != null)
                {
                    StoneFoot(world.World, stone.Id, iso);
                }
            }
            // Only empties ground, so running it again as more loads (or after the crew has dug deeper) undoes nothing.
            pit.Shifted(origin).Carve(world.World, level, 0.5f, iso);
        }

        // One short wall from the middle of each side of the building out into the mountain, so the only way to the front
        // doors is through the building (GL532). The mountain is steeper than a player can walk, so the wall ends well
        // inside its face, with no gap round the end.
        private static void StampWalls(World world, byte material, float iso)
        {
            Rect r = CompanyWork.Warehouse;
            float midZ = r.center.y;
            float west = CompanyWork.Fields.xMin - WallInto, east = CompanyWork.Fields.xMax + WallInto;
            TownStructures.StampWallRun(world, new Vector2(r.xMin + 0.3f, midZ), new Vector2(west, midZ), WallThickness, WallHeight, Ground, material, iso);
            TownStructures.StampWallRun(world, new Vector2(r.xMax - 0.3f, midZ), new Vector2(east, midZ), WallThickness, WallHeight, Ground, material, iso);
        }

        private static float Ground(Vector2 at)
        {
            return CompanyWork.Height(at.x, at.y);
        }

        // Grass and dirt on the mountain side, from the foot up to about head height, become stone (GL557): every sample with
        // any density, below the ground's dips and right up to the fields' edge, so no grass lip is left for mining to find.
        private static void StoneFoot(World world, byte stone, float iso)
        {
            WorldGrid grid = world.Grid;
            Rect f = CompanyWork.Fields;
            float g = CompanyWork.Ground;
            Vector3Int min = grid.WorldToNearestSample(new Vector3(f.xMin - FootReach, g - 5f, CompanyWork.Warehouse.yMin - FootReach));
            Vector3Int max = grid.WorldToNearestSample(new Vector3(f.xMax + FootReach, g + FootHeight, f.yMax + FootReach));
            for (int x = min.x; x <= max.x; x++)
            {
                for (int z = min.z; z <= max.z; z++)
                {
                    Vector3 column = grid.SampleToWorld(new Vector3Int(x, 0, z));
                    if (CompanyWork.OutOfFields(column.x, column.z) <= 0f)
                    {
                        continue;
                    }
                    for (int y = min.y; y <= max.y; y++)
                    {
                        var sample = new Vector3Int(x, y, z);
                        if (world.TryGetOwner(sample, out Chunk chunk, out Vector3Int local) && chunk.GetDensity(local) > 0)
                        {
                            world.SetMaterial(sample, stone);
                        }
                    }
                }
            }
        }
    }
}
