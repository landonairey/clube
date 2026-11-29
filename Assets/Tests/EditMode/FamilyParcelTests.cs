using System.Linq;
using Clube.Core;
using NUnit.Framework;
using UnityEngine;

namespace Clube.Core.Tests
{
    /// <summary>
    /// GL885: after the tutorial the family's parcel is chosen before arrival, off every settlement's land and the roads, on
    /// walkable ground, and holds birch trees, on the seed it failed on and a few others.
    /// </summary>
    public class FamilyParcelTests
    {
        private const float ParcelSize = 32f;

        [TestCase(794738)]
        [TestCase(1)]
        [TestCase(2)]
        public void TheFamilysParcel_IsFreeLand_NearTheStart_WithBirches(int seed)
        {
            WorldConfig source = UnityEditor.AssetDatabase.LoadAssetAtPath<WorldConfig>("Assets/Config/MapGenWorldConfig.asset");
            Assert.IsNotNull(source);
            WorldConfig config = Object.Instantiate(source);
            try
            {
                TerrainSettings terrain = config.Terrain;
                terrain.Generator = TerrainGeneratorType.BoundedMap;
                terrain.Map.PickSidesFromSeed = true;
                terrain.Seed = seed;
                var map = (BoundedMapGenerator)TerrainGenerators.Create(terrain);
                TreeField trees = TreeField.Create(terrain, map);
                ResourceSurvey survey = ResourceSurvey.Build(terrain, map, OreField.Create(terrain, map), trees, 40f);
                var rules = new WorldPlanRules();
                rules.SetWalkableSlope(50f);
                WorldPlan plan = WorldPlanner.Build(survey, terrain.Seed, rules);
                WorldRoads.Finish(plan, map);

                // As MapSession chooses it.
                Vector2 near = MapStart.Pick(plan, survey, MapStart.BirchBiome(trees.Settings));
                System.Func<float, float, bool> wet = SettlementWriter.WetOf(map.Water);
                MapLayout layout = map.Layout;
                System.Func<float, float, bool> open = (x, z) => layout.WalksFreely(x, z) && (wet == null || !wet(x, z));
                Vector2 at = MapStart.FamilyParcel(plan, near, ParcelSize, open, map.Height, area => trees.CanGrow(area, MapStart.StartBirches));

                Assert.That(at, Is.Not.EqualTo(near), "a parcel was found, not the start's own outpost");
                Assert.That(open(at.x, at.y), "its centre is dry, walkable ground");
                Assert.That(Vector2.Distance(at, near), Is.LessThan(13f * ParcelSize), "within reach of the outpost");
                var area = new Rect(Mathf.Floor(at.x / ParcelSize) * ParcelSize, Mathf.Floor(at.y / ParcelSize) * ParcelSize, ParcelSize, ParcelSize);
                foreach (PlannedSettlement settlement in plan.Settlements)
                {
                    float half = SettlementLayout.SideOf(settlement.Type, plan.Rules.ParcelSide) * 0.5f;
                    Assert.That(new Rect(settlement.Position - Vector2.one * half, Vector2.one * half * 2f).Overlaps(area), Is.False, settlement.Name);
                }
                Assert.That(plan.Roads.Any(road => road.Points.Any(area.Contains)), Is.False, "no road crosses it");

                // As MapSession plants it.
                trees.EnsureTrees(area, 3);
                trees.EnsureKind(area, 0, MapStart.StartBirches, MapStart.StartBirchSize);
                Assert.That(trees.CountKind(area, 0), Is.GreaterThanOrEqualTo(MapStart.StartBirches), "birch trees to start with");
            }
            finally
            {
                Hydrology.DisposeAll();
                Object.DestroyImmediate(config);
            }
        }
    }
}
