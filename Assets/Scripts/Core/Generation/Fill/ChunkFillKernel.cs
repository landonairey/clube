using Unity.Collections;
using Unity.Mathematics;

namespace Clube.Core
{
    /// <summary>
    /// Everything generation does once each sample's depth below the surface is known (K35):
    /// the density (<see cref="TerrainDensity"/>), the material layer (M10, bare rock on steep
    /// columns, GL21), the ore rolls (3D), the surface rocks (GL22), the trees (GL30), and the chunk's
    /// <see cref="ChunkFillSummary"/>. Every generation path ends here
    /// (<see cref="HeightfieldFillJob"/>, <see cref="VolumeFillJob{TVolume}"/> and
    /// <see cref="DepthFillJob"/>), so they can't disagree. Burst-compatible static code.
    /// </summary>
    public static class ChunkFillKernel
    {
        /// <param name="depths">Each sample's depth below the surface, in metres; read only.</param>
        /// <param name="steepColumns">One per column (x fastest, then z): non-zero where the surface is steep
        /// enough to be bare rock (GL21). Empty when the generator has no columns; nothing is steep then.</param>
        /// <param name="trees">Tree parts reaching the chunk (<see cref="TreeField"/>); empty for none.</param>
        public static void Run(
            NativeArray<float> depths, NativeArray<byte> steepColumns, in ChunkSampleGrid grid, in ChunkFillSettings settings,
            NativeArray<OreNodeData> ores, NativeArray<TreePart> trees, ref ChunkFillOutput output)
        {
            if (settings.Format == DensityFormat.Byte)
            {
                WriteDensityBytes(depths, output.DensityBytes, out byte low, out byte high);
                output.Summary[0] = new ChunkFillSummary { UniformDensity = low == high, Density = ByteVoxelStorage.ToDensity(low) };
            }
            else
            {
                WriteDensities(depths, output.Densities, out float low, out float high);
                output.Summary[0] = new ChunkFillSummary { UniformDensity = low == high, Density = low };
            }

            WriteLayers(depths, steepColumns, grid, settings.Layers, output.Materials);
            if (settings.Biomes.IsCreated)
            {
                StampBiomes(depths, grid, settings, output.Materials);
            }
            if (settings.Layers.ClayChance > 0f || settings.Layers.StartClayRadius > 0f)
            {
                StampClay(depths, steepColumns, grid, settings.Seed, settings.Layers, output.Materials);
            }
            if (settings.Water.IsCreated)
            {
                StampWaterBanks(depths, grid, settings, output.Materials);
            }
            if (ores.Length > 0)
            {
                StampOres(depths, grid, settings.Seed, ores, output.Materials);
            }
            if (settings.Layers.BuriedStoneChance > 0f)
            {
                StampBuriedStones(depths, grid, settings.Seed, settings.Layers, output.Materials);
            }
            if (settings.Layers.RockChance > 0f && StampRocks(depths, steepColumns, grid, settings, ref output))
            {
                ChunkFillSummary withRocks = output.Summary[0];
                withRocks.UniformDensity = false;
                output.Summary[0] = withRocks;
            }
            if (trees.Length > 0 && TreeStamp.Run(trees, grid, settings.Format, ref output))
            {
                ChunkFillSummary withTrees = output.Summary[0];
                withTrees.UniformDensity = false;
                output.Summary[0] = withTrees;
            }

            ChunkFillSummary summary = output.Summary[0];
            summary.UniformMaterial = IsUniform(output.Materials, out summary.Material);
            output.Summary[0] = summary;
        }

        /// <summary>
        /// The summary of a chunk that lies wholly above the surface: all air, all the top
        /// layer's material, no ore (ore never replaces samples above the surface). Written
        /// without touching the arrays.
        /// </summary>
        public static ChunkFillSummary AllAir(in LayerTable layers)
        {
            return new ChunkFillSummary
            {
                UniformDensity = true,
                Density = 0f,
                UniformMaterial = true,
                Material = layers.MaterialAt(-1f),
            };
        }

