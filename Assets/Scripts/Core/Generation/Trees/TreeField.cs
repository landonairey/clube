using System.Collections.Generic;
using Unity.Collections;
using Unity.Mathematics;
using UnityEngine;

namespace Clube.Core
{
    /// <summary>
    /// Places trees through a world (GL30), the way <see cref="OreField"/> places ore: the ground is
    /// cut into square cells, and whether a cell has a tree, where in the cell it stands and its
    /// shape (<see cref="TreeShape"/>) come from the seed and the cell alone. So a tree doesn't
    /// depend on which chunks are loaded, and every chunk it reaches gets the same parts.
    /// </summary>
    /// <remarks>
    /// <para>A tree grows only where the terrain's surface under it is flat enough
    /// (<see cref="TreeGeneration.MaxSlope"/>), found from the generator's depth, which is a pure
    /// function of position. Placing runs on the main thread and is cached per cell; generation
    /// jobs stamp the parts (<see cref="TreeStamp"/>).</para>
    /// </remarks>
    public sealed class TreeField
    {
        /// <summary>
        /// How far around a part a chunk gathers it, in metres: the density ramp's width, more than
        /// a voxel at every voxel size, so both samples of an edge the surface crosses see it.
        /// </summary>
        public const float GatherMargin = TerrainDensity.RampHalfWidth;

        // Cells kept before the cache is cleared; enough for a large loaded area.
        private const int MaxCachedCells = 16384;

        // Trees keep this far inside their cell, as a fraction of it, so neighbours don't grow into each other's trunks.
        private const float CellMargin = 0.2f;

        // How far from the root the ground is checked for flatness, in metres.
        private const float SlopeProbe = 1f;

        // Salt for the per-cell rolls, apart from the shapes' (TreeShape) and the rocks'.
        private const int CellSalt = 0x43454C4C;

        private readonly TreeGeneration settings;
        private readonly ITerrainGenerator generator;
        private readonly int seed;
        private readonly float maxGradient;
        private readonly Dictionary<Vector2Int, Tree> cells = new Dictionary<Vector2Int, Tree>();
        private readonly List<TreePart> scratch = new List<TreePart>();
        private readonly List<TreePart> gathered = new List<TreePart>();

        // Spots tried in a forced cell (StartArea) before giving up on it.
        private const int ForcedAttempts = 12;

        private readonly StartArea start;

        // GL974: a trunk keeps this far off a large boulder's widest outline, in metres.
        private const float FootprintClearance = 1f;

        // Ground trees keep off (large boulders, GL974); null for none.
        private readonly IGroundFootprints keepOff;

        // Cells given a tree to make up an area's count, each with the area its tree must root in; null until worked out.
        private Dictionary<Vector2Int, Rect> forced;

        // GL803: cells whose tree is made a given kind (and standing), whatever its own roll gave.
        private readonly Dictionary<Vector2Int, int> forcedKinds = new Dictionary<Vector2Int, int>();
        private readonly Dictionary<Vector2Int, float> forcedSizes = new Dictionary<Vector2Int, float>();

        public TreeField(TreeGeneration settings, int seed, ITerrainGenerator generator, StartArea start = null,
            IGroundFootprints keepOff = null)
        {
            this.settings = settings;
            this.start = start;
            this.keepOff = keepOff;
            this.seed = seed;
            this.generator = generator;
            maxGradient = Mathf.Tan(settings.MaxSlope * Mathf.Deg2Rad);
        }

        /// <summary>
        /// A tree field for the terrain's settings, or null when it has no trees. Trees keep off <paramref name="keepOff"/>
        /// (the large boulders, GL974) when given: the boulder stays and the tree is skipped.
        /// </summary>
        public static TreeField Create(TerrainSettings terrain, ITerrainGenerator generator, IGroundFootprints keepOff = null)
        {
            return generator != null && terrain.Trees.HasTrees
                ? new TreeField(terrain.Trees, terrain.Seed, generator, terrain.StartArea, keepOff)
                : null;
        }

        /// <summary>True when a trunk at (x, z) would stand on ground trees keep off (a large boulder, GL974).</summary>
        public bool IsKeptOff(Vector2 spot)
        {
            return keepOff != null && keepOff.Covers(spot, FootprintClearance);
        }

        public float CellSize => settings.CellSize;

