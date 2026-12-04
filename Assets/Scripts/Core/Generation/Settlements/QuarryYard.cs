using System;
using System.Collections.Generic;
using UnityEngine;

namespace Clube.Core
{
    /// <summary>
    /// GL734: the Mining Corp's quarry beside the tutorial's quarry settlement (<see cref="PlannedSettlement.IsQuarry"/>),
    /// where the opening tutorial is played: a place the size of the tutorial's yard (<see cref="CompanyWork.Yard"/>).
    /// GL989: nothing is sunk there any more. Only the company's ground (<see cref="CompanyWork.Grounds"/>: the warehouse and
    /// the strip behind it) is levelled, at the land's own height, as a building's plot is; the crew's terraced open pit
    /// (<see cref="Pit"/>) is cut into the land just north of it, its rim at the land's height and its floor under the grass
    /// and dirt (<see cref="CompanyWork.PitSoil"/>), so the workers dig stone. The settlement's writer cuts both, and its
    /// town wall rings the whole yard.
    /// </summary>
    public sealed class QuarryYard
    {
        /// <summary>The deepest the pit starts, however steep the land it is cut into.</summary>
        public const int MaxPitLevel = 14;

        // Places tried for the yard: rings out from the settlement, and slides along each side either way of its middle.
        private const int QuarryRings = 3;
        private const float QuarryRingStep = 16f;
        private const int QuarrySlides = 3;
        private const float QuarrySlideStep = 16f;

        // Metres between the samples of the land under the yard, and the furthest any point of it is from one.
        private const float SurveyStep = 4f;
        private const float SampleReach = SurveyStep * 0.7072f;

        // Metres between the samples of the land under the company's ground and the pit.
        private const float GroundStep = 2f;

        /// <summary>The yard (x, z): <see cref="CompanyWork.Yard"/>'s size, north up. Its town wall rings it.</summary>
        public Rect Area;

        /// <summary>The company's ground's height: the warehouse floor.</summary>
        public float Floor;

        /// <summary>The company's ground's terrace in <see cref="SettlementSite.Terraces"/>.</summary>
        public int Terrace;

        /// <summary>GL989: the crew's open pit in the world, its rim (<see cref="TerracedPit.Top"/>) at the land's height.</summary>
        public TerracedPit Pit;

        /// <summary>GL989: the level the pit is cut to before the tutorial starts: deep enough that its floor is stone.</summary>
        public int PitLevel;

        /// <summary>
        /// Where the tutorial's map space (<see cref="CompanyWork"/>, whose ground is <see cref="CompanyWork.Ground"/>) puts
        /// its origin in the world: the tutorial's coordinates plus this are the quarry's.
        /// </summary>
        public Vector3 Origin => new Vector3(Area.xMin - CompanyWork.Yard.xMin, Floor - CompanyWork.Ground, Area.yMin - CompanyWork.Yard.yMin);

        /// <summary>The pit in the tutorial's map space.</summary>
        public TerracedPit MapPit => Pit.Shifted(-Origin);

        /// <summary>A point of the tutorial's map space, in the world.</summary>
        public Vector3 ToWorld(Vector3 company)
        {
            return company + Origin;
        }

        /// <summary>True for a point (x, z) inside the pit's rim at its starting level.</summary>
        public bool InPit(float x, float z)
        {
            return Pit.DepthAt(Vector2.Distance(new Vector2(x, z), Pit.Centre), PitLevel) > 0f;
        }

        /// <summary>The ground's height at (x, z) once the pit is cut: the pit's terraces where they are under the given ground, the ground elsewhere.</summary>
        public float GroundAt(float x, float z, float ground)
        {
            float depth = Pit.DepthAt(Vector2.Distance(new Vector2(x, z), Pit.Centre), PitLevel);
            return depth > 0f ? Mathf.Min(ground, Pit.Top - depth) : ground;
        }

        /// <summary>Metres the quarry's walls reach past the settlement's ground: the yard and its banks.</summary>
        public static float Reach(SettlementSiteRules rules)
        {
            return rules.QuarryGap + (QuarryRings - 1) * QuarryRingStep + QuarrySlides * QuarrySlideStep
                + Mathf.Max(CompanyWork.Yard.width, CompanyWork.Yard.height) + rules.Ramp + rules.WallSetback + 4f;
        }