        private static void WriteDensities(NativeArray<float> depths, NativeArray<float> densities, out float low, out float high)
        {
            low = float.MaxValue;
            high = float.MinValue;
            for (int i = 0; i < depths.Length; i++)
            {
                float density = TerrainDensity.FromDepth(depths[i]);
                densities[i] = density;
                low = math.min(low, density);
                high = math.max(high, density);
            }
        }

        private static void WriteDensityBytes(NativeArray<float> depths, NativeArray<byte> densities, out byte low, out byte high)
        {
            int lowest = 255;
            int highest = 0;
            for (int i = 0; i < depths.Length; i++)
            {
                byte density = ByteVoxelStorage.Quantize(TerrainDensity.FromDepth(depths[i]));
                densities[i] = density;
                lowest = math.min(lowest, density);
                highest = math.max(highest, density);
            }
            low = (byte)lowest;
            high = (byte)highest;
        }

        private static void WriteLayers(
            NativeArray<float> depths, NativeArray<byte> steepColumns, in ChunkSampleGrid grid, in LayerTable layers, NativeArray<byte> materials)
        {
            if (steepColumns.Length == 0)
            {
                for (int i = 0; i < depths.Length; i++)
                {
                    materials[i] = layers.MaterialAt(depths[i]);
                }
                return;
            }

            int3 count = grid.SampleCount;
            for (int z = 0; z < count.z; z++)
            {
                for (int y = 0; y < count.y; y++)
                {
                    for (int x = 0; x < count.x; x++)
                    {
                        int i = grid.Index(x, y, z);
                        materials[i] = layers.MaterialAt(depths[i], steepColumns[x + count.x * z] != 0);
                    }
                }
            }
        }

        // Small rocks on the top layer (GL22): a column starts a cluster by a hash of its global
        // position and the seed, and a cluster covers 1-3 columns (itself, then +x, then +z).
        // In each covered column the first sample above the surface (depth in [-voxel, 0))
        // becomes solid rock, a small bump in the mesh. Everything depends only on global
        // positions, so chunks sharing a border agree. Returns true when it placed any.
        private static bool StampRocks(
            NativeArray<float> depths, NativeArray<byte> steepColumns, in ChunkSampleGrid grid, in ChunkFillSettings settings, ref ChunkFillOutput output)
        {
            LayerTable layers = settings.Layers;
            bool bytes = settings.Format == DensityFormat.Byte;
            bool any = false;
            int3 count = grid.SampleCount;
            for (int z = 0; z < count.z; z++)
            {
                for (int x = 0; x < count.x; x++)
                {
                    if (steepColumns.Length > 0 && steepColumns[x + count.x * z] != 0)
                    {
                        continue;
                    }
                    int2 column = grid.FirstSample.xz + new int2(x, z);
                    int rise = RockRise(settings.Seed, column, layers.RockChance);
                    if (rise <= 0)
                    {
                        continue;
                    }
                    byte rock = rise == 1 && IsRiverRock(settings, grid.Position(x, 0, z).xz, column) ? layers.RiverRock : layers.Rock;
                    for (int y = 0; y < count.y; y++)
                    {
                        int i = grid.Index(x, y, z);
                        float depth = depths[i];
                        if (depth >= 0f || depth < -grid.VoxelSize * rise)
                        {
                            continue;
                        }
                        if (bytes)
                        {
                            output.DensityBytes[i] = 255;
                        }
                        else
                        {
                            output.Densities[i] = 1f;
                        }
                        output.Materials[i] = rock;
                        any = true;
                    }
                }
            }
            return any;
        }

        /// <summary>
        /// True when a small rock's column lies in a river and its stone is the river rock (GL906: about 5% flint). The roll is
        /// the stone's, by the column its cluster starts at, so a stone of 2-3 columns is all one material.
        /// </summary>
        public static bool IsRiverRock(in ChunkFillSettings settings, float2 position, int2 column)
        {
            float share = settings.Layers.RiverRockShare;
            if (share <= 0f || !settings.Water.IsCreated || !settings.Water.TryCell(position, out int cell)
                || settings.Water.Kind[cell] != (byte)WaterKind.River)
            {
                return false;
            }
            return TryRockClusterStart(settings.Seed, column, settings.Layers.RockChance, out int2 start) && RollsRiverRock(settings.Seed, start, share);
        }

