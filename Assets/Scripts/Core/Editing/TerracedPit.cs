using System.Collections.Generic;
using UnityEngine;

namespace Clube.Core
{
    /// <summary>
    /// GL900: a terraced conical open pit, dug a level at a time. Level n is n benches deep: from the rim inward the ground
    /// drops <see cref="BenchHeight"/> down a riser <see cref="RiserRun"/> wide (gentler than 45°, so animals and people
    /// walk it), then runs flat for a bench, down to a floor of <see cref="FloorReach"/> (GL989: given per pit,
    /// <see cref="FloorRadius"/> unless; the quarry's is wide, a working floor). Each new level pushes the rim out
    /// a bench and a riser and sinks the floor one bench, until the rim reaches <see cref="MaxRim"/>; past that the benches
    /// narrow so the pit keeps going down inside the same rim, with no last level. Pure geometry, plus
    /// <see cref="Carve"/>, which empties a level through the world's edit path (A7).
    /// </summary>
    public readonly struct TerracedPit
    {
        /// <summary>Metres each level sinks the floor.</summary>
        public const float BenchHeight = 1f;

        /// <summary>The flat bench's width, while the rim has room.</summary>
        public const float BenchWidth = 1f;

        /// <summary>The riser's width (its slope is <see cref="BenchHeight"/> over this: about 37°).</summary>
        public const float RiserRun = 1.3f;

        /// <summary>The floor's radius.</summary>
        public const float FloorRadius = 1.5f;

        /// <summary>The middle of the pit (x, z).</summary>
        public readonly Vector2 Centre;

        /// <summary>The ground's height round the pit: where the rim is.</summary>
        public readonly float Top;

        /// <summary>The furthest the rim ever reaches from the middle.</summary>
        public readonly float MaxRim;

        /// <summary>The floor's radius: the flat middle at every level.</summary>
        public readonly float FloorReach;

        public TerracedPit(Vector2 centre, float top, float maxRim, float floorRadius = FloorRadius)
        {
            Centre = centre;
            Top = top;
            FloorReach = Mathf.Max(0.5f, floorRadius);
            MaxRim = Mathf.Max(maxRim, FloorReach + BenchWidth + RiserRun);
        }

        /// <summary>The same pit moved by an offset (map space to the world's).</summary>
        public TerracedPit Shifted(Vector3 offset)
        {
            return new TerracedPit(Centre + new Vector2(offset.x, offset.z), Top + offset.y, MaxRim, FloorReach);
        }

        /// <summary>The same pit with its rim at another height (GL989: the quarry's follows the land it is cut into).</summary>
        public TerracedPit WithTop(float top)
        {
            return new TerracedPit(Centre, top, MaxRim, FloorReach);
        }

        // The width of one bench and riser at a level: the full width while the rim has room, narrower after.
        private float Period(int level)
        {
            float full = BenchWidth + RiserRun;
            return level <= 0 ? full : Mathf.Min(full, (MaxRim - FloorReach) / level);
        }

        /// <summary>The rim's radius at a level (the floor's, at none).</summary>
        public float Rim(int level)
        {
            return FloorReach + Mathf.Max(0, level) * Period(level);
        }

        /// <summary>The floor's height at a level.</summary>
        public float Floor(int level)
        {
            return Top - Mathf.Max(0, level) * BenchHeight;
        }

        /// <summary>Metres under <see cref="Top"/> the finished level's ground is at a distance from the middle.</summary>
        public float DepthAt(float distance, int level)
        {
            if (level <= 0)
            {
                return 0f;
            }
            float period = Period(level);
            float run = period * RiserRun / (BenchWidth + RiserRun);
            float inward = Rim(level) - distance;
            if (inward <= 0f)
            {
                return 0f;
            }
            int step = Mathf.FloorToInt(inward / period);
            if (step >= level)
            {
                return level * BenchHeight;
            }
            float into = inward - step * period;
            return (step + Mathf.Min(1f, into / run)) * BenchHeight;
        }

        /// <summary>The finished level's ground height at a point (x, z).</summary>
        public float GroundAt(Vector2 at, int level)
        {
            return Top - DepthAt((at - Centre).magnitude, level);
        }

        /// <summary>True for a point dug out at this level (above its ground, under the top).</summary>
        public bool Contains(Vector3 point, int level)
        {
            return point.y <= Top + 0.01f && point.y > GroundAt(new Vector2(point.x, point.z), level);
        }

        /// <summary>
        /// Empties every solid sample of the level up to <paramref name="above"/> metres over the top (a starting pit, or one
        /// to bring back after the ground reloads); returns how many it emptied.
        /// </summary>
        public int Carve(World world, int level, float above, float iso)
        {
            WorldGrid grid = world.Grid;
            float rim = Rim(level);
            Vector3Int low = grid.WorldToNearestSample(new Vector3(Centre.x - rim, Floor(level) - grid.VoxelSize, Centre.y - rim));
            Vector3Int high = grid.WorldToNearestSample(new Vector3(Centre.x + rim, Top + above, Centre.y + rim));
            int emptied = 0;
            for (int z = low.z; z <= high.z; z++)
            {
                for (int x = low.x; x <= high.x; x++)
                {
                    Vector3 column = grid.SampleToWorld(new Vector3Int(x, 0, z));
                    float ground = GroundAt(new Vector2(column.x, column.z), level);
                    if (ground >= Top)
                    {
                        continue;
                    }
                    for (int y = low.y; y <= high.y; y++)
                    {
                        var sample = new Vector3Int(x, y, z);
                        if (grid.SampleToWorld(sample).y <= ground || !world.TryGetOwner(sample, out Chunk chunk, out Vector3Int local)
                            || chunk.GetDensity(local) < iso)
                        {
                            continue;
                        }
                        world.SetDensity(sample, 0f);
                        emptied++;
                    }
                }
            }
            return emptied;
        }

        /// <summary>
        /// The points a digger strikes to take a section of the pit (angles in radians, from +x towards +z) down to a level:
        /// on a grid <paramref name="spacing"/> apart, each with a ball of <paramref name="radius"/> wholly inside the level (so
        /// no strike cuts past the finished shape), top first, then outermost first: the rim is worked back before the floor
        /// goes down.
        /// </summary>
        public void StrikePoints(int level, float fromAngle, float toAngle, float spacing, float radius, List<Vector3> points)
        {
            points.Clear();
            float rim = Rim(level);
            var found = new List<(Vector3 Point, float Distance)>();
            for (float y = Top - radius; y >= Floor(level) + radius - 0.001f; y -= spacing)
            {
                for (float r = rim - radius; r >= 0f; r -= spacing)
                {
                    int count = Mathf.Max(1, Mathf.RoundToInt(r * Mathf.Abs(toAngle - fromAngle) / spacing));
                    for (int i = 0; i < count; i++)
                    {
                        float angle = Mathf.Lerp(fromAngle, toAngle, (i + 0.5f) / count);
                        var p = new Vector3(Centre.x + Mathf.Cos(angle) * r, y, Centre.y + Mathf.Sin(angle) * r);
                        if (BallInside(p, radius, level))
                        {
                            found.Add((p, r));
                        }
                    }
                }
            }
            found.Sort((a, b) =>
            {
                int byHeight = b.Point.y.CompareTo(a.Point.y);
                return byHeight != 0 ? byHeight : b.Distance.CompareTo(a.Distance);
            });
            foreach ((Vector3 p, float _) in found)
            {
                points.Add(p);
            }
        }

        // A ball inside the level: its bottom and its sides, and a step out and down, all over the level's ground.
        private bool BallInside(Vector3 p, float radius, int level)
        {
            if (!Contains(p + Vector3.down * radius, level))
            {
                return false;
            }
            float slant = radius * 0.7071f;
            Vector2 outward = new Vector2(p.x - Centre.x, p.z - Centre.y);
            outward = outward.sqrMagnitude > 1e-6f ? outward.normalized : Vector2.right;
            var side = new Vector3(outward.x, 0f, outward.y);
            return Contains(p + side * radius, level) && Contains(p + (side + Vector3.down) * slant, level);
        }
    }
}
