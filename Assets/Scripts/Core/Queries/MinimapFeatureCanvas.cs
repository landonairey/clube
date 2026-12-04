using System.Collections.Generic;
using UnityEngine;

namespace Clube.Core
{
    /// <summary>
    /// The minimap's outline layer (GL980): what stands where (<see cref="MapFeature"/>) and which ground is inside a
    /// town, on a grid finer than <see cref="MinimapSurface"/>'s so small things (bushes, house walls) keep their shape.
    /// Filled from the surface, then stamped with shapes from the game (bushes, building footprints, town walls). The
    /// minimap's shader outlines each run of one feature and the edge of the town ground. Positions in the world's frame.
    /// </summary>
    public sealed class MinimapFeatureCanvas
    {
        public MinimapFeatureCanvas(int side, float cellSize)
        {
            Side = Mathf.Max(1, side);
            CellSize = Mathf.Max(0.05f, cellSize);
            Features = new MapFeature[Side * Side];
            Town = new bool[Side * Side];
        }

        /// <summary>Cells a side.</summary>
        public int Side { get; }

        /// <summary>Metres a cell covers a side.</summary>
        public float CellSize { get; }

        /// <summary>The (x, z) of the grid's south-west corner.</summary>
        public Vector2 Origin { get; private set; }

        /// <summary>The (x, z) area the grid covers.</summary>
        public Rect Area => new Rect(Origin, Vector2.one * (Side * CellSize));

        /// <summary>What stands on each cell, rows from the south.</summary>
        public MapFeature[] Features { get; }

        /// <summary>True where the cell is inside a town.</summary>
        public bool[] Town { get; }

        /// <summary>Starts again over the area of <paramref name="surface"/>, each cell taking the feature of the column it lies in.</summary>
        public void CopyFrom(MinimapSurface surface)
        {
            Origin = surface.Origin;
            for (int z = 0; z < Side; z++)
            {
                for (int x = 0; x < Side; x++)
                {
                    Vector2 at = Origin + new Vector2((x + 0.5f) * CellSize, (z + 0.5f) * CellSize);
                    int sx = Mathf.Clamp(Mathf.FloorToInt((at.x - surface.Origin.x) / surface.CellSize), 0, surface.Side - 1);
                    int sz = Mathf.Clamp(Mathf.FloorToInt((at.y - surface.Origin.y) / surface.CellSize), 0, surface.Side - 1);
                    int index = z * Side + x;
                    Features[index] = surface.Features[sz * surface.Side + sx];
                    Town[index] = false;
                }
            }
        }

        /// <summary>Marks every cell whose middle is within <paramref name="radius"/> of <paramref name="centre"/>; at least the cell it falls in.</summary>
        public void StampDisc(Vector2 centre, float radius, MapFeature feature)
        {
            float r2 = radius * radius;
            ForCellsIn(new Rect(centre - Vector2.one * radius, Vector2.one * radius * 2f), (index, at) =>
            {
                if ((at - centre).sqrMagnitude <= r2 && !Overwrites(Features[index], feature))
                {
                    Features[index] = feature;
                }
            });
            if (ToCell(centre, out int cx, out int cz) && !Overwrites(Features[cz * Side + cx], feature))
            {
                Features[cz * Side + cx] = feature;
            }
        }

        /// <summary>Marks a rectangle <paramref name="size"/> (x across, y deep) turned <paramref name="yawDegrees"/> about y, as a building is.</summary>
        public void StampBox(Vector2 centre, Vector2 size, float yawDegrees, MapFeature feature)
        {
            float reach = size.magnitude * 0.5f;
            float radians = yawDegrees * Mathf.Deg2Rad;
            float cos = Mathf.Cos(radians), sin = Mathf.Sin(radians);
            Vector2 half = size * 0.5f;
            ForCellsIn(new Rect(centre - Vector2.one * reach, Vector2.one * reach * 2f), (index, at) =>
            {
                Vector2 d = at - centre;
                // Into the box's own frame: the inverse of a turn by the yaw about y (clockwise seen from above).
                float lx = d.x * cos - d.y * sin;
                float lz = d.x * sin + d.y * cos;
                if (Mathf.Abs(lx) <= half.x && Mathf.Abs(lz) <= half.y)
                {
                    Features[index] = feature;
                }
            });
        }

        /// <summary>Marks the ground inside an axis-aligned rectangle as town.</summary>
        public void StampTown(Rect area)
        {
            ForCellsIn(area, (index, at) => Town[index] = true);
        }

        /// <summary>Marks the ground inside a closed ring (a town wall) as town.</summary>
        public void StampTown(IReadOnlyList<Vector2> ring)
        {
            if (ring == null || ring.Count < 3)
            {
                return;
            }
            Vector2 min = ring[0], max = ring[0];
            foreach (Vector2 point in ring)
            {
                min = Vector2.Min(min, point);
                max = Vector2.Max(max, point);
            }
            ForCellsIn(Rect.MinMaxRect(min.x, min.y, max.x, max.y), (index, at) =>
            {
                if (Inside(ring, at))
                {
                    Town[index] = true;
                }
            });
        }

        /// <summary>The cell a point falls in; false outside the grid.</summary>
        public bool ToCell(Vector2 point, out int x, out int z)
        {
            x = Mathf.FloorToInt((point.x - Origin.x) / CellSize);
            z = Mathf.FloorToInt((point.y - Origin.y) / CellSize);
            return x >= 0 && z >= 0 && x < Side && z < Side;
        }

        /// <summary>The feature at a point; None outside the grid.</summary>
        public MapFeature At(Vector2 point)
        {
            return ToCell(point, out int x, out int z) ? Features[z * Side + x] : MapFeature.None;
        }

        // A building stays a building under a tree's crown or a bush stamped later.
        private static bool Overwrites(MapFeature existing, MapFeature incoming)
        {
            return existing == MapFeature.Building && incoming != MapFeature.Building;
        }

        private void ForCellsIn(Rect area, System.Action<int, Vector2> visit)
        {
            int x0 = Mathf.Max(0, Mathf.FloorToInt((area.xMin - Origin.x) / CellSize));
            int z0 = Mathf.Max(0, Mathf.FloorToInt((area.yMin - Origin.y) / CellSize));
            int x1 = Mathf.Min(Side - 1, Mathf.FloorToInt((area.xMax - Origin.x) / CellSize));
            int z1 = Mathf.Min(Side - 1, Mathf.FloorToInt((area.yMax - Origin.y) / CellSize));
            for (int z = z0; z <= z1; z++)
            {
                for (int x = x0; x <= x1; x++)
                {
                    visit(z * Side + x, Origin + new Vector2((x + 0.5f) * CellSize, (z + 0.5f) * CellSize));
                }
            }
        }

        // Even-odd rule.
        private static bool Inside(IReadOnlyList<Vector2> ring, Vector2 point)
        {
            bool inside = false;
            for (int i = 0, j = ring.Count - 1; i < ring.Count; j = i++)
            {
                Vector2 a = ring[i], b = ring[j];
                if ((a.y > point.y) != (b.y > point.y) && point.x < (b.x - a.x) * (point.y - a.y) / (b.y - a.y) + a.x)
                {
                    inside = true ^ inside;
                }
            }
            return inside;
        }
    }
}