        /// <summary>Whether the small rock starting at a column is the river rock, by its own roll (GL906), wherever it lies.</summary>
        public static bool RollsRiverRock(int seed, int2 clusterStart, float share)
        {
            return VoxelHash.Uniform(seed, clusterStart.x, 0, clusterStart.y, RockSalt + 3) < share;
        }

        /// <summary>
        /// The column the small rock cluster covering a column starts at (itself, or the one at -x or -z; GL22); false when no
        /// small rock covers it (none, or only a boulder's edge).
        /// </summary>
        public static bool TryRockClusterStart(int seed, int2 column, float chance, out int2 start)
        {
            start = column;
            if (ClusterSize(seed, column, chance) >= 1)
            {
                return true;
            }
            start = column - new int2(1, 0);
            if (ClusterSize(seed, start, chance) >= 2)
            {
                return true;
            }
            start = column - new int2(0, 1);
            return ClusterSize(seed, start, chance) >= 3;
        }

        // Surface clay deposits (GL34): only the material changes, so a deposit is flush with
        // the ground around it. Every solid sample of a column shallower than the deposit's depth
        // there becomes clay; steep (bare rock) columns are left alone. Depends only on global
        // positions, so chunks sharing a border agree.
        private static void StampClay(
            NativeArray<float> depths, NativeArray<byte> steepColumns, in ChunkSampleGrid grid, int seed, in LayerTable layers,
            NativeArray<byte> materials)
        {
            int3 count = grid.SampleCount;
            for (int z = 0; z < count.z; z++)
            {
                for (int x = 0; x < count.x; x++)
                {
                    if (steepColumns.Length > 0 && steepColumns[x + count.x * z] != 0)
                    {
                        continue;
                    }
                    float deposit = ClayDepthAt(seed, grid.Position(x, 0, z).xz, layers);
                    if (deposit <= 0f)
                    {
                        continue;
                    }
                    for (int y = 0; y < count.y; y++)
                    {
                        int i = grid.Index(x, y, z);
                        if (depths[i] >= 0f && depths[i] < deposit)
                        {
                            materials[i] = layers.Clay;
                        }
                    }
                }
            }
        }

        // A bounded map's biomes (GL591): each column's top and band layers become its biome's (sand in a desert, bare
        // earth on the steppe). Only those two layers change, by the column's global position and ground height, so
        // borders agree; bare rock, clay, the water's banks and ore are laid as everywhere else. In a layered biome (GL737)
        // the base rock near the surface (a canyon's walls) takes the strata's band at its height instead.
        private static void StampBiomes(NativeArray<float> depths, in ChunkSampleGrid grid, in ChunkFillSettings settings, NativeArray<byte> materials)
        {
            int3 count = grid.SampleCount;
            float lod = settings.LodScale > 0f ? settings.LodScale : 1f;
            byte top = settings.Layers.Top, band = settings.Layers.Band, rock = settings.Layers.Base;
            BiomeField biomes = settings.Biomes;
            RockStrata strata = biomes.Strata;
            for (int z = 0; z < count.z; z++)
            {
                for (int x = 0; x < count.x; x++)
                {
                    float3 foot = grid.Position(x, 0, z);
                    float ground = foot.y + depths[grid.Index(x, 0, z)] * lod;
                    BiomeRow row = biomes.Rows[biomes.IndexAt(foot.x, foot.z, ground)];
                    bool layered = row.Layered != 0 && strata.IsCreated;
                    if (row.Top == top && row.Band == band && !layered)
                    {
                        continue;
                    }
                    float shift = layered ? strata.ShiftAt(foot.x, foot.z) : 0f;
                    for (int y = 0; y < count.y; y++)
                    {
                        int i = grid.Index(x, y, z);
                        byte material = materials[i];
                        if (layered && material == rock && depths[i] * lod < strata.Depth)
                        {
                            materials[i] = strata.RockAt(grid.Position(x, y, z), shift);
                            continue;
                        }
                        // Top first: where the layers use one material for both, the biome's top wins near the surface.
                        if (material == top && depths[i] < settings.Layers.TopDepth)
                        {
                            materials[i] = row.Top;
                        }
                        else if (material == band || material == top)
                        {
                            materials[i] = row.Band;
                        }
                    }
                }
            }
        }

