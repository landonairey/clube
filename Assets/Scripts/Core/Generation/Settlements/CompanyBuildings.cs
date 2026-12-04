using System.Collections.Generic;
using UnityEngine;

namespace Clube.Core
{
    /// <summary>
    /// The tutorial's Mining Corp buildings in terrain voxels (GL899), built the way settlement buildings are
    /// (<see cref="SettlementStructures.Blocks"/>): stone for the plinth and corner posts, boards for the floor and walls,
    /// trim boards for the roof. Each is a block list by voxel (its lowest corner, a global sample) for
    /// <see cref="SquareVoxels.Build"/>. Coordinates are the tutorial's map space (<see cref="CompanyWork"/>) shifted by an origin.
    /// </summary>
    public static class CompanyBuildings
    {
        /// <summary>Height of the warehouse's walls above its floor, metres.</summary>
        public const float WallHeight = 4.5f;

        /// <summary>Thickness of every wall, metres (two voxels at 0.25 m).</summary>
        public const float WallThickness = 0.5f;

        /// <summary>Height of the stone course at a wall's foot.</summary>
        public const float Plinth = 0.75f;

        /// <summary>The corner posts' width.</summary>
        public const float Post = 0.75f;

        /// <summary>How far the warehouse roof's ridge stands over its eaves.</summary>
        public const float Rise = 3f;

        /// <summary>How far a roof reaches past the walls.</summary>
        public const float Overhang = 0.5f;

        /// <summary>A doorway's width and height.</summary>
        public const float DoorWidth = 1.6f, DoorHeight = 2.4f;

        /// <summary>
        /// The dorm hall's south wall (map z) and where its locked door into the stores is (map x). GL998: the stores are an L
        /// round the hall's south and the crew lead's room's south (<see cref="LeadSouth"/>).
        /// </summary>
        public const float HallSouth = 7f, StoreDoorX = 47.25f;

        /// <summary>The crew lead's room's west wall (map x), its open doorway (map z) and its south wall onto the stores (map z).</summary>
        public const float LeadWest = 51f, LeadDoorZ = 14.6f, LeadSouth = 11.5f;

        /// <summary>The back door into the dorm hall (map x, in the north wall): the middle of the aisle between the bunks.</summary>
        public const float BackDoorX = 47.25f;

        /// <summary>The tool shed's size along and across its facing, its walls' height at the front and back.</summary>
        public const float ShedDepth = 2.5f, ShedWidth = 3f, ShedFront = 2.2f, ShedBack = 2.7f;

        /// <summary>The three materials a building is made of.</summary>
        public readonly struct Kinds
        {
            public Kinds(byte stone, byte boards, byte trim)
            {
                Stone = stone;
                Boards = boards;
                Trim = trim;
            }

            public readonly byte Stone, Boards, Trim;
        }

