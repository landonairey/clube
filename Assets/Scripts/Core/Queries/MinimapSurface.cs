using System.Collections;
using UnityEngine;

namespace Clube.Core
{
    /// <summary>
    /// What the minimap marks on a patch of ground (GL980): drawn as an outline in its own ink. Unexplored is ground with
    /// no loaded chunk, shown as bare paper.
    /// </summary>
    public enum MapFeature : byte
    {
        None = 0,
        Tree = 1,
        Bush = 2,
        Boulder = 3,
        Ore = 4,
        Building = 5,
        Unexplored = 6,
    }

    /// <summary>
    /// The minimap's base layer read from the world as it is now (GL980): for each column of a square grid round a
    /// point, the ground's height, its top material's colour, the water standing on it, and what stands there (trees,
    /// exposed ore, rock raised over the generated ground as boulders, built blocks). Read from the loaded voxels, edits
    /// included, a row at a time (<see cref="Read"/>, for <see cref="SlicedWork"/>), so a redraw spreads over frames.
    /// Positions are in the world's own frame (the <c>WorldView</c>'s local x, z). Main thread only.
    /// </summary>
    public sealed class MinimapSurface
    {
        /// <summary>Metres over the generated ground a column is searched down from, so treetops are found.</summary>
        public const float Headroom = 26f;

        /// <summary>Rock this far over the generated ground counts as a boulder.</summary>
        public const float BoulderRise = 0.75f;

        /// <summary>Metres of water that fill the water channel of <see cref="Ground"/> (255).</summary>
        public const float FullWater = 4f;

        private const int MaxWaterSamples = 48;

        private readonly Color32[] materialColours = new Color32[MaterialRegistry.MaxMaterials];
        private readonly bool[] materialColourKnown = new bool[MaterialRegistry.MaxMaterials];

        public MinimapSurface(int side, float cellSize)
        {
            Side = Mathf.Max(1, side);
            CellSize = Mathf.Max(0.05f, cellSize);
            Heights = new float[Side * Side];
            Ground = new Color32[Side * Side];
            Features = new MapFeature[Side * Side];
        }

        /// <summary>Columns a side.</summary>
        public int Side { get; }

        /// <summary>Metres a column covers a side.</summary>
        public float CellSize { get; }

        /// <summary>The (x, z) of the grid's south-west corner, as last read.</summary>
        public Vector2 Origin { get; private set; }

        /// <summary>The ground's height (y) per column, rows from the south; trees and water not counted.</summary>
        public float[] Heights { get; }

        /// <summary>The ground's colour per column (rgb, gamma) and the water standing on it (a, 255 at <see cref="FullWater"/>).</summary>
        public Color32[] Ground { get; }

        /// <summary>What stands on each column.</summary>
        public MapFeature[] Features { get; }

        /// <summary>The colour ground of no known material is drawn in.</summary>
        public static readonly Color32 PlainGround = new Color32(150, 160, 110, 0);

        /// <summary>The middle (x, z) of a column.</summary>
        public Vector2 CellCentre(int x, int z)
        {
            return Origin + new Vector2((x + 0.5f) * CellSize, (z + 0.5f) * CellSize);
        }

        /// <summary>
        /// Reads the grid with its south-west corner at <paramref name="origin"/>, one row per step. Columns are
        /// searched down from <see cref="Headroom"/> over <paramref name="generated"/>'s ground (or over the column
        /// before when there's no heightfield); a column with no loaded sample is <see cref="MapFeature.Unexplored"/>
        /// at the generated height.
        /// </summary>
        public IEnumerator Read(World world, MaterialRegistry materials, HeightfieldGenerator generated, Vector2 origin,
            float iso, int heightInChunks)
        {
            Origin = origin;
            var reader = new WorldSampleReader(world);
            WorldGrid grid = world.Grid;
            int topSample = Mathf.Max(0, heightInChunks * grid.ChunkSize.y - 1);
            float worldTop = grid.SampleToWorld(new Vector3Int(0, topSample, 0)).y;
            float last = worldTop - Headroom;
            for (int z = 0; z < Side; z++)
            {
                reader.Forget();
                for (int x = 0; x < Side; x++)
                {
                    Vector2 at = CellCentre(x, z);
                    float natural = generated != null ? generated.Height(at.x, at.y) : last;
                    int index = z * Side + x;
                    ReadColumn(reader, grid, materials, at, natural, generated != null, iso, topSample, index);
                    last = Heights[index];
                }
                yield return null;
            }
        }

