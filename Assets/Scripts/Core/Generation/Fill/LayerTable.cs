using Unity.Mathematics;

namespace Clube.Core
{
    /// <summary>
    /// <see cref="TerrainLayers"/> as plain values (M10): the material id at each depth below
    /// the surface, the steep-slope rule (GL21) and the surface rocks (GL22), without the
    /// asset references, so generation jobs can read it (K35).
    /// </summary>
    public struct LayerTable
    {
        /// <summary>Depth below the surface where the top layer ends, in metres.</summary>
        public float TopDepth;

        /// <summary>Depth below the surface where the band ends and the base begins, in metres.</summary>
        public float BandEnd;

        public byte Top;
        public byte Band;
        public byte Base;

        /// <summary>Surface gradient (rise over run) from which a column is steep; 0 turns steep slopes off.</summary>
        public float SteepGradient;

        /// <summary>Surface height, in metres, above which steep columns show the base material.</summary>
        public float SteepMinHeight;

        /// <summary>Surface gradient from which a column is bare rock at any height: a cliff face (GL737); 0 is off.</summary>
        public float CliffGradient;

        /// <summary>Surface height above which every column is the base material, steep or not (GL578); 0 is off.</summary>
        public float BaseAboveHeight;

        /// <summary>Slope ridges (GL293): see <see cref="SlopeRidges"/>. Depth 0 is none.</summary>
        public float RidgeDepth;
        public float RidgeWidth;
        public float RidgeLength;
        public float RidgeFromGradient;
        public float RidgeFullGradient;

        /// <summary>Material id of the surface rocks.</summary>
        public byte Rock;

        /// <summary>Chance that a surface column starts a rock cluster; 0 for no rocks.</summary>
        public float RockChance;

        /// <summary>Material id of the small rocks in rivers that are not <see cref="Rock"/> (GL906: flint).</summary>
        public byte RiverRock;

        /// <summary>Share of the small rocks in rivers that are <see cref="RiverRock"/>; 0 for none.</summary>
        public float RiverRockShare;

        /// <summary>Chance that a sample of the band (dirt) starts a buried stone of 1-3 samples (GL149); 0 for none.</summary>
        public float BuriedStoneChance;

        /// <summary>Material id of the surface clay deposits (GL34).</summary>
        public byte Clay;

        /// <summary>Chance a clay cell has a deposit; 0 for no clay.</summary>
        public float ClayChance;

        public float ClayCellSize;
        public float ClayRadius;
        public float ClayDepth;

        /// <summary>A deposit put in the start area when the seed gave it none (<see cref="StartArea"/>): its middle, x and z.</summary>
        public float2 StartClayCentre;

        /// <summary>That deposit's radius in metres; 0 when there is none.</summary>
        public float StartClayRadius;

        /// <summary>Every depth gets material id 0: what terrain without layers has.</summary>
        public static LayerTable None => default;

        /// <summary>
        /// The table for a terrain's layers, with a clay deposit added in the middle of the start area
        /// when it wants clay and no deposit from the seed reaches into it. Checked on a 1 m grid.
        /// </summary>
        public static LayerTable From(TerrainLayers layers, StartArea start, int seed)
        {
            LayerTable table = From(layers);
            if (start == null || !start.Clay || layers == null || layers.Clay == null || layers.ClayDepth <= 0f || layers.ClayRadius <= 0f)
            {
                return table;
            }
            UnityEngine.Rect area = start.Area;
            for (float z = area.yMin + 0.5f; z < area.yMax; z += 1f)
            {
                for (float x = area.xMin + 0.5f; x < area.xMax; x += 1f)
                {
                    if (ChunkFillKernel.ClayDepthAt(seed, new float2(x, z), table) > 0f)
                    {
                        return table;
                    }
                }
            }
            table.StartClayCentre = new float2(area.center.x, area.center.y);
            table.StartClayRadius = layers.ClayRadius;
            // Its own material and depth, even if the layers gave no table (no top, band or base).
            table.Clay = layers.Clay.Id;
            table.ClayDepth = layers.ClayDepth;
            return table;
        }

        /// <summary>The table for a terrain's layers; <see cref="None"/> when it has none.</summary>
        public static LayerTable From(TerrainLayers layers)
        {
            if (layers == null || layers.IsEmpty)
            {
                return None;
            }
            return new LayerTable
            {
                TopDepth = layers.TopDepth,
                BandEnd = layers.BandDepth > layers.TopDepth ? layers.BandDepth : layers.TopDepth,
                Top = layers.Top != null ? layers.Top.Id : (byte)0,
                Band = layers.Band != null ? layers.Band.Id : (byte)0,
                Base = layers.Base != null ? layers.Base.Id : (byte)0,
                SteepGradient = layers.SteepAngle < 89.9f ? math.tan(math.radians(layers.SteepAngle)) : 0f,
                SteepMinHeight = layers.SteepMinHeight,
                CliffGradient = layers.CliffAngle < 89.9f ? math.tan(math.radians(layers.CliffAngle)) : 0f,
                BaseAboveHeight = layers.BaseAboveHeight,
                RidgeDepth = layers.RidgeDepth,
                RidgeWidth = layers.RidgeWidth,
                RidgeLength = layers.RidgeLength,
                RidgeFromGradient = math.tan(math.radians(layers.RidgeFromAngle)),
                RidgeFullGradient = math.tan(math.radians(math.max(layers.RidgeFullAngle, layers.RidgeFromAngle + 1f))),
                Rock = layers.Rock != null ? layers.Rock.Id : (byte)0,
                RockChance = layers.Rock != null ? layers.RockChance : 0f,
                RiverRock = layers.RiverRock != null ? layers.RiverRock.Id : (byte)0,
                RiverRockShare = layers.Rock != null && layers.RiverRock != null ? layers.RiverRockShare : 0f,
                BuriedStoneChance = layers.Rock != null ? layers.BuriedStoneChance : 0f,
                Clay = layers.Clay != null ? layers.Clay.Id : (byte)0,
                ClayChance = layers.Clay != null && layers.ClayDepth > 0f ? layers.ClayChance : 0f,
                ClayCellSize = layers.ClayCellSize,
                ClayRadius = layers.ClayRadius,
                ClayDepth = layers.ClayDepth,
            };
        }

        /// <summary>The material id at a depth below the surface (above it, the top layer's).</summary>
        public byte MaterialAt(float depth)
        {
            return depth < TopDepth ? Top : depth < BandEnd ? Band : Base;
        }

        /// <summary>The material id at a depth, in a column that is steep (GL21) or not.</summary>
        public byte MaterialAt(float depth, bool steep)
        {
            return steep && depth < BandEnd ? Base : MaterialAt(depth);
        }

        /// <summary>True for a column whose surface gradient and height make it bare rock (GL21).</summary>
        public bool IsSteep(float gradient, float surfaceHeight)
        {
            return (SteepGradient > 0f && gradient >= SteepGradient && surfaceHeight >= SteepMinHeight)
                || (CliffGradient > 0f && gradient >= CliffGradient)
                || (BaseAboveHeight > 0f && surfaceHeight >= BaseAboveHeight);
        }

        /// <summary>True when some columns can be bare rock, so the fill needs the per-column steep flags.</summary>
        public bool HasBareRock => SteepGradient > 0f || CliffGradient > 0f || BaseAboveHeight > 0f;
    }
}