        /// <summary>The warehouse (<see cref="CompanyWork.Warehouse"/>): floor, walls with their doorways, posts and gabled roof.</summary>
        /// <param name="origin">Where map space's origin is in the world (zero on the Tutorial map).</param>
        public static Dictionary<Vector3Int, byte> Warehouse(Vector3 origin, float voxel, Kinds kinds)
        {
            var b = new Builder(origin, voxel);
            Rect r = CompanyWork.Warehouse;
            float g = CompanyWork.Ground;
            float t = WallThickness * 0.5f;
            // The floor, flush with the ground round it.
            b.Box(new Vector3(r.xMin - t, g - voxel, r.yMin - t), new Vector3(r.xMax + t, g, r.yMax + t), kinds.Boards);
            // Outer walls and the three inner ones: the dorm hall's south wall, the crew lead's room's west and south walls
            // (GL998: the stores are an L round the hall and the lead's room).
            Wall(b, kinds, new Vector3(r.xMin - t, g, r.yMax - t), new Vector3(r.xMax + t, g + WallHeight, r.yMax + t));
            Wall(b, kinds, new Vector3(r.xMin - t, g, r.yMin - t), new Vector3(r.xMax + t, g + WallHeight, r.yMin + t));
            Wall(b, kinds, new Vector3(r.xMin - t, g, r.yMin - t), new Vector3(r.xMin + t, g + WallHeight, r.yMax + t));
            Wall(b, kinds, new Vector3(r.xMax - t, g, r.yMin - t), new Vector3(r.xMax + t, g + WallHeight, r.yMax + t));
            Wall(b, kinds, new Vector3(r.xMin - t, g, HallSouth - t), new Vector3(LeadWest + t, g + WallHeight, HallSouth + t));
            Wall(b, kinds, new Vector3(LeadWest - t, g, HallSouth - t), new Vector3(LeadWest + t, g + WallHeight, r.yMax + t));
            Wall(b, kinds, new Vector3(LeadWest - t, g, LeadSouth - t), new Vector3(r.xMax + t, g + WallHeight, LeadSouth + t));
            // Stone posts at the outer corners.
            float p = Post * 0.5f;
            foreach (float x in new[] { r.xMin, r.xMax })
            {
                foreach (float z in new[] { r.yMin, r.yMax })
                {
                    b.Box(new Vector3(x - p, g, z - p), new Vector3(x + p, g + WallHeight, z + p), kinds.Stone);
                }
            }
            // The gabled roof, ridge along x, with the gable ends filled up to it.
            float half = r.height * 0.5f;
            b.Roof(new Rect(r.xMin - Overhang, r.yMin - Overhang, r.width + 2f * Overhang, r.height + 2f * Overhang),
                (x, z) => g + WallHeight + Rise * (1f - Mathf.Abs(z - r.center.y) / half), kinds.Trim);
            foreach (float x in new[] { r.xMin, r.xMax })
            {
                b.Gable(new Rect(x - t, r.yMin - t, WallThickness, r.height + WallThickness), g + WallHeight,
                    (cx, z) => g + WallHeight + Rise * (1f - Mathf.Abs(z - r.center.y) / half), kinds.Boards);
            }
            // Doorways: the back door, the stores' (a locked door stands in it), the crew lead's room.
            b.Clear(new Vector3(BackDoorX - DoorWidth * 0.5f, g, r.yMax - WallThickness), new Vector3(BackDoorX + DoorWidth * 0.5f, g + DoorHeight, r.yMax + WallThickness));
            b.Clear(new Vector3(StoreDoorX - DoorWidth * 0.5f, g, HallSouth - WallThickness), new Vector3(StoreDoorX + DoorWidth * 0.5f, g + DoorHeight, HallSouth + WallThickness));
            b.Clear(new Vector3(LeadWest - WallThickness, g, LeadDoorZ - DoorWidth * 0.5f), new Vector3(LeadWest + WallThickness, g + DoorHeight, LeadDoorZ + DoorWidth * 0.5f));
            return b.Blocks;
        }

        /// <summary>
        /// The tool shed: a small closed hut on a stone plinth with a lean-to roof falling towards its front. Its front faces
        /// +x in map space; <paramref name="at"/> is its footprint's centre at ground level, map space.
        /// </summary>
        public static Dictionary<Vector3Int, byte> Shed(Vector3 origin, Vector3 at, float voxel, Kinds kinds)
        {
            var b = new Builder(origin, voxel);
            float d = ShedDepth * 0.5f;
            float w = ShedWidth * 0.5f;
            float g = at.y;
            var min = new Vector3(at.x - d, g, at.z - w);
            var max = new Vector3(at.x + d, g, at.z + w);
            b.Box(new Vector3(min.x, g - voxel, min.z), new Vector3(max.x, g, max.z), kinds.Stone);
            float t = voxel;
            System.Func<float, float, float> top = (x, z) => g + ShedBack + (ShedFront - ShedBack) * (x - min.x) / ShedDepth;
            // Four one-voxel walls on a stone plinth, each up to the roof's slope.
            b.Gable(new Rect(min.x, min.z, ShedDepth, t), g, top, kinds.Boards);
            b.Gable(new Rect(min.x, max.z - t, ShedDepth, t), g, top, kinds.Boards);
            b.Gable(new Rect(min.x, min.z, t, ShedWidth), g, top, kinds.Boards);
            b.Gable(new Rect(max.x - t, min.z, t, ShedWidth), g, top, kinds.Boards);
            b.Box(new Vector3(min.x, g, min.z), new Vector3(max.x, g + Plinth * 0.5f, max.z), kinds.Stone, hollow: t);
            b.Roof(new Rect(min.x - Overhang * 0.5f, min.z - Overhang * 0.5f, ShedDepth + Overhang, ShedWidth + Overhang), top, kinds.Trim);
            return b.Blocks;
        }

