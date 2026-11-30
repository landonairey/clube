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

        [Test]
        public void EveryArrowThatHitAnAnimalRollsToComeBackWhenItDies()
        {
            // GL909: the playtest's case, animals each killed by 4 birch stone arrows; about half of all of them come back.
            ArrowDefinition birchStone = Arrow(ArcheryTuning.Woods[0], ArcheryTuning.Tips[1]);
            ArrowDefinition birchPlain = Arrow(ArcheryTuning.Woods[0], ArcheryTuning.Tips[0]);
            var random = new System.Random(909);
            var returned = new System.Collections.Generic.List<ItemStack>();
            int shot = 0, back = 0, none = 0;
            const int Animals = 4000;
            for (int a = 0; a < Animals; a++)
            {
                var hits = new ArrowHits();
                for (int n = 0; n < 4; n++)
                {
                    hits.Add(birchStone);
                }
                shot += hits.Total;
                returned.Clear();
                int got = hits.RollReturns(random, returned);
                back += got;
                none += got == 0 ? 1 : 0;
                int counted = 0;
                foreach (ItemStack each in returned)
                {
                    Assert.AreSame(birchStone, each.Item);
                    counted += each.Count;
                }
                Assert.AreEqual(got, counted);
                Assert.LessOrEqual(got, 4);
            }
            Assert.AreEqual(4 * Animals, shot);
            Assert.AreEqual(0.5, back / (double)shot, 0.02);
            // Only one animal in 16 gives none back, where X65's one roll per kill gave none half the time.
            Assert.AreEqual(1.0 / 16.0, none / (double)Animals, 0.015);

            // Kinds stay apart, each in its own entry.
            var mixed = new ArrowHits();
            for (int n = 0; n < 40; n++)
            {
                mixed.Add(n % 2 == 0 ? birchStone : birchPlain);
            }
            returned.Clear();
            mixed.RollReturns(new System.Random(5), returned);
            Assert.AreEqual(2, returned.Count);
            Assert.AreNotSame(returned[0].Item, returned[1].Item);
        }
    }
}
