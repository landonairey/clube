using System;
using System.Collections.Generic;
using UnityEngine;

namespace Clube.Core
{
    /// <summary>
    /// Where a new arrival is set down on a bounded map (GL601, GL656): beside an outpost with a Merchant shop, else the capital, else the largest friendly
    /// settlement, else on the flat dry land nearest the middle of the map.
    /// </summary>
    public static class MapStart
    {
        /// <summary>Metres from the settlement's middle the start stands, towards the map's middle.</summary>
        public const float Offset = 24f;

        /// <summary>The settlement type a new arrival starts beside (GL656).</summary>
        public const string StartType = "outpost";

        // The Merchant specialty's id (its row in EconomySpecialty.Defaults).
        private const string MerchantId = "merchant";

        // The family's parcel (GL744): parcels searched each way, metres kept from a road, and the most its ground may rise.
        private const int ParcelSearchRings = 12;
        private const float RoadClearance = 6f;
        private const float ParcelMostRelief = 8f;

        /// <summary>GL803: the least share of birch among the trees for a place to count as a birch biome.</summary>
        public const float BirchBiomeShare = 0.25f;

        /// <summary>GL803: birch trees the family's parcel is given, whatever the seed grew there.</summary>
        public const int StartBirches = 2;

        /// <summary>Item 8: how big the parcel's birches grow against a full-grown tree (smaller tree sizes).</summary>
        public const float StartBirchSize = 0.5f;

        /// <summary>GL803: true where at least <see cref="BirchBiomeShare"/> of the trees grow as birch; for <see cref="Home"/>'s <c>suits</c>.</summary>
        public static Func<Vector2, bool> BirchBiome(TreeGeneration trees)
        {
            if (trees == null)
            {
                return null;
            }
            return at => TreeShape.BirchShareAt(at.x, at.y, trees) >= BirchBiomeShare;
        }

        /// <summary>
        /// The settlement the start stands beside (GL656): an outpost with a Merchant shop, the one nearest the capital on the
        /// capital's own road network if any is. With no such outpost, the outpost nearest the capital (on its network first) is
        /// given a Merchant shop. With no outpost at all, the capital, else the largest friendly settlement.
        /// </summary>
        /// <param name="suits">
        /// GL803: where the start would rather be (an outpost in a biome with birch trees); outposts there are picked first,
        /// by the same rules. May be null.
        /// </param>
        public static PlannedSettlement Home(WorldPlan plan, Func<Vector2, bool> suits = null)
        {
            if (plan == null)
            {
                return null;
            }
            PlannedSettlement outpost = (suits != null ? Outpost(plan, suits) : null) ?? Outpost(plan, null);
            if (outpost != null)
            {
                return outpost;
            }
            PlannedSettlement home = plan.Capital;
            if (home == null)
            {
                foreach (PlannedSettlement settlement in plan.Settlements)
                {
                    if (!settlement.Type.Hostile && (home == null || settlement.Type.Parcels > home.Type.Parcels))
                    {
                        home = settlement;
                    }
                }
            }
            return home;
        }

        // The outpost the start stands beside, among those where suits holds (all, when null); null when there is none.
        private static PlannedSettlement Outpost(WorldPlan plan, Func<Vector2, bool> suits)
        {
            PlannedSettlement capital = plan.Capital;
            PlannedSettlement best = null, bestWithShop = null;
            foreach (PlannedSettlement settlement in plan.Settlements)
            {
                // GL734: the tutorial's quarry is where the job was, not the family's land.
                if (settlement.Type.Id != StartType || settlement.Type.Hostile || settlement.IsQuarry
                    || (suits != null && !suits(settlement.Position)))
                {
                    continue;
                }
                if (IsBetterStart(settlement, best, capital))
                {
                    best = settlement;
                }
                if (settlement.Has(MerchantId) && IsBetterStart(settlement, bestWithShop, capital))
                {
                    bestWithShop = settlement;
                }
            }
            if (bestWithShop != null && (best == null || OnCapitalNetwork(bestWithShop, capital) || !OnCapitalNetwork(best, capital)))
            {
                return bestWithShop;
            }
            if (best != null)
            {
                EconomySpecialty merchant = EconomySpecialty.Defaults().Find(s => s.Id == MerchantId);
                if (merchant != null)
                {
                    best.Shops.Add(new PlannedShop { Specialty = merchant, Guaranteed = true, Reason = "the start's shop (GL656)" });
                }
                return best;
            }
            return null;
        }

