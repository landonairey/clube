using NUnit.Framework;
using UnityEngine;

namespace Clube.Core.Tests
{
    /// <summary>
    /// Water momentum (GL944): jumping or falling in carries about half as far as before, down and sideways, and speeds at
    /// or under the swimmer's top are followed as before.
    /// </summary>
    public class SwimMotionTests
    {
        // The player's defaults: swim acceleration 6, top = the larger of swim speed 2.2 and rise 2.4.
        private const float Acceleration = 6f;
        private const float Top = 2.4f;
        private const float Dt = 1f / 60f;

        [TestCase(0f, -10f, 0f)] // a fall from about 5 m
        [TestCase(7f, 0f, 0f)]   // a sprint jump, sideways
        [TestCase(5f, -6f, 0f)]  // both
        public void EnteringWaterCarriesAboutHalfAsFar(float x, float y, float z)
        {
            var entry = new Vector3(x, y, z);
            float before = SwimMotion.CoastDistance(entry, Acceleration, Top, Dt, brake: false);
            float after = SwimMotion.CoastDistance(entry, Acceleration, Top, Dt);
            float share = after / before;
            Assert.That(share, Is.InRange(0.42f, 0.58f), $"before {before:0.00} m, after {after:0.00} m");
        }

        [Test]
        public void SwimSpeedsAreFollowedAsBefore()
        {
            var current = new Vector3(2f, 0f, 1f);
            var wish = new Vector3(-2f, 1f, 0f);
            Vector3 expected = Vector3.MoveTowards(current, wish, Acceleration * Dt);
            Vector3 got = SwimMotion.Step(current, wish, Acceleration, Top, Dt);
            Assert.That((got - expected).magnitude, Is.LessThan(1e-6f));
        }
    }
}
