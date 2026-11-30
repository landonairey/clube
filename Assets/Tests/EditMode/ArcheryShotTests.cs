using NUnit.Framework;
using UnityEngine;

namespace Clube.Core.Tests
{
    /// <summary>GL905: shooting the bow: spread from draw time, arrow speed and fall by bow, damage by arrow, the 50% return.</summary>
    public class ArcheryShotTests
    {
        private static BowDefinition Bow(ArcheryWood wood)
        {
            return BowDefinition.Create(wood.Name.ToLowerInvariant() + "-bow", ArcheryTuning.BowName(wood), null, wood.Range, wood.ArrowSpeed);
        }

        private static ArrowDefinition Arrow(ArcheryWood shaft, ArcheryTip tip)
        {
            return ArrowDefinition.Create(ArcheryTuning.ArrowId(shaft, tip), ArcheryTuning.ArrowName(shaft, tip), null, null,
                ArcheryTuning.ArrowDamage(shaft, tip));
        }

        [Test]
        public void SpreadShrinksFromTheRoughCircleToADotTheLongerTheDrawIsHeld()
        {
            Assert.AreEqual(ArcheryShot.LooseSpreadDegrees, ArcheryShot.SpreadDegrees(0f), 1e-4f);
            float last = float.PositiveInfinity;
            for (float held = 0f; held <= ArcheryShot.SteadySeconds; held += 0.1f)
            {
                float spread = ArcheryShot.SpreadDegrees(held);
                Assert.Less(spread, last + 1e-5f, $"spread grew at {held:0.0} s");
                last = spread;
            }
            Assert.AreEqual(0f, ArcheryShot.SpreadDegrees(ArcheryShot.SteadySeconds), 1e-4f);
            Assert.AreEqual(0f, ArcheryShot.SpreadDegrees(10f), 1e-4f);
        }

        [Test]
        public void ScatteredShotsStayInsideTheReticle()
        {
            var random = new System.Random(905);
            Vector3 aim = new Vector3(0.3f, 0.1f, 1f).normalized;
            foreach (float held in new[] { 0f, 0.5f, 1f, 1.5f, 2f })
            {
                float spread = ArcheryShot.SpreadDegrees(held);
                float widest = 0f;
                for (int i = 0; i < 500; i++)
                {
                    Vector3 shot = ArcheryShot.Scatter(aim, spread, (float)random.NextDouble(), (float)random.NextDouble());
                    widest = Mathf.Max(widest, Vector3.Angle(aim, shot));
                }
                Assert.LessOrEqual(widest, spread + 0.01f, $"held {held} s");
                if (spread > 1f)
                {
                    Assert.Greater(widest, spread * 0.8f, "the shots fill the circle");
                }
            }
        }

        [Test]
        public void AShortDrawIsSlowerAndAFullDrawLeavesAtTheBowsSpeed()
        {
            BowDefinition bow = Bow(ArcheryTuning.Woods[0]);
            Assert.Less(ArcheryShot.LaunchSpeed(bow, 0.2f), ArcheryShot.LaunchSpeed(bow, ArcheryShot.FullDrawSeconds));
            Assert.AreEqual(bow.ArrowSpeed, ArcheryShot.LaunchSpeed(bow, ArcheryShot.FullDrawSeconds), 1e-4f);
        }

        [Test]
        public void ALevelShotHasDroppedTheRangeDropAtTheBowsRange()
        {
            foreach (ArcheryWood wood in ArcheryTuning.Woods)
            {
                BowDefinition bow = Bow(wood);
                float drop = ArcheryShot.DropAt(bow.Range, bow.ArrowSpeed, ArcheryShot.Gravity(bow));
                Assert.AreEqual(ArcheryShot.RangeDrop, drop, 1e-3f, wood.Name);
            }
        }

        [Test]
        public void ABetterBowCarriesFurther()
        {
            // Flown by the same steps the arrows take, level from head height, until each comes down to the ground.
            float last = 0f;
            foreach (ArcheryWood wood in ArcheryTuning.Woods)
            {
                BowDefinition bow = Bow(wood);
                var position = new Vector3(0f, 1.6f, 0f);
                Vector3 velocity = Vector3.forward * ArcheryShot.LaunchSpeed(bow, ArcheryShot.FullDrawSeconds);
                float gravity = ArcheryShot.Gravity(bow);
                while (position.y > 0f)
                {
                    ArcheryShot.Step(ref position, ref velocity, gravity, 1f / 60f);
                }
                Assert.Greater(position.z, last, $"{wood.Name} carries further than the wood before it");
                last = position.z;
            }
        }

        [Test]
        public void TheBestArrowCarriedIsNockedFirst()
        {
            var inventory = new Inventory(6);
            ArrowDefinition birch = Arrow(ArcheryTuning.Woods[0], ArcheryTuning.Tips[0]);
            ArrowDefinition stone = Arrow(ArcheryTuning.Woods[1], ArcheryTuning.Tips[1]);
            ArrowDefinition steel = Arrow(ArcheryTuning.Woods[3], ArcheryTuning.Tips[6]);
            Assert.AreEqual(-1, ArcheryShot.BestArrowSlot(inventory));
            inventory.Add(ItemDefinition.Create("stick", "Stick"), 3);
            inventory.Add(birch, 10);
            inventory.Add(steel, 2);
            inventory.Add(stone, 5);
            Assert.AreSame(steel, inventory[ArcheryShot.BestArrowSlot(inventory)].Item);
            inventory.Remove(steel, 2);
            Assert.AreSame(stone, inventory[ArcheryShot.BestArrowSlot(inventory)].Item);
        }

        [Test]
        public void ABetterArrowKillsInFewerHits()
        {
            AnimalSpecies deer = AnimalSpeciesTable.Find("deer");
            int last = int.MaxValue;
            foreach (ArcheryTip tip in ArcheryTuning.Tips)
            {
                ArrowDefinition arrow = Arrow(ArcheryTuning.Woods[3], tip);
                var brain = new AnimalBrain(deer, 1);
                int hits = 0;
                while (!brain.IsDead && hits < 100)
                {
                    brain.Hit(arrow.Damage, Vector2.zero);
                    hits++;
                }
                Assert.AreEqual(Mathf.CeilToInt(deer.Health / arrow.Damage - 1e-4f), hits, arrow.DisplayName);
                Assert.LessOrEqual(hits, last, $"{arrow.DisplayName} takes no more hits than the tip before it");
                last = hits;
            }
            Assert.AreEqual(1, last, "the best arrow kills a deer in one hit");
        }

        [Test]
        public void AKillingArrowComesBackHalfTheTime()
        {
            Assert.IsTrue(ArcheryShot.Returns(0.0));
            Assert.IsTrue(ArcheryShot.Returns(0.4999));
            Assert.IsFalse(ArcheryShot.Returns(0.5));
            Assert.IsFalse(ArcheryShot.Returns(0.99));
            var random = new System.Random(905);
            int back = 0;
            const int Kills = 10000;
            for (int i = 0; i < Kills; i++)
            {
                back += ArcheryShot.Returns(random.NextDouble()) ? 1 : 0;
            }
            Assert.AreEqual(0.5, back / (double)Kills, 0.02);
        }
    }
}