        private static bool OnCapitalNetwork(PlannedSettlement settlement, PlannedSettlement capital)
        {
            return capital == null || settlement.RoadNetwork == capital.RoadNetwork;
        }

        // On the capital's network beats off it; then nearer the capital (or the map's first, with no capital).
        private static bool IsBetterStart(PlannedSettlement candidate, PlannedSettlement current, PlannedSettlement capital)
        {
            if (current == null)
            {
                return true;
            }
            bool candidateOn = OnCapitalNetwork(candidate, capital), currentOn = OnCapitalNetwork(current, capital);
            if (candidateOn != currentOn)
            {
                return candidateOn;
            }
            return capital != null
                && (candidate.Position - capital.Position).sqrMagnitude < (current.Position - capital.Position).sqrMagnitude;
        }

        /// <summary>
        /// The start's place on the map (x, z), beside <see cref="Home"/> (which may give an outpost its Merchant shop, so call it
        /// before the settlements are built); always on a survey cell that is mostly dry when the map has one.
        /// </summary>
        /// <param name="suits">GL803: where the start would rather be (<see cref="Home"/>); may be null.</param>
        public static Vector2 Pick(WorldPlan plan, ResourceSurvey survey, Func<Vector2, bool> suits = null)
        {
            PlannedSettlement home = Home(plan, suits);
            Vector2 centre = survey.Area.center;
            if (home != null)
            {
                Vector2 inland = centre - home.Position;
                Vector2 beside = home.Position + (inland.sqrMagnitude > 1f ? inland.normalized * Offset : Vector2.zero);
                return IsDry(survey, beside) ? beside : home.Position;
            }

            Vector2 best = centre;
            float bestDistance = float.MaxValue;
            for (int z = 0; z < survey.Size; z++)
            {
                for (int x = 0; x < survey.Size; x++)
                {
                    SurveyCell cell = survey.Cell(x, z);
                    Vector2 at = survey.CellCentre(x, z);
                    float distance = (at - centre).sqrMagnitude;
                    if (cell.Land > 0.9f && cell.Flatness > 0.5f && distance < bestDistance)
                    {
                        best = at;
                        bestDistance = distance;
                    }
                }
            }
            return best;
        }

        /// <summary>
        /// GL744: the centre of the family's parcel, the nearest to <paramref name="near"/> that can be theirs: clear of every
        /// settlement's land (a settlement's parcels are locked, so one there is never granted) and of the roads, on open,
        /// fairly level ground; failing that (GL885), the free parcel in reach with the fewest wet or unwalkable points and the
        /// least relief. <paramref name="near"/> itself only when no free parcel in reach has an open centre.
        /// </summary>
        /// <param name="open">True where the player can walk and nothing is under water; may be null.</param>
        /// <param name="heightAt">The land's height at (x, z).</param>
        /// <param name="grows">GL885: true when a parcel (x, z rectangle) can hold the trees it is given; may be null.</param>
        public static Vector2 FamilyParcel(WorldPlan plan, Vector2 near, float parcelSize, Func<float, float, bool> open, Func<float, float, float> heightAt,
            Func<Rect, bool> grows = null)
        {
            var home = new Vector2Int(Mathf.FloorToInt(near.x / parcelSize), Mathf.FloorToInt(near.y / parcelSize));
            var rules = new SettlementSiteRules();
            float reach = (ParcelSearchRings + 1) * parcelSize;
            var search = new Rect(near.x - reach, near.y - reach, reach * 2f, reach * 2f);
            var roadPoints = new List<Vector2>();
            foreach (PlannedRoad road in plan.Roads)
            {
                roadPoints.AddRange(road.Points.FindAll(search.Contains));
            }
            var parcels = new List<Vector2Int>();
            for (int z = -ParcelSearchRings; z <= ParcelSearchRings; z++)
            {
                for (int x = -ParcelSearchRings; x <= ParcelSearchRings; x++)
                {
                    parcels.Add(home + new Vector2Int(x, z));
                }
            }
            Vector2 Centre(Vector2Int parcel) => new Vector2((parcel.x + 0.5f) * parcelSize, (parcel.y + 0.5f) * parcelSize);
            parcels.Sort((a, b) => (Centre(a) - near).sqrMagnitude.CompareTo((Centre(b) - near).sqrMagnitude));
            // GL885: on hilly or wet ground (seed 794738) no parcel in reach was open and level, and the start fell back to the
            // outpost's own locked land, so the family got no parcel until the player walked onto one. The nearest open, level
            // parcel costs its distance alone; a wet or unwalkable point, a metre of relief over the limit and a metre of climb
            // from where it was asked each add, so a near parcel with a wet corner beats one far up a mountain.
            var candidates = new List<(float cost, Rect area)>();
            float nearHeight = heightAt(near.x, near.y);
            foreach (Vector2Int parcel in parcels)
            {
                var area = new Rect(parcel.x * parcelSize, parcel.y * parcelSize, parcelSize, parcelSize);
                if (!IsFree(plan, rules, area, roadPoints))
                {
                    continue;
                }
                ParcelGround(area, open, heightAt, out int closed, out float relief, out bool centreOpen);
                if (!centreOpen || closed > MostClosedPoints)
                {
                    continue;
                }
                float climb = Mathf.Abs(heightAt(area.center.x, area.center.y) - nearHeight);
                float cost = (area.center - near).magnitude / parcelSize + closed * ClosedPointCost
                    + Mathf.Max(0f, relief - ParcelMostRelief) * ReliefCost + climb * ClimbCost;
                candidates.Add((cost, area));
            }
            // Cheapest first; the first that can hold its birches (the tree test is the slow one, so it runs last).
            candidates.Sort((a, b) => a.cost.CompareTo(b.cost));
            foreach ((float cost, Rect area) candidate in candidates)
            {
                if (grows == null || grows(candidate.area))
                {
                    return candidate.area.center;
                }
            }
            return near;
        }

