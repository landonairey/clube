using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace Clube.Core.Tests
{
    /// <summary>GL900, GL901: the tutorial's terraced open pit, and the ground animals are put down on.</summary>
    public class OpenPitMineTests
    {
        private static readonly TerracedPit Pit = new TerracedPit(new Vector2(50f, 32f), 20f, 13.5f);

        [Test]
        public void EachLevel_SinksTheFloorABench_AndKeepsTheRimInside()
        {
            for (int level = 1; level < 40; level++)
            {
                Assert.AreEqual(20f - level * TerracedPit.BenchHeight, Pit.Floor(level), 1e-4f);
                Assert.LessOrEqual(Pit.Rim(level), Pit.MaxRim + 1e-3f, $"level {level}");
                Assert.GreaterOrEqual(Pit.Rim(level), Pit.Rim(level - 1) - 1e-3f, $"level {level}");
                Assert.AreEqual(level * TerracedPit.BenchHeight, Pit.DepthAt(0f, level), 1e-4f);
                Assert.AreEqual(0f, Pit.DepthAt(Pit.Rim(level) + 0.1f, level), 1e-4f);
            }
        }

        [Test]
        public void WhileTheRimHasRoom_TheWallsAreTerracesAnAnimalCanWalk()
        {
            int level = 5;
            Assert.Less(Pit.Rim(level), Pit.MaxRim);
            float last = Pit.DepthAt(0f, level);
            int flat = 0;
            const float step = 0.05f;
            for (float r = step; r <= Pit.Rim(level) + 1f; r += step)
            {
                float depth = Pit.DepthAt(r, level);
                Assert.LessOrEqual(depth, last + 1e-4f, "deeper further out");
                float slope = Mathf.Atan((last - depth) / step) * Mathf.Rad2Deg;
                Assert.Less(slope, 40f, $"too steep at {r} m");
                if (last - depth < 1e-4f && depth > 0f && depth < level)
                {
                    flat++;
                }
                last = depth;
            }
            Assert.Greater(flat, (level - 1) * 10, "benches between the risers");
        }

        [Test]
        public void ADeeperLevel_HoldsTheShallowerOne()
        {
            for (float r = 0f; r < 14f; r += 0.3f)
            {
                Assert.GreaterOrEqual(Pit.DepthAt(r, 4), Pit.DepthAt(r, 3) - 1e-4f, $"at {r} m");
            }
        }

        [Test]
        public void StrikePoints_StayInsideTheLevel_InTheWedge_TopFirst()
        {
            var points = new List<Vector3>();
            float from = 0f, to = Mathf.PI / 3f;
            Pit.StrikePoints(4, from, to, 0.8f, 0.45f, points);
            Assert.Greater(points.Count, 20);
            for (int i = 0; i < points.Count; i++)
            {
                Vector3 p = points[i];
                Assert.IsTrue(Pit.Contains(p + Vector3.down * 0.45f, 4), $"ball's bottom at {p}");
                float angle = Mathf.Atan2(p.z - Pit.Centre.y, p.x - Pit.Centre.x);
                Assert.That(angle, Is.InRange(from - 1e-3f, to + 1e-3f));
                if (i > 0)
                {
                    Assert.LessOrEqual(p.y, points[i - 1].y + 1e-4f);
                }
            }
        }

        [Test]
        public void Shifted_MovesTheWholePit()
        {
            TerracedPit moved = Pit.Shifted(new Vector3(100f, 5f, -20f));
            Assert.AreEqual(Pit.GroundAt(new Vector2(52f, 33f), 3) + 5f, moved.GroundAt(new Vector2(152f, 13f), 3), 1e-4f);
        }

        [Test]
        public void AnimalsSpawnOnlyOnGrassOrDirt()
        {
            Assert.IsTrue(SpawnGround.Allows(VoxelMaterial.Create(1, "Grass")));
            Assert.IsTrue(SpawnGround.Allows(VoxelMaterial.Create(2, "Dead Grass")));
            Assert.IsTrue(SpawnGround.Allows(VoxelMaterial.Create(3, "Dirt")));
            foreach (string other in new[] { "Stone", "Sand", "Clay", "Granite", "Loose stone", "Oak boards" })
            {
                Assert.IsFalse(SpawnGround.Allows(VoxelMaterial.Create(4, other)), other);
            }
            Assert.IsFalse(SpawnGround.Allows(VoxelMaterial.Create(5, "Leaves", VoxelMaterialCategory.Plant)));
            Assert.IsFalse(SpawnGround.Allows(null));
        }

        [Test]
        public void AnAnimal_CanWalkDownAndBackUpThePitsTerraces()
        {
            // The finished pit's ground, every half metre from outside the rim in to the floor, as an animal looks ahead.
            int level = 5;
            float limit = new AnimalSpecies().MaxClimbDegrees;
            var down = new List<float>();
            for (float r = Pit.Rim(level) + 1f; r >= 0f; r -= 0.5f)
            {
                down.Add(Pit.Top - Pit.DepthAt(r, level));
            }
            for (int i = 1; i + 1 < down.Count; i++)
            {
                var ahead = new[] { down[i], down[i + 1] };
                Assert.IsTrue(AnimalFooting.WayClear(down[i - 1], ahead, 2, 0.5f, 0f, limit), $"going down at step {i}");
                var back = new[] { down[i], down[i - 1] };
                Assert.IsTrue(AnimalFooting.WayClear(down[i + 1], back, 2, 0.5f, 0f, limit), $"coming up at step {i}");
            }
        }

        [Test]
        public void AWiderFloor_IsLevelOutToItsRadius_AndMovesWithThePit()
        {
            // GL989: the quarry's pit has a working floor, not a hole.
            var wide = new TerracedPit(new Vector2(50f, 38f), 20f, 16f, 4f);
            Assert.AreEqual(4f, wide.FloorReach);
            Assert.AreEqual(4f + 5 * (TerracedPit.BenchWidth + TerracedPit.RiserRun), wide.Rim(5), 1e-4f);
            Assert.AreEqual(5f, wide.DepthAt(3.9f, 5), 1e-4f, "the floor reaches its radius");
            Assert.Less(wide.DepthAt(4.1f + TerracedPit.BenchWidth, 5), 5f, "and the first riser starts a bench past it");
            Assert.AreEqual(16f, wide.Rim(9), 1e-4f, "past the rim's room the benches narrow inside it");
            Assert.AreEqual(4f, wide.Shifted(new Vector3(1f, 2f, 3f)).FloorReach);
            Assert.AreEqual(25f, wide.WithTop(25f).Floor(0), 1e-4f);
        }
    }
}
