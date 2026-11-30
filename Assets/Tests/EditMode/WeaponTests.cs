using System.Linq;
using Clube.Core;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Clube.Core.Tests
{
    /// <summary>Bow wear and what the details list about weapons (GL916), and the spear's thrust (GL917).</summary>
    public class WeaponTests
    {
        private static BowDefinition Bow(ArcheryWood wood)
        {
            var bow = BowDefinition.Create(wood.Name.ToLowerInvariant() + "-bow", ArcheryTuning.BowName(wood), null, wood.Range, wood.ArrowSpeed);
            bow.WithDurability(wood.Shots);
            return bow;
        }

        [Test]
        public void Bows_LastTheirWoodsShots()
        {
            CollectionAssert.AreEqual(new[] { 60, 80, 100, 150 }, ArcheryTuning.Woods.Select(wood => wood.Shots).ToArray());
        }

        [Test]
        public void ABow_BreaksOnItsLastShot()
        {
            BowDefinition bow = Bow(ArcheryTuning.Woods[0]);
            var carried = new Inventory(1);
            carried.Add(bow, 1);
            for (int shot = 1; shot < 60; shot++)
            {
                Assert.IsFalse(carried.Wear(0, bow.MaxHits), "shot " + shot);
            }
            Assert.AreEqual("Uses left 1 / 60 shots", WeaponFacts.UsesLine(carried[0]));
            Assert.IsTrue(carried.Wear(0, bow.MaxHits), "the 60th shot");
            Assert.IsTrue(carried[0].IsEmpty);
        }

        [Test]
        public void ABowOfFinerSticks_LastsNoLonger_APoorOneLess()
        {
            BowDefinition bow = Bow(ArcheryTuning.Woods[2]);
            Assert.AreEqual(100, new ItemStack(bow, 1, null, 0, 1.6f).MaxHits);
            Assert.AreEqual(70, new ItemStack(bow, 1, null, 0, 0.7f).MaxHits);
        }

        [Test]
        public void Details_ListABowsRangeAndSpeed_AnArrowsAndTheSpearsDamage()
        {
            CollectionAssert.AreEqual(new[] { "Range 65 m", "Arrow speed 48 m/s" }, WeaponFacts.Lines(Bow(ArcheryTuning.Woods[3])).ToArray());
            ArrowDefinition arrow = ArrowDefinition.Create("arrow", "Arrow", null, null, 30f);
            CollectionAssert.AreEqual(new[] { "Damage dealt 30" }, WeaponFacts.Lines(arrow).ToArray());

            var spear = AssetDatabase.LoadAssetAtPath<ToolDefinition>("Assets/Config/Items/Spear.asset");
            Assert.IsTrue(WeaponFacts.IsWeapon(spear));
            CollectionAssert.AreEqual(new[] { "Damage dealt 10" }, WeaponFacts.Lines(spear).ToArray());
            Assert.AreEqual("Uses left 60 / 60 hits", WeaponFacts.UsesLine(new ItemStack(spear, 1)));

            CollectionAssert.IsEmpty(WeaponFacts.Lines(ToolDefinition.Create("pick", "Pick", 4, 1f)));
        }

        [Test]
        public void TheThrust_StartsAndEndsAtRest()
        {
            var rest = new Vector3(0.24f, -0.26f, 0.52f);
            Quaternion turn = Quaternion.Euler(-8f, -14f, 6f);
            foreach (float time in new[] { 0f, 1f })
            {
                SpearThrust.Pose(time, rest, turn, out Vector3 position, out Quaternion rotation);
                Assert.Less(Vector3.Distance(rest, position), 1e-3f, "at " + time);
                Assert.Less(Quaternion.Angle(turn, rotation), 0.5f, "at " + time);
            }
        }

        [Test]
        public void TheThrust_DrivesAlongTheShaft_AtTheCrosshair()
        {
            var rest = new Vector3(0.24f, -0.26f, 0.52f);
            Quaternion turn = Quaternion.Euler(-8f, -14f, 6f);
            SpearThrust.Pose(SpearThrust.DrawnAt, rest, turn, out Vector3 drawn, out Quaternion aimed);
            SpearThrust.Pose(SpearThrust.ExtendedAt, rest, turn, out Vector3 extended, out Quaternion still);

            Vector3 shaft = aimed * SpearThrust.Shaft;
            Assert.Less(Vector3.Angle(shaft, SpearThrust.AimDirection), 0.5f, "pointed along the aim");
            Assert.Less(Quaternion.Angle(aimed, still), 0.5f, "a thrust, not a swing");
            Assert.Less(Vector3.Angle(extended - drawn, shaft), 0.5f, "straight along its length");
            Assert.AreEqual(SpearThrust.DrawBack + SpearThrust.Reach, Vector3.Distance(drawn, extended), 1e-3f);
            // The line of the shaft crosses the middle of the view ahead.
            Vector3 ahead = extended + shaft * ((SpearThrust.AimDistance - extended.z) / shaft.z);
            Assert.Less(new Vector2(ahead.x, ahead.y).magnitude, 0.01f);
        }
    }
}