        // Sand and clay by rivers and lakes (GL307): sand on the beds and lake shores, clay in patches
        // along river banks and on deeper lake floors (WaterMap.MaterialAt), on top of the layers and
        // clay deposits, under ore. Only the material changes, by global position, so borders agree.
        private static void StampWaterBanks(NativeArray<float> depths, in ChunkSampleGrid grid, in ChunkFillSettings settings, NativeArray<byte> materials)
        {
            int3 count = grid.SampleCount;
            float lod = settings.LodScale > 0f ? settings.LodScale : 1f;
            for (int z = 0; z < count.z; z++)
            {
                for (int x = 0; x < count.x; x++)
                {
                    float2 column = grid.Position(x, 0, z).xz;
                    if (!settings.Water.TryCell(column, out int cell) || (settings.Water.Kind[cell] == 0
                        && settings.Water.LakeDistance[cell] > settings.Water.Banks.ShoreSand + WaterMap.ShoreJitter
                        && settings.Water.RiverDistance[cell] > settings.Water.Banks.BankClay))
                    {
                        continue;
                    }
                    for (int y = 0; y < count.y; y++)
                    {
                        int i = grid.Index(x, y, z);
                        byte material = settings.Water.MaterialAt(column, depths[i] * lod, settings.Seed);
                        if (material != WaterMap.Keep)
                        {
                            materials[i] = material;
                        }
                    }
                }
            }
        }

        private const int ClaySalt = 0x434C4159;

        /// <summary>
        /// How far down clay reaches at a column (GL34), in metres; 0 outside every deposit. A
        /// cell holds a deposit by a hash of the seed and the cell: an ellipse at a hashed point,
        /// deepest at its middle and thinning to nothing at its edge, like a lens.
        /// </summary>
        /// <param name="position">The column's x and z relative to the world origin.</param>
        public static float ClayDepthAt(int seed, float2 position, in LayerTable layers)
        {
            // The start area's deposit, when one was added (StartArea): round, full depth in its middle.
            float deepest = 0f;
            if (layers.StartClayRadius > 0f)
            {
                float2 fromStart = (position - layers.StartClayCentre) / layers.StartClayRadius;
                float startReach = math.dot(fromStart, fromStart);
                if (startReach < 1f)
                {
                    deepest = layers.ClayDepth * math.sqrt(1f - startReach);
                }
            }
            if (layers.ClayChance <= 0f)
            {
                return deepest;
            }
            float size = layers.ClayCellSize;
            int2 home = (int2)math.floor(position / size);
            for (int dz = -1; dz <= 1; dz++)
            {
                for (int dx = -1; dx <= 1; dx++)
                {
                    int2 cell = home + new int2(dx, dz);
                    if (VoxelHash.Uniform(seed, cell.x, 1, cell.y, ClaySalt) >= layers.ClayChance)
                    {
                        continue;
                    }
                    float2 centre = (cell + new float2(
                        VoxelHash.Uniform(seed, cell.x, 1, cell.y, ClaySalt + 1),
                        VoxelHash.Uniform(seed, cell.x, 1, cell.y, ClaySalt + 2))) * size;
                    float2 radius = layers.ClayRadius * (0.5f + 0.5f * new float2(
                        VoxelHash.Uniform(seed, cell.x, 1, cell.y, ClaySalt + 3),
                        VoxelHash.Uniform(seed, cell.x, 1, cell.y, ClaySalt + 4)));
                    float2 offset = (position - centre) / radius;
                    float reach = math.dot(offset, offset);
                    if (reach < 1f)
                    {
                        deepest = math.max(deepest, layers.ClayDepth * math.sqrt(1f - reach));
                    }
                }
            }
            return deepest;
        }