        private void ReadColumn(WorldSampleReader reader, WorldGrid grid, MaterialRegistry materials, Vector2 at, float natural,
            bool knowsNatural, float iso, int topSample, int index)
        {
            // Nudged off the half-way point, so rounding never skips or repeats a sample when cells and voxels line up.
            Vector3Int column = grid.WorldToNearestSample(new Vector3(at.x - 0.001f, natural + Headroom, at.y - 0.001f));
            int start = Mathf.Clamp(column.y, 0, topSample);
            bool anyLoaded = false;
            bool plantAbove = false;
            int y = start;
            // Down a metre-ish at a time to the first solid sample, then back up to the top of it; plants are noted and
            // passed through, so the ground under a crown is found.
            int step = Mathf.Max(1, Mathf.RoundToInt(1f / grid.VoxelSize));
            while (y >= 0)
            {
                if (reader.TryRead(new Vector3Int(column.x, y, column.z), out float density, out byte material))
                {
                    anyLoaded = true;
                    if (density >= iso)
                    {
                        bool plant = IsPlant(materials, material);
                        int top = y;
                        while (top + 1 <= start && reader.TryRead(new Vector3Int(column.x, top + 1, column.z), out float d, out byte m)
                            && d >= iso && IsPlant(materials, m) == plant)
                        {
                            top++;
                        }
                        if (plant)
                        {
                            plantAbove = true;
                            // Below the plant, carry on from the sample under the part found.
                            y = SkipPlant(reader, column, y, iso, materials);
                            continue;
                        }
                        Finish(reader, grid, materials, column, top, iso, natural, knowsNatural, plantAbove, index);
                        return;
                    }
                }
                y -= step;
            }
            Heights[index] = natural;
            Ground[index] = PlainGround;
            Features[index] = anyLoaded ? (plantAbove ? MapFeature.Tree : MapFeature.None) : MapFeature.Unexplored;
        }

        // The first sample under a run of solid plant samples going down from y.
        private static int SkipPlant(WorldSampleReader reader, Vector3Int column, int y, float iso, MaterialRegistry materials)
        {
            while (y >= 0 && reader.TryRead(new Vector3Int(column.x, y, column.z), out float density, out byte material)
                && density >= iso && IsPlant(materials, material))
            {
                y--;
            }
            return y;
        }

        private void Finish(WorldSampleReader reader, WorldGrid grid, MaterialRegistry materials, Vector3Int column, int top,
            float iso, float natural, bool knowsNatural, bool plantAbove, int index)
        {
            var solid = new Vector3Int(column.x, top, column.z);
            reader.TryRead(solid, out float below, out byte material);
            float above = 0f;
            if (reader.TryRead(solid + Vector3Int.up, out float upper, out _))
            {
                above = upper;
            }
            float fraction = Mathf.Approximately(below, above) ? 0f : Mathf.Clamp01((below - iso) / (below - above));
            float height = grid.SampleToWorld(solid).y + fraction * grid.VoxelSize;
            Heights[index] = height;

            float water = 0f;
            World world = reader.World;
            for (int k = 1; k <= MaxWaterSamples; k++)
            {
                float amount = world.GetWater(solid + Vector3Int.up * k);
                if (amount <= 0f)
                {
                    break;
                }
                water += amount * grid.VoxelSize;
            }
            Color32 colour = ColourOf(materials, material);
            colour.a = (byte)Mathf.Clamp(Mathf.RoundToInt(water / FullWater * 255f), 0, 255);
            Ground[index] = colour;

            VoxelMaterial kind = materials != null ? materials.Get(material) : null;
            MapFeature feature = plantAbove ? MapFeature.Tree : MapFeature.None;
            if (kind != null && !plantAbove)
            {
                if (kind.BuildsSquare)
                {
                    feature = MapFeature.Building;
                }
                else if (kind.Category == VoxelMaterialCategory.Ore)
                {
                    feature = MapFeature.Ore;
                }
                else if (knowsNatural && kind.Kind == MaterialKind.Rock && height - natural > BoulderRise)
                {
                    feature = MapFeature.Boulder;
                }
            }
            Features[index] = water > 0.05f && feature != MapFeature.Building ? MapFeature.None : feature;
        }

        private static bool IsPlant(MaterialRegistry materials, byte id)
        {
            return materials != null && materials.Get(id) is VoxelMaterial material && material.Category == VoxelMaterialCategory.Plant;
        }

        private Color32 ColourOf(MaterialRegistry materials, byte id)
        {
            if (id >= materialColours.Length || materials == null)
            {
                return PlainGround;
            }
            if (!materialColourKnown[id])
            {
                VoxelMaterial material = materials.Get(id);
                materialColours[id] = material != null ? (Color32)material.MeanColor.gamma : PlainGround;
                materialColourKnown[id] = true;
            }
            return materialColours[id];
        }
    }
}
