using Unity.Collections;
using Unity.Mathematics;

namespace Clube.Core
{
    /// <summary>
    /// Bands of rock by height (GL737), as plain values the fill jobs read: the canyons' layered limestone, sandstone,
    /// granite and stone. The bands repeat every <see cref="Period"/> metres up and down, and wander up and down a few
    /// metres across the land, so a wall shows level-ish lines that dip and rise. Only rock within <see cref="Depth"/>
    /// of the surface is banded: what a wall shows, while deeper ground keeps the base material its ores grow in.
    /// </summary>
    public struct RockStrata
    {
        /// <summary>At most this many bands (a <see cref="FixedList64Bytes{T}"/> of floats holds 15).</summary>
        public const int MaxBands = 15;

        /// <summary>Each band's material id, bottom first.</summary>
        public FixedList32Bytes<byte> Materials;

        /// <summary>Each band's top, in metres over the bottom of the repeat.</summary>
        public FixedList64Bytes<float> Tops;

        /// <summary>Each band's nodule material (GL906: flint in limestone), the band's own where it has none.</summary>
        public FixedList32Bytes<byte> Nodules;

        /// <summary>Each band's share of <see cref="NoduleCell"/> cells holding a nodule; 0 for none.</summary>
        public FixedList64Bytes<float> NoduleShares;

        /// <summary>Metres across the cells nodules are laid in: at most one, wholly inside, per cell.</summary>
        public const float NoduleCell = 1.5f;

        /// <summary>Least and most metres a nodule's radius is; it is flattened along the bedding by <see cref="NoduleFlattening"/>.</summary>
        public const float NoduleMinRadius = 0.3f, NoduleMaxRadius = 0.6f, NoduleFlattening = 1.6f;

        /// <summary>Metres of all the bands together: they repeat at this spacing.</summary>
        public float Period;

        /// <summary>Metres under the surface the bands reach; deeper rock is the base material.</summary>
        public float Depth;

        /// <summary>Metres the bands rise and fall either way across the land.</summary>
        public float Wander;

        public uint Seed;

        private const float WanderSize = 260f;

        /// <summary>No bands: rock stays the base material.</summary>
        public static RockStrata None => default;

        public bool IsCreated => Materials.Length > 0 && Period > 0f && Depth > 0f;

        /// <summary>Adds a band on top of those already there; thinner than 0.25 m or past <see cref="MaxBands"/> is skipped.</summary>
        public void Add(byte material, float thickness)
        {
            Add(material, thickness, material, 0f);
        }

        /// <summary>Adds a band holding small clusters of another rock (GL906): <paramref name="share"/> of its cells hold one.</summary>
        public void Add(byte material, float thickness, byte nodules, float share)
        {
            if (thickness < 0.25f || Materials.Length >= MaxBands)
            {
                return;
            }
            Period += thickness;
            Materials.Add(material);
            Tops.Add(Period);
            Nodules.Add(nodules);
            NoduleShares.Add(math.saturate(share));
        }

        /// <summary>
        /// The rock at a world position whose column is lifted by <paramref name="shift"/> (<see cref="ShiftAt"/>): the band's
        /// material, or its nodule material inside one of its clusters (GL906).
        /// </summary>
        public byte RockAt(float3 position, float shift)
        {
            int band = BandIndexAt(position.y + shift);
            float share = band < NoduleShares.Length ? NoduleShares[band] : 0f;
            if (share > 0f && InNodule(position, share))
            {
                return Nodules[band];
            }
            return Materials[band];
        }

        /// <summary>
        /// True inside a nodule: the world is cut into <see cref="NoduleCell"/> cells, <paramref name="share"/> of which hold one
        /// flattened ball of random size, placed so it lies wholly inside its cell (so no neighbour need be looked at).
        /// </summary>
        public bool InNodule(float3 position, float share)
        {
            float3 cellCorner = math.floor(position / NoduleCell);
            int3 cell = (int3)cellCorner;
            int seed = (int)Seed;
            if (VoxelHash.Uniform(seed, cell.x, cell.y, cell.z, NoduleSalt) >= share)
            {
                return false;
            }
            float radius = math.lerp(NoduleMinRadius, NoduleMaxRadius, VoxelHash.Uniform(seed, cell.x, cell.y, cell.z, NoduleSalt + 1));
            float3 room = NoduleCell - 2f * radius;
            float3 centre = cellCorner * NoduleCell + radius + room * new float3(
                VoxelHash.Uniform(seed, cell.x, cell.y, cell.z, NoduleSalt + 2),
                VoxelHash.Uniform(seed, cell.x, cell.y, cell.z, NoduleSalt + 3),
                VoxelHash.Uniform(seed, cell.x, cell.y, cell.z, NoduleSalt + 4));
            float3 offset = position - centre;
            offset.y *= NoduleFlattening;
            return math.lengthsq(offset) < radius * radius;
        }

        private const int NoduleSalt = 0x4E4F4455;

        /// <summary>The band's material at a world position (x, height, z).</summary>
        public byte MaterialAt(float x, float y, float z)
        {
            return BandAt(y + ShiftAt(x, z));
        }

        /// <summary>Metres the bands are lifted in the column at (x, z); worked out once per column.</summary>
        public float ShiftAt(float x, float z)
        {
            return Wander * GradientNoise.Fractal(Seed, x / WanderSize, z / WanderSize, 2) * 1.4f;
        }

        /// <summary>The band's material at a height already lifted by <see cref="ShiftAt"/>.</summary>
        public byte BandAt(float shiftedHeight)
        {
            return Materials[BandIndexAt(shiftedHeight)];
        }

        /// <summary>Which band (bottom first) lies at a height already lifted by <see cref="ShiftAt"/>.</summary>
        public int BandIndexAt(float shiftedHeight)
        {
            float within = shiftedHeight - math.floor(shiftedHeight / Period) * Period;
            for (int i = 0; i < Materials.Length - 1; i++)
            {
                if (within < Tops[i])
                {
                    return i;
                }
            }
            return Materials.Length - 1;
        }
    }
}