        // Loose stones in the dirt (GL149): a sample of the band starts one by a hash of its global position,
        // and a start also takes the sample at +x and the one at +y half the time each, so a stone is 1-3
        // samples. Only band (dirt) samples turn to stone; only the material changes, so the ground stays
        // flush. Depends only on global positions, so chunks sharing a border agree.
        private static void StampBuriedStones(NativeArray<float> depths, in ChunkSampleGrid grid, int seed, in LayerTable layers, NativeArray<byte> materials)
        {
            int3 count = grid.SampleCount;
            for (int z = 0; z < count.z; z++)
            {
                for (int y = 0; y < count.y; y++)
                {
                    for (int x = 0; x < count.x; x++)
                    {
                        int i = grid.Index(x, y, z);
                        if (depths[i] <= 0f || materials[i] != layers.Band)
                        {
                            continue;
                        }
                        if (IsBuriedStone(seed, grid.FirstSample + new int3(x, y, z), layers.BuriedStoneChance))
                        {
                            materials[i] = layers.Rock;
                        }
                    }
                }
            }
        }

        private const int BuriedSalt = 0x42555259;

        /// <summary>True when a global sample is part of a buried stone (GL149), if it lies in the dirt band.</summary>
        public static bool IsBuriedStone(int seed, int3 sample, float chance)
        {
            return StartsStone(seed, sample, chance)
                || (StartsStone(seed, sample - new int3(1, 0, 0), chance) && VoxelHash.Uniform(seed, sample.x - 1, sample.y, sample.z, BuriedSalt + 1) < 0.5f)
                || (StartsStone(seed, sample - new int3(0, 1, 0), chance) && VoxelHash.Uniform(seed, sample.x, sample.y - 1, sample.z, BuriedSalt + 2) < 0.5f);
        }

        private static bool StartsStone(int seed, int3 sample, float chance)
        {
            return VoxelHash.Uniform(seed, sample.x, sample.y, sample.z, BuriedSalt) < chance;
        }

        // Salts keep the rock hashes apart from the ore rolls'.
        private const int RockSalt = 0x524F434B;

        /// <summary>True when a global column is covered by a surface rock or boulder (GL22).</summary>
        public static bool IsRockColumn(int seed, int2 column, float chance)
        {
            return RockRise(seed, column, chance) > 0;
        }

        /// <summary>
        /// How many samples of rock stand on the surface in a global column (GL22): 1 for a small rock,
        /// up to <see cref="BoulderRise"/> in the middle of a boulder, 0 when there is none. About one
        /// rock in <see cref="BoulderOneIn"/> is a boulder: a dome <see cref="BoulderRadius"/> samples
        /// wide, too big for a hit to pick up whole.
        /// </summary>
        public static int RockRise(int seed, int2 column, float chance)
        {
            int rise = ClusterSize(seed, column, chance) >= 1
                       || ClusterSize(seed, column - new int2(1, 0), chance) >= 2
                       || ClusterSize(seed, column - new int2(0, 1), chance) >= 3
                ? 1
                : 0;
            if (chance <= 0f)
            {
                return rise;
            }
            for (int dz = -BoulderRadius; dz <= BoulderRadius; dz++)
            {
                for (int dx = -BoulderRadius; dx <= BoulderRadius; dx++)
                {
                    float distanceSquared = dx * dx + dz * dz;
                    if (distanceSquared > BoulderRadius * BoulderRadius || !IsBoulderStart(seed, column - new int2(dx, dz), chance))
                    {
                        continue;
                    }
                    float dome = math.sqrt(1f - distanceSquared / (BoulderRadius * BoulderRadius + 1f));
                    rise = math.max(rise, (int)math.round(BoulderRise * dome));
                }
            }
            return rise;
        }

        /// <summary>Samples from the middle of a boulder to its edge.</summary>
        public const int BoulderRadius = 3;

        /// <summary>Samples a boulder stands above the surface at its middle.</summary>
        public const int BoulderRise = 3;