        // A wall's box: a stone course at its foot, boards above.
        private static void Wall(Builder b, Kinds kinds, Vector3 min, Vector3 max)
        {
            b.Box(min, new Vector3(max.x, Mathf.Min(max.y, min.y + Plinth), max.z), kinds.Stone);
            b.Box(new Vector3(min.x, min.y + Plinth, min.z), max, kinds.Boards);
        }

        // Fills voxels whose centres fall in boxes given in map space.
        private sealed class Builder
        {
            private readonly Vector3 origin;
            private readonly float voxel;

            public Builder(Vector3 origin, float voxel)
            {
                this.origin = origin;
                this.voxel = voxel;
            }

            public Dictionary<Vector3Int, byte> Blocks { get; } = new Dictionary<Vector3Int, byte>();

            // The first and one-past-last voxel index whose centre lies in [a, b) (world metres).
            private void Range(float a, float b, out int from, out int to)
            {
                from = Mathf.RoundToInt(a / voxel);
                to = Mathf.Max(from + 1, Mathf.RoundToInt(b / voxel));
            }

            private Vector3 Centre(int x, int y, int z)
            {
                return new Vector3((x + 0.5f) * voxel, (y + 0.5f) * voxel, (z + 0.5f) * voxel) - origin;
            }

            // Every voxel in a box (map space); with hollow above zero, only the ring that thick round its sides.
            public void Box(Vector3 min, Vector3 max, byte material, float hollow = 0f)
            {
                Vector3 a = min + origin;
                Vector3 c = max + origin;
                Range(a.x, c.x, out int x0, out int x1);
                Range(a.y, c.y, out int y0, out int y1);
                Range(a.z, c.z, out int z0, out int z1);
                for (int x = x0; x < x1; x++)
                {
                    for (int z = z0; z < z1; z++)
                    {
                        if (hollow > 0f)
                        {
                            Vector3 m = Centre(x, 0, z);
                            if (m.x > min.x + hollow && m.x < max.x - hollow && m.z > min.z + hollow && m.z < max.z - hollow)
                            {
                                continue;
                            }
                        }
                        for (int y = y0; y < y1; y++)
                        {
                            Blocks[new Vector3Int(x, y, z)] = material;
                        }
                    }
                }
            }

            // Takes every voxel in a box (map space) out again: a doorway.
            public void Clear(Vector3 min, Vector3 max)
            {
                Vector3 a = min + origin;
                Vector3 c = max + origin;
                Range(a.x, c.x, out int x0, out int x1);
                Range(a.y, c.y, out int y0, out int y1);
                Range(a.z, c.z, out int z0, out int z1);
                for (int x = x0; x < x1; x++)
                {
                    for (int y = y0; y < y1; y++)
                    {
                        for (int z = z0; z < z1; z++)
                        {
                            Blocks.Remove(new Vector3Int(x, y, z));
                        }
                    }
                }
            }

            // A roof two voxels thick over an area (map space), its top at height(x, z): two so a step never leaves a gap.
            public void Roof(Rect area, System.Func<float, float, float> height, byte material)
            {
                Range(area.xMin + origin.x, area.xMax + origin.x, out int x0, out int x1);
                Range(area.yMin + origin.z, area.yMax + origin.z, out int z0, out int z1);
                for (int x = x0; x < x1; x++)
                {
                    for (int z = z0; z < z1; z++)
                    {
                        Vector3 m = Centre(x, 0, z);
                        int top = Mathf.FloorToInt((height(m.x, m.z) + origin.y) / voxel);
                        Blocks[new Vector3Int(x, top, z)] = material;
                        Blocks[new Vector3Int(x, top - 1, z)] = material;
                    }
                }
            }

            // Fills columns over an area (map space) from a height up to under the roof at height(x, z).
            public void Gable(Rect area, float bottom, System.Func<float, float, float> height, byte material)
            {
                Range(area.xMin + origin.x, area.xMax + origin.x, out int x0, out int x1);
                Range(area.yMin + origin.z, area.yMax + origin.z, out int z0, out int z1);
                int y0 = Mathf.RoundToInt((bottom + origin.y) / voxel);
                for (int x = x0; x < x1; x++)
                {
                    for (int z = z0; z < z1; z++)
                    {
                        Vector3 m = Centre(x, 0, z);
                        int top = Mathf.FloorToInt((height(m.x, m.z) + origin.y) / voxel) - 1;
                        for (int y = y0; y < top; y++)
                        {
                            Blocks[new Vector3Int(x, y, z)] = material;
                        }
                    }
                }
            }
        }
    }
}
