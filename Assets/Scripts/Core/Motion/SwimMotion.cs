using UnityEngine;

namespace Clube.Core
{
    /// <summary>
    /// How the swimmer's speed follows the keys (GL316, GL944), pure so it can be tested. Water drags the speed towards the
    /// one the keys ask for at a steady rate; speed carried in from a jump or fall, above the swimmer's own top speed, is
    /// braked <see cref="EntryBrake"/> times harder, so diving in carries about half as far as before GL944, down and
    /// sideways, while swimming at swim speeds handles as it did.
    /// </summary>
    public static class SwimMotion
    {
        /// <summary>
        /// How many times harder carried speed above the swimmer's top is braked (GL944). 2.25 halves the travel after
        /// jumping in, measured from a 10 m/s fall and a 7 m/s sprint jump (<c>SwimMotionTests</c>).
        /// </summary>
        public const float EntryBrake = 2.25f;

        /// <summary>
        /// One step: <paramref name="current"/> moved towards <paramref name="wish"/> by <paramref name="acceleration"/>
        /// (metres per second squared), or by <see cref="EntryBrake"/> times that while faster than
        /// <paramref name="topSpeed"/>.
        /// </summary>
        public static Vector3 Step(Vector3 current, Vector3 wish, float acceleration, float topSpeed, float deltaTime)
        {
            float rate = current.sqrMagnitude > topSpeed * topSpeed ? acceleration * EntryBrake : acceleration;
            return Vector3.MoveTowards(current, wish, rate * deltaTime);
        }

        /// <summary>
        /// How far a swimmer coasts from <paramref name="entry"/> with no keys held (wish zero) until stopped, stepping at
        /// <paramref name="deltaTime"/>; <paramref name="brake"/> false measures the old rule (no entry brake), for comparing.
        /// </summary>
        public static float CoastDistance(Vector3 entry, float acceleration, float topSpeed, float deltaTime, bool brake = true)
        {
            Vector3 v = entry;
            float distance = 0f;
            for (int i = 0; i < 100000 && v.sqrMagnitude > 1e-8f; i++)
            {
                v = brake ? Step(v, Vector3.zero, acceleration, topSpeed, deltaTime)
                    : Vector3.MoveTowards(v, Vector3.zero, acceleration * deltaTime);
                distance += v.magnitude * deltaTime;
            }
            return distance;
        }
    }
}