        /// <summary>The tree growing in a cell, if any: its root and parts. The same every time.</summary>
        public bool TryGetTree(Vector2Int cell, out Vector3 root, out IReadOnlyList<TreePart> parts)
        {
            StockStartArea();
            Tree tree = TreeIn(cell);
            root = tree.Root;
            parts = tree.Parts;
            return tree.Parts != null;
        }

        /// <summary>
        /// Every tree part within <see cref="GatherMargin"/> of the box, in cell order, then part
        /// order. <paramref name="results"/> is cleared first.
        /// </summary>
        public void CollectParts(Bounds box, List<TreePart> results)
        {
            CollectParts(box, results, null);
        }

        /// <summary>
        /// The same parts, with each one's tree's bounds beside it in <paramref name="treeBounds"/> (cleared first; skipped
        /// when null): what a box inside this one tests to pick its own parts without asking the field again
        /// (<see cref="ColumnStamps"/>, GL774).
        /// </summary>
        public void CollectParts(Bounds box, List<TreePart> results, List<Bounds> treeBounds)
        {
            results.Clear();
            treeBounds?.Clear();
            StockStartArea();
            float size = CellSize;
            float reach = settings.MaxSpread + GatherMargin;
            int fromX = Mathf.FloorToInt((box.min.x - reach) / size);
            int fromZ = Mathf.FloorToInt((box.min.z - reach) / size);
            int toX = Mathf.FloorToInt((box.max.x + reach) / size);
            int toZ = Mathf.FloorToInt((box.max.z + reach) / size);
            for (int z = fromZ; z <= toZ; z++)
            {
                for (int x = fromX; x <= toX; x++)
                {
                    Tree tree = TreeIn(new Vector2Int(x, z));
                    if (tree.Parts == null || !tree.Bounds.Intersects(box))
                    {
                        continue;
                    }
                    foreach (TreePart part in tree.Parts)
                    {
                        if (part.Bounds(GatherMargin).Intersects(box))
                        {
                            results.Add(part);
                            treeBounds?.Add(tree.Bounds);
                        }
                    }
                }
            }
        }

        /// <summary>True when any tree reaches into the box (GL766: ground the cart can set the player down on).</summary>
        public bool AnyPartIn(Bounds box)
        {
            CollectParts(box, gathered);
            return gathered.Count > 0;
        }

        /// <summary>The height of the highest tree top over an area (x, z); null with no tree there (GL765).</summary>
        public float? TallestTop(Rect area)
        {
            var box = new Bounds(new Vector3(area.center.x, 0f, area.center.y), new Vector3(area.width, 100000f, area.height));
            CollectParts(box, gathered);
            float? tallest = null;
            foreach (TreePart part in gathered)
            {
                float top = part.Bounds(0f).max.y;
                tallest = tallest.HasValue ? Mathf.Max(tallest.Value, top) : top;
            }
            return tallest;
        }

        /// <summary>The tree parts reaching a chunk, as generation jobs read them (empty when none).</summary>
        public NativeArray<TreePart> CollectJobParts(Bounds box, Allocator allocator)
        {
            CollectParts(box, gathered);
            var parts = new NativeArray<TreePart>(gathered.Count, allocator, NativeArrayOptions.UninitializedMemory);
            for (int i = 0; i < gathered.Count; i++)
            {
                parts[i] = gathered[i];
            }
            return parts;
        }

        // The start area gets at least its minimum of trees (StartArea): the seed's trees rooted in it
        // count, and the area's other cells are given a tree, on the first flat spot found, until
        // there are enough. Worked out once, before any tree is handed out.
        private void StockStartArea()
        {
            if (forced != null)
            {
                return;
            }
            forced = new Dictionary<Vector2Int, Rect>();
            if (start != null && start.MinTrees > 0)
            {
                Stock(start.Area, start.MinTrees);
            }
        }

        /// <summary>
        /// GL745: makes sure an area has at least this many trees rooted in it, as <see cref="StartArea"/> does for a place
        /// known only once the map is planned (the bounded map's starting parcel). Call before the area's chunks generate.
        /// </summary>
        public void EnsureTrees(Rect area, int minTrees)
        {
            StockStartArea();
            Stock(area, minTrees);
        }

