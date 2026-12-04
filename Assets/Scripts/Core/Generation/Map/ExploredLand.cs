using System;
using UnityEngine;

namespace Clube.Core
{
    /// <summary>
    /// What of the bounded map the player has explored (GL994): a grid of cells over the map's bounds, each explored
    /// for good once the player comes within a reach of its centre. The world map draws explored land in full and the
    /// rest as the seed preview's contour sketch (<see cref="MapContours"/>, blended by <see cref="Blend"/>). Saved as a
    /// short string of bits (<see cref="Save"/>).
    /// </summary>
    public sealed class ExploredLand
    {
        /// <summary>Metres a cell spans a side.</summary>
        public const float DefaultCellSize = 20f;

        /// <summary>Metres round the player that are explored.</summary>
        public const float DefaultReach = 100f;

        private readonly bool[] explored;

        public ExploredLand(Rect area, float cellSize = DefaultCellSize)
        {
            Area = area;
            CellSize = Mathf.Max(1f, cellSize);
            Columns = Mathf.Max(1, Mathf.CeilToInt(area.width / CellSize));
            Rows = Mathf.Max(1, Mathf.CeilToInt(area.height / CellSize));
            explored = new bool[Columns * Rows];
        }

        /// <summary>The map's bounds, in the world view's (x, z).</summary>
        public Rect Area { get; }

        public float CellSize { get; }

        public int Columns { get; }

        public int Rows { get; }

        /// <summary>Cells explored so far.</summary>
        public int ExploredCount { get; private set; }

        /// <summary>Goes up whenever a cell is newly explored, so a picture drawn from this knows to be drawn again.</summary>
        public int Version { get; private set; }

        /// <summary>Explores every cell whose centre is within <paramref name="reach"/> of <paramref name="at"/>; true if any was new.</summary>
        public bool Explore(Vector2 at, float reach = DefaultReach)
        {
            reach = Mathf.Max(0f, reach);
            int x0 = Mathf.Max(0, Mathf.FloorToInt((at.x - reach - Area.xMin) / CellSize));
            int x1 = Mathf.Min(Columns - 1, Mathf.FloorToInt((at.x + reach - Area.xMin) / CellSize));
            int z0 = Mathf.Max(0, Mathf.FloorToInt((at.y - reach - Area.yMin) / CellSize));
            int z1 = Mathf.Min(Rows - 1, Mathf.FloorToInt((at.y + reach - Area.yMin) / CellSize));
            float reachSquared = reach * reach;
            bool any = false;
            for (int z = z0; z <= z1; z++)
            {
                for (int x = x0; x <= x1; x++)
                {
                    int i = z * Columns + x;
                    if (explored[i] || (CentreOf(x, z) - at).sqrMagnitude > reachSquared)
                    {
                        continue;
                    }
                    explored[i] = true;
                    ExploredCount++;
                    any = true;
                }
            }
            if (any)
            {
                Version++;
            }
            return any;
        }

        /// <summary>True when the cell holding <paramref name="at"/> is explored; false off the map.</summary>
        public bool IsExplored(Vector2 at)
        {
            int x = Mathf.FloorToInt((at.x - Area.xMin) / CellSize), z = Mathf.FloorToInt((at.y - Area.yMin) / CellSize);
            return x >= 0 && z >= 0 && x < Columns && z < Rows && explored[z * Columns + x];
        }

        /// <summary>How explored <paramref name="at"/> is, 0 to 1, blended between cell centres so the edge is soft.</summary>
        public float Blend(Vector2 at)
        {
            float fx = (at.x - Area.xMin) / CellSize - 0.5f, fz = (at.y - Area.yMin) / CellSize - 0.5f;
            int x = Mathf.FloorToInt(fx), z = Mathf.FloorToInt(fz);
            float tx = fx - x, tz = fz - z;
            float south = Mathf.Lerp(Cell(x, z), Cell(x + 1, z), tx);
            float north = Mathf.Lerp(Cell(x, z + 1), Cell(x + 1, z + 1), tx);
            return Mathf.Lerp(south, north, tz);
        }

        private float Cell(int x, int z)
        {
            x = Mathf.Clamp(x, 0, Columns - 1);
            z = Mathf.Clamp(z, 0, Rows - 1);
            return explored[z * Columns + x] ? 1f : 0f;
        }

        private Vector2 CentreOf(int x, int z)
        {
            return new Vector2(Area.xMin + (x + 0.5f) * CellSize, Area.yMin + (z + 0.5f) * CellSize);
        }

        /// <summary>The explored cells as "columns x rows:" and their bits in base 64.</summary>
        public string Save()
        {
            var bytes = new byte[(explored.Length + 7) / 8];
            for (int i = 0; i < explored.Length; i++)
            {
                if (explored[i])
                {
                    bytes[i >> 3] |= (byte)(1 << (i & 7));
                }
            }
            return $"{Columns}x{Rows}:{Convert.ToBase64String(bytes)}";
        }

        /// <summary>
        /// Adds the cells of a <see cref="Save"/>d string to those explored now. False, changing nothing, when it is not
        /// one or was saved for a grid of another size (another map).
        /// </summary>
        public bool Restore(string saved)
        {
            if (string.IsNullOrEmpty(saved))
            {
                return false;
            }
            int colon = saved.IndexOf(':');
            if (colon < 0 || saved.Substring(0, colon) != $"{Columns}x{Rows}")
            {
                return false;
            }
            byte[] bytes;
            try
            {
                bytes = Convert.FromBase64String(saved.Substring(colon + 1));
            }
            catch (FormatException)
            {
                return false;
            }
            if (bytes.Length != (explored.Length + 7) / 8)
            {
                return false;
            }
            bool any = false;
            for (int i = 0; i < explored.Length; i++)
            {
                if (!explored[i] && (bytes[i >> 3] & (1 << (i & 7))) != 0)
                {
                    explored[i] = true;
                    ExploredCount++;
                    any = true;
                }
            }
            if (any)
            {
                Version++;
            }
            return true;
        }

        /// <summary>
        /// The world map's picture with the fog laid on (GL994): each pixel of <paramref name="full"/> where it is
        /// explored, of <paramref name="sketch"/> where not, blended over the soft edge. Both are
        /// <paramref name="resolution"/> a side over <see cref="Area"/>, rows from the south.
        /// </summary>
        public void Compose(Color32[] full, Color32[] sketch, int resolution, Color32[] into)
        {
            float step = Area.width / resolution, stepZ = Area.height / resolution;
            for (int z = 0; z < resolution; z++)
            {
                float pz = Area.yMin + (z + 0.5f) * stepZ;
                for (int x = 0; x < resolution; x++)
                {
                    int i = x + z * resolution;
                    float t = Blend(new Vector2(Area.xMin + (x + 0.5f) * step, pz));
                    // Sharpened a little, so the edge is a soft band rather than a long fade.
                    t = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.25f, 0.75f, t));
                    into[i] = t >= 1f ? full[i] : t <= 0f ? sketch[i] : Color32.Lerp(sketch[i], full[i], t);
                }
            }
        }
    }
}