        // GL885: the most closed points (wet or unwalkable, of nine) a parcel may have, and what each cost adds, in parcels of
        // distance: a closed point, a metre of relief over the limit, a metre of height away from where it was asked.
        private const int MostClosedPoints = 4;
        private const float ClosedPointCost = 3f;
        private const float ReliefCost = 1f;
        private const float ClimbCost = 0.1f;

        // Off every settlement's land, with room for what it changes round its parcels, and off the roads.
        private static bool IsFree(WorldPlan plan, SettlementSiteRules rules, Rect area, List<Vector2> roadPoints)
        {
            foreach (PlannedSettlement settlement in plan.Settlements)
            {
                float half = SettlementLayout.SideOf(settlement.Type, plan.Rules.ParcelSide) * 0.5f + rules.Margin
                    + (settlement.IsQuarry ? QuarryYard.Reach(rules) : 0f);
                if (new Rect(settlement.Position.x - half, settlement.Position.y - half, half * 2f, half * 2f).Overlaps(area))
                {
                    return false;
                }
            }
            var clear = new Rect(area.x - RoadClearance, area.y - RoadClearance, area.width + RoadClearance * 2f, area.height + RoadClearance * 2f);
            return !roadPoints.Exists(clear.Contains);
        }

        // The parcel's nine points (corners, edge middles, centre): how many are not open, its relief, and whether the centre is open.
        private static void ParcelGround(Rect area, Func<float, float, bool> open, Func<float, float, float> heightAt,
            out int closed, out float relief, out bool centreOpen)
        {
            float low = float.MaxValue, high = float.MinValue;
            closed = 0;
            centreOpen = true;
            for (int j = 0; j <= 2; j++)
            {
                for (int i = 0; i <= 2; i++)
                {
                    float x = area.x + area.width * i * 0.5f, z = area.y + area.height * j * 0.5f;
                    if (open != null && !open(x, z))
                    {
                        closed++;
                        centreOpen &= !(i == 1 && j == 1);
                    }
                    float height = heightAt(x, z);
                    low = Mathf.Min(low, height);
                    high = Mathf.Max(high, height);
                }
            }
            relief = high - low;
        }

        /// <summary>True when the survey cell at a position is mostly land.</summary>
        public static bool IsDry(ResourceSurvey survey, Vector2 position)
        {
            return survey.TryCell(position, out Vector2Int cell) && survey.Cell(cell.x, cell.y).Land > 0.9f;
        }
    }
}