        /// <summary>The kind of the tree a cell grows (<see cref="TreeShape.KindOf"/>: 0 birch), as made here.</summary>
        public int KindIn(Vector2Int cell)
        {
            return forcedKinds.TryGetValue(cell, out int kind) ? kind : TreeShape.KindOf(seed, cell, settings);
        }

        /// <summary>
        /// GL885: true when at least this many trees could stand in an area, counting trees already rooted in it (of any kind:
        /// <see cref="EnsureKind"/> turns them) and empty cells with a flat spot for one. Changes nothing.
        /// </summary>
        public bool CanGrow(Rect area, int minTrees)
        {
            StockStartArea();
            int count = 0;
            ForCellsIn(area, cell =>
            {
                if (count >= minTrees)
                {
                    return;
                }
                Tree tree = TreeIn(cell);
                bool rooted = tree.Parts != null && area.Contains(new Vector2(tree.Root.x, tree.Root.z));
                if (rooted || GrowForced(cell, area).Parts != null)
                {
                    count++;
                }
            });
            return count >= minTrees;
        }

        /// <summary>Standing trees of a kind rooted in an area.</summary>
        public int CountKind(Rect area, int kind)
        {
            StockStartArea();
            int count = 0;
            ForCellsIn(area, cell =>
            {
                Tree tree = TreeIn(cell);
                if (tree.Parts != null && area.Contains(new Vector2(tree.Root.x, tree.Root.z)) && IsStanding(cell) && KindIn(cell) == kind)
                {
                    count++;
                }
            });
            return count;
        }

        /// <summary>
        /// GL803: makes sure an area has at least this many standing trees of a kind (the starting parcel's two birches): trees
        /// of other kinds rooted in it are made that kind first, then more are grown in its empty cells. Call before the area's
        /// chunks generate.
        /// </summary>
        /// <param name="size">Item 8: when above 0, the size those trees grow to against a full-grown one (the parcel's birches are small).</param>
        public void EnsureKind(Rect area, int kind, int minTrees, float size = -1f)
        {
            StockStartArea();
            int count = CountKind(area, kind);
            var others = new List<Vector2Int>();
            var empty = new List<Vector2Int>();
            var standing = new List<Vector2Int>();
            ForCellsIn(area, cell =>
            {
                Tree tree = TreeIn(cell);
                bool rooted = tree.Parts != null && area.Contains(new Vector2(tree.Root.x, tree.Root.z));
                if (!rooted)
                {
                    empty.Add(cell);
                }
                else if (!IsStanding(cell) || KindIn(cell) != kind)
                {
                    others.Add(cell);
                }
                else
                {
                    standing.Add(cell);
                }
            });
            if (size > 0f)
            {
                // The birches already there that the parcel counts on are made small too.
                for (int i = 0; i < standing.Count && i < minTrees; i++)
                {
                    forcedKinds[standing[i]] = kind;
                    forcedSizes[standing[i]] = size;
                    cells.Remove(standing[i]);
                }
            }
            foreach (Vector2Int cell in others)
            {
                if (count >= minTrees)
                {
                    return;
                }
                forcedKinds[cell] = kind;
                if (size > 0f)
                {
                    forcedSizes[cell] = size;
                }
                cells.Remove(cell);
                count++;
            }
            foreach (Vector2Int cell in empty)
            {
                if (count >= minTrees)
                {
                    return;
                }
                forced[cell] = area;
                forcedKinds[cell] = kind;
                if (size > 0f)
                {
                    forcedSizes[cell] = size;
                }
                cells.Remove(cell);
                if (TreeIn(cell).Parts != null)
                {
                    count++;
                }
                else
                {
                    forced.Remove(cell);
                    forcedKinds.Remove(cell);
                    forcedSizes.Remove(cell);
                    cells.Remove(cell);
                }
            }
        }

        private bool IsStanding(Vector2Int cell)
        {
            return forcedKinds.ContainsKey(cell) || !TreeForests.IsFallen(seed, cell, settings);
        }

        private void ForCellsIn(Rect area, System.Action<Vector2Int> visit)
        {
            float size = CellSize;
            for (int z = Mathf.FloorToInt(area.yMin / size); z <= Mathf.FloorToInt((area.yMax - 0.01f) / size); z++)
            {
                for (int x = Mathf.FloorToInt(area.xMin / size); x <= Mathf.FloorToInt((area.xMax - 0.01f) / size); x++)
                {
                    visit(new Vector2Int(x, z));
                }
            }
        }