        /// <summary>
        /// Finds the yard's place beside a laid-out settlement: on one of its four sides, <see cref="SettlementSiteRules.QuarryGap"/>
        /// past everything it changes, clear of planned roads and closed ground, on the most level land; null when no side has room.
        /// Then levels the company's ground and lays out the pit there.
        /// </summary>
        /// <param name="heightAt">The land's height at (x, z), as generated.</param>
        /// <param name="closedAt">True where nothing may be built (water, ground the player is held back from); may be null.</param>
        public static QuarryYard Plan(SettlementSite site, Func<float, float, float> heightAt, Func<float, float, bool> closedAt, float voxel)
        {
            SettlementSiteRules rules = site.Rules;
            Rect bounds = site.Bounds;
            Vector2 size = CompanyWork.Yard.size;
            float gap = rules.QuarryGap + rules.Ramp;
            Vector2 centre = bounds.center;
            Rect best = default;
            bool found = false;
            float bestScore = float.MaxValue;
            // Each side of the settlement (north, south, east, west), sliding along it, and in rings further out.
            for (int ring = 0; ring < QuarryRings; ring++)
            {
                float away = gap + ring * QuarryRingStep;
                for (int side = 0; side < 4; side++)
                {
                    for (int s = -QuarrySlides; s <= QuarrySlides; s++)
                    {
                        float slide = s * QuarrySlideStep;
                        Vector2 corner = side switch
                        {
                            0 => new Vector2(centre.x - size.x * 0.5f + slide, bounds.yMax + away),
                            1 => new Vector2(centre.x - size.x * 0.5f + slide, bounds.yMin - away - size.y),
                            2 => new Vector2(bounds.xMax + away, centre.y - size.y * 0.5f + slide),
                            _ => new Vector2(bounds.xMin - away - size.x, centre.y - size.y * 0.5f + slide),
                        };
                        var area = new Rect(Snap(corner.x, voxel), Snap(corner.y, voxel), size.x, size.y);
                        if (!Survey(site, area, rules.Ramp, heightAt, closedAt, out float low, out float high))
                        {
                            continue;
                        }
                        // The most level ground, nearest the settlement: a metre of relief weighs as much as 4 m further out.
                        float score = (high - low) + (ring * QuarryRingStep + Mathf.Abs(slide)) * 0.25f;
                        if (score < bestScore)
                        {
                            bestScore = score;
                            best = area;
                            found = true;
                        }
                    }
                }
            }
            if (!found)
            {
                site.Notes.Add($"{site.Settlement.Name}: no room beside it for the quarry.");
                return null;
            }
            QuarryYard yard = Lay(best, heightAt, voxel);
            yard.Terrace = site.Terraces.Count;
            site.Terraces.Add(yard.grounds);
            site.Quarry = yard;
            return yard;
        }

        // The company's level ground for its terrace.
        private SettlementTerrace grounds;

        // GL989: the company's ground at the median of the land under it (as a building's), and the pit: its rim at the
        // highest land round it, and deep enough that the floor is PitSoil under the lowest land at its middle.
        private static QuarryYard Lay(Rect area, Func<float, float, float> heightAt, float voxel)
        {
            Vector2 shift = area.min - CompanyWork.Yard.min;
            var plot = new Rect(CompanyWork.Grounds.position + shift, CompanyWork.Grounds.size);
            var heights = new List<float>();
            float low = float.MaxValue, high = float.MinValue;
            for (float x = plot.xMin; x <= plot.xMax + 0.01f; x += GroundStep)
            {
                for (float z = plot.yMin; z <= plot.yMax + 0.01f; z += GroundStep)
                {
                    float h = heightAt(x, z);
                    heights.Add(h);
                    low = Mathf.Min(low, h);
                    high = Mathf.Max(high, h);
                }
            }
            heights.Sort();
            float floor = Snap(heights[heights.Count / 2], voxel);

            Vector2 middle = CompanyWork.PitCentre + shift;
            float under = float.MaxValue, over = float.MinValue;
            float inner = CompanyWork.PitFloor + TerracedPit.BenchWidth + TerracedPit.RiserRun;
            for (float dx = -CompanyWork.PitRim; dx <= CompanyWork.PitRim + 0.01f; dx += GroundStep)
            {
                for (float dz = -CompanyWork.PitRim; dz <= CompanyWork.PitRim + 0.01f; dz += GroundStep)
                {
                    float d = Mathf.Sqrt(dx * dx + dz * dz);
                    if (d > CompanyWork.PitRim + GroundStep)
                    {
                        continue;
                    }
                    float h = heightAt(middle.x + dx, middle.y + dz);
                    over = Mathf.Max(over, h);
                    if (d <= inner)
                    {
                        under = Mathf.Min(under, h);
                    }
                }
            }
            float top = Mathf.Ceil(over / voxel) * voxel;
            int level = Mathf.Clamp(Mathf.CeilToInt((top - (under - CompanyWork.PitSoil)) / TerracedPit.BenchHeight - 1e-3f), CompanyWork.PitStartLevel, MaxPitLevel);
            return new QuarryYard
            {
                Area = area,
                Floor = floor,
                Pit = new TerracedPit(middle, top, CompanyWork.PitRim, CompanyWork.PitFloor),
                PitLevel = level,
                grounds = new SettlementTerrace { Area = plot, Height = floor, NaturalLow = low, NaturalHigh = high, Row = -1 },
            };
        }

        // The land under the yard and its banks: false where any of it is closed or a planned road's.
        private static bool Survey(SettlementSite site, Rect area, float ramp, Func<float, float, float> heightAt, Func<float, float, bool> closedAt,
            out float low, out float high)
        {
            low = float.MaxValue;
            high = float.MinValue;
            for (float x = area.xMin - ramp; x <= area.xMax + ramp; x += SurveyStep)
            {
                for (float z = area.yMin - ramp; z <= area.yMax + ramp; z += SurveyStep)
                {
                    // GL739: a road is kept out by its distance. One running between the samples was left standing on a
                    // ridge of uncut ground, a tall stone wall across the pit's floor.
                    if ((closedAt != null && closedAt(x, z)) || site.RoadBeyond(x, z) <= site.Rules.RoadBlend + SampleReach)
                    {
                        return false;
                    }
                    float h = heightAt(x, z);
                    low = Mathf.Min(low, h);
                    high = Mathf.Max(high, h);
                }
            }
            return true;
        }

        private static float Snap(float value, float voxel)
        {
            return Mathf.Round(value / voxel) * voxel;
        }
    }
}