        /// <summary>About one rock in this many is a boulder.</summary>
        public const int BoulderOneIn = 10;

        // A boulder is a rock start whose second hash comes up 0 in BoulderOneIn.
        private static bool IsBoulderStart(int seed, int2 column, float chance)
        {
            return VoxelHash.Uniform(seed, column.x, 0, column.y, RockSalt) < chance
                   && VoxelHash.Hash(seed, column.x, 0, column.y, RockSalt + 2) % (uint)BoulderOneIn == 0u;
        }

        // How many columns the cluster starting at a column covers: 0 when none starts there.
        private static int ClusterSize(int seed, int2 column, float chance)
        {
            if (VoxelHash.Uniform(seed, column.x, 0, column.y, RockSalt) >= chance)
            {
                return 0;
            }
            // A boulder start isn't also a small rock cluster.
            if (IsBoulderStart(seed, column, chance))
            {
                return 0;
            }
            return 1 + (int)(VoxelHash.Hash(seed, column.x, 0, column.y, RockSalt + 1) % 3u);
        }

        // Node by node over the samples each node reaches, rather than every node for every
        // sample: a node touches only (6σ / voxel)³ samples. Each sample keeps the best ore
        // so far (O5) and its host is always the layer material written above, so the result
        // is the same as rolling every node for every sample in node order.
        private static void StampOres(
            NativeArray<float> depths, in ChunkSampleGrid grid, int seed, NativeArray<OreNodeData> ores, NativeArray<byte> materials)
        {
            int length = grid.Length;
            var bestPriority = new NativeArray<int>(length, Allocator.Temp, NativeArrayOptions.UninitializedMemory);
            var bestChance = new NativeArray<float>(length, Allocator.Temp, NativeArrayOptions.UninitializedMemory);
            var bestMaterial = new NativeArray<byte>(length, Allocator.Temp, NativeArrayOptions.UninitializedMemory);
            for (int i = 0; i < length; i++)
            {
                bestPriority[i] = int.MinValue;
            }

            bool anyOre = false;
            int3 last = grid.SampleCount - 1;
            for (int n = 0; n < ores.Length; n++)
            {
                OreNodeData node = ores[n];

                // The samples inside the node's reach box, one extra each side for rounding.
                int3 from = math.max((int3)math.floor((node.Centre - node.Reach) / grid.VoxelSize) - grid.FirstSample - 1, 0);
                int3 to = math.min((int3)math.ceil((node.Centre + node.Reach) / grid.VoxelSize) - grid.FirstSample + 1, last);
                for (int z = from.z; z <= to.z; z++)
                {
                    for (int y = from.y; y <= to.y; y++)
                    {
                        for (int x = from.x; x <= to.x; x++)
                        {
                            int i = grid.Index(x, y, z);

                            // Ore only forms underground, and only in its host materials.
                            if (depths[i] <= 0f || !node.MayReplace(materials[i]))
                            {
                                continue;
                            }

                            float chance = OreRoll.Chance(node.Centre, node.InverseSpread, node.Peak, grid.Position(x, y, z));
                            if (!OreRoll.Rolls(seed, grid.FirstSample + new int3(x, y, z), node.Material, chance)
                                || !OreRoll.Beats(node.Priority, chance, bestPriority[i], bestChance[i]))
                            {
                                continue;
                            }
                            bestPriority[i] = node.Priority;
                            bestChance[i] = chance;
                            bestMaterial[i] = node.Material;
                            anyOre = true;
                        }
                    }
                }
            }

            if (anyOre)
            {
                for (int i = 0; i < length; i++)
                {
                    if (bestPriority[i] != int.MinValue)
                    {
                        materials[i] = bestMaterial[i];
                    }
                }
            }
        }

        private static bool IsUniform(NativeArray<byte> values, out byte value)
        {
            value = values.Length > 0 ? values[0] : (byte)0;
            for (int i = 1; i < values.Length; i++)
            {
                if (values[i] != value)
                {
                    return false;
                }
            }
            return true;
        }
    }
}