        private void Stock(Rect area, int minTrees)
        {
            float size = CellSize;
            var empty = new List<Vector2Int>();
            int count = 0;
            for (int z = Mathf.FloorToInt(area.yMin / size); z <= Mathf.FloorToInt((area.yMax - 0.01f) / size); z++)
            {
                for (int x = Mathf.FloorToInt(area.xMin / size); x <= Mathf.FloorToInt((area.xMax - 0.01f) / size); x++)
                {
                    var cell = new Vector2Int(x, z);
                    Tree tree = TreeIn(cell);
                    if (tree.Parts != null && area.Contains(new Vector2(tree.Root.x, tree.Root.z)))
                    {
                        count++;
                    }
                    else
                    {
                        empty.Add(cell);
                    }
                }
            }
            foreach (Vector2Int cell in empty)
            {
                if (count >= minTrees)
                {
                    break;
                }
                forced[cell] = area;
                cells.Remove(cell);
                if (TreeIn(cell).Parts != null)
                {
                    count++;
                }
                else
                {
                    // No flat spot: the cell keeps whatever the seed gave it.
                    forced.Remove(cell);
                    cells.Remove(cell);
                }
            }
        }

        private Tree TreeIn(Vector2Int cell)
        {
            if (cells.TryGetValue(cell, out Tree tree))
            {
                return tree;
            }
            if (cells.Count >= MaxCachedCells)
            {
                cells.Clear();
            }
            tree = Grow(cell);
            cells.Add(cell, tree);
            return tree;
        }

        // The cell's tree, or none: a roll, a spot inside the cell, and flat ground there.
        private Tree Grow(Vector2Int cell)
        {
            if (forced != null && forced.TryGetValue(cell, out Rect area))
            {
                return GrowForced(cell, area);
            }
            if (!TryGetSpot(cell, out Vector2 spot))
            {
                return default;
            }
            if (!TryFindGround(spot.x, spot.y, out float ground) || !IsFlat(spot.x, ground, spot.y))
            {
                return default;
            }
            return Build(cell, new Vector3(spot.x, ground, spot.y));
        }

        /// <summary>
        /// Where in the cell a tree would stand (x, z), if the cell's roll gives it one; whether
        /// the ground there is flat enough is <see cref="IsFlatEnough"/>. The start area's extra
        /// trees aren't included. For drawing trees far off without building them (GL162).
        /// </summary>
        public bool TryGetSpot(Vector2Int cell, out Vector2 spot)
        {
            spot = default;
            // Forests have the full chance, open fields a small one (GL164).
            if (VoxelHash.Uniform(seed, cell.x, 0, cell.y, CellSalt) >= TreeForests.ChanceIn(seed, cell, settings))
            {
                return false;
            }
            float size = CellSize;
            spot = new Vector2(
                (cell.x + Mathf.Lerp(CellMargin, 1f - CellMargin, VoxelHash.Uniform(seed, cell.x, 0, cell.y, CellSalt + 1))) * size,
                (cell.y + Mathf.Lerp(CellMargin, 1f - CellMargin, VoxelHash.Uniform(seed, cell.x, 0, cell.y, CellSalt + 2))) * size);
            // Nothing grows in rivers and lakes or on their sand (GL307).
            if (generator is HeightfieldGenerator heightfield && heightfield.Water.TryCell(spot, out int wet))
            {
                WaterMap water = heightfield.Water;
                if (water.Kind[wet] != 0 || water.LakeDistance[wet] <= water.Banks.ShoreSand + 1f || water.RiverDistance[wet] <= 2)
                {
                    return false;
                }
            }
            // A large boulder keeps its ground (GL974).
            return !IsKeptOff(spot);
        }

        /// <summary>How far the probes round a root sit, in metres (x and z, both ways).</summary>
        public static float FlatnessProbe => SlopeProbe;

        /// <summary>
        /// True when the ground <see cref="FlatnessProbe"/> metres either way of a root, along x and z,
        /// is within the steepest allowed slope of the root's: the rule trees grow by.
        /// </summary>
        public bool IsFlatEnough(float ground, float east, float west, float north, float south)
        {
            float limit = maxGradient * SlopeProbe;
            return Mathf.Abs(east - ground) <= limit && Mathf.Abs(west - ground) <= limit
                   && Mathf.Abs(north - ground) <= limit && Mathf.Abs(south - ground) <= limit;
        }

        public int Seed => seed;

        public TreeGeneration Settings => settings;

        // A tree the start area needs: hashed spots in the part of the cell inside the area, the
        // first on flat ground; none when the cell has no flat spot.
        private Tree GrowForced(Vector2Int cell, Rect area)
        {
            float size = CellSize;
            float fromX = Mathf.Max(cell.x * size, area.xMin) + 1f;
            float toX = Mathf.Min((cell.x + 1) * size, area.xMax) - 1f;
            float fromZ = Mathf.Max(cell.y * size, area.yMin) + 1f;
            float toZ = Mathf.Min((cell.y + 1) * size, area.yMax) - 1f;
            if (fromX > toX || fromZ > toZ)
            {
                return default;
            }
            for (int attempt = 0; attempt < ForcedAttempts; attempt++)
            {
                float x = Mathf.Lerp(fromX, toX, VoxelHash.Uniform(seed, cell.x, attempt, cell.y, CellSalt + 3));
                float z = Mathf.Lerp(fromZ, toZ, VoxelHash.Uniform(seed, cell.x, attempt, cell.y, CellSalt + 4));
                if (!IsKeptOff(new Vector2(x, z)) && TryFindGround(x, z, out float ground) && IsFlat(x, ground, z))
                {
                    return Build(cell, new Vector3(x, ground, z));
                }
            }
            return default;
        }

        private Tree Build(Vector2Int cell, Vector3 root)
        {
            scratch.Clear();
            if (forcedKinds.TryGetValue(cell, out int kind))
            {
                TreeShape.Build(seed, cell, root, settings, scratch, kind, forcedSizes.TryGetValue(cell, out float forcedSize) ? forcedSize : -1f);
            }
            else if (TreeForests.IsFallen(seed, cell, settings))
            {
                fallenGround = fallenGround ?? GroundAt;
                TreeShape.BuildFallen(seed, cell, root, settings, fallenGround, scratch);
            }
            else
            {
                TreeShape.Build(seed, cell, root, settings, scratch);
            }
            Bounds bounds = scratch[0].Bounds(GatherMargin);
            foreach (TreePart part in scratch)
            {
                bounds.Encapsulate(part.Bounds(GatherMargin));
            }
            return new Tree { Root = root, Parts = scratch.ToArray(), Bounds = bounds };
        }

        private System.Func<float, float, float> fallenGround;

        // The ground under a fallen trunk; the generator's height where it finds the surface, else the last guess.
        private float GroundAt(float x, float z)
        {
            return TryFindGround(x, z, out float ground) ? ground : 0f;
        }

        // The surface height over (x, z): exact in one step for a heightfield (its depth is height
        // minus y), and a few more for a 3D terrain. False where no surface is found near.
        private bool TryFindGround(float x, float z, out float ground)
        {
            ground = 0f;
            for (int step = 0; step < 4; step++)
            {
                float depth = generator.Depth(new Vector3(x, ground, z));
                if (Mathf.Abs(depth) < 0.01f)
                {
                    return true;
                }
                ground += depth;
            }
            return Mathf.Abs(generator.Depth(new Vector3(x, ground, z))) < 0.05f;
        }

        // The ground rises or falls no more than the steepest allowed slope around the root.
        private bool IsFlat(float x, float ground, float z)
        {
            float limit = maxGradient * SlopeProbe;
            return Mathf.Abs(generator.Depth(new Vector3(x + SlopeProbe, ground, z))) <= limit
                   && Mathf.Abs(generator.Depth(new Vector3(x - SlopeProbe, ground, z))) <= limit
                   && Mathf.Abs(generator.Depth(new Vector3(x, ground, z + SlopeProbe))) <= limit
                   && Mathf.Abs(generator.Depth(new Vector3(x, ground, z - SlopeProbe))) <= limit;
        }

        // One cell's tree; Parts is null when the cell has none.
        private struct Tree
        {
            public Vector3 Root;
            public TreePart[] Parts;
            public Bounds Bounds;
        }
    }
}
