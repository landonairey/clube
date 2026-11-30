using UnityEngine;

namespace Clube.Core
{
    /// <summary>
    /// How a bow shot goes (GL905), apart from any scene: how far the draw has come, how wide the shot may stray, how fast
    /// the arrow leaves and how hard it falls, which arrow is nocked, and whether a spent arrow comes back from a kill.
    /// <para>
    /// The draw: held for <see cref="FullDrawSeconds"/> the bow is fully drawn; the reticle (and the shot's spread) starts as a
    /// rough circle of <see cref="LooseSpreadDegrees"/> and shrinks to a dot over <see cref="SteadySeconds"/>. A shot loosed
    /// early leaves slower. The fall: a bow's <see cref="BowDefinition.Range"/> is where a level, fully drawn shot has dropped
    /// <see cref="RangeDrop"/> metres, so the arrow's gravity is set from it, and a better bow (longer range, faster arrow)
    /// carries further.
    /// </para>
    /// </summary>
    public static class ArcheryShot
    {
        /// <summary>Seconds of holding for the bow to be fully drawn (full arrow speed).</summary>
        public const float FullDrawSeconds = 0.8f;

        /// <summary>Seconds of holding for the reticle to shrink to a dot (no spread).</summary>
        public const float SteadySeconds = 2f;

        /// <summary>The spread, in degrees from the aim, of a shot loosed at once: the reticle's widest circle.</summary>
        public const float LooseSpreadDegrees = 7f;

        /// <summary>Holding shorter than this fires nothing: the draw is let down.</summary>
        public const float MinimumDrawSeconds = 0.15f;

        /// <summary>A shot loosed at once leaves at this share of the bow's speed.</summary>
        public const float WeakestSpeedShare = 0.45f;

        /// <summary>Metres a level, fully drawn shot has fallen at the bow's range.</summary>
        public const float RangeDrop = 1.5f;

        /// <summary>The chance an arrow that kills an animal comes back in its carcass.</summary>
        public const float ReturnChance = 0.5f;

        /// <summary>How far the draw has come, 0 (just started) to 1 (fully drawn).</summary>
        public static float DrawShare(float heldSeconds)
        {
            return Mathf.Clamp01(heldSeconds / FullDrawSeconds);
        }

        /// <summary>How steady the aim is, 0 (the rough circle) to 1 (the dot), easing in.</summary>
        public static float Steadiness(float heldSeconds)
        {
            float t = Mathf.Clamp01(heldSeconds / SteadySeconds);
            return 1f - (1f - t) * (1f - t);
        }

        /// <summary>The cone half-angle, in degrees, a shot loosed after this long may stray by: the reticle's size.</summary>
        public static float SpreadDegrees(float heldSeconds)
        {
            return LooseSpreadDegrees * (1f - Steadiness(heldSeconds));
        }

        /// <summary>Metres per second an arrow from this bow leaves at after this long a draw.</summary>
        public static float LaunchSpeed(BowDefinition bow, float heldSeconds)
        {
            return bow.ArrowSpeed * Mathf.Lerp(WeakestSpeedShare, 1f, DrawShare(heldSeconds));
        }

        /// <summary>The downward pull, in metres per second squared, on an arrow from this bow (see the class remarks).</summary>
        public static float Gravity(BowDefinition bow)
        {
            return Gravity(bow.Range, bow.ArrowSpeed);
        }

        /// <summary>The pull that makes a level shot at <paramref name="speed"/> fall <see cref="RangeDrop"/> at <paramref name="range"/>.</summary>
        public static float Gravity(float range, float speed)
        {
            float flight = range / Mathf.Max(1f, speed);
            return 2f * RangeDrop / (flight * flight);
        }

        /// <summary>Metres a level shot has fallen after travelling a distance, at a speed and pull.</summary>
        public static float DropAt(float distance, float speed, float gravity)
        {
            float t = distance / Mathf.Max(0.01f, speed);
            return 0.5f * gravity * t * t;
        }

        /// <summary>One step of an arrow's flight: it falls by <paramref name="gravity"/>; returns where it was before.</summary>
        public static Vector3 Step(ref Vector3 position, ref Vector3 velocity, float gravity, float dt)
        {
            Vector3 before = position;
            velocity += Vector3.down * (gravity * dt);
            position += velocity * dt;
            return before;
        }

        /// <summary>
        /// The direction a shot actually takes: the aim turned by up to <paramref name="spreadDegrees"/>, spread evenly over
        /// the reticle's disc. <paramref name="u"/> and <paramref name="v"/> are two random numbers in [0, 1).
        /// </summary>
        public static Vector3 Scatter(Vector3 aim, float spreadDegrees, float u, float v)
        {
            aim = aim.normalized;
            if (spreadDegrees <= 0f)
            {
                return aim;
            }
            float off = spreadDegrees * Mathf.Sqrt(u);
            Vector3 side = Vector3.Cross(aim, Mathf.Abs(aim.y) > 0.99f ? Vector3.right : Vector3.up).normalized;
            Vector3 tilted = Quaternion.AngleAxis(off, side) * aim;
            return (Quaternion.AngleAxis(v * 360f, aim) * tilted).normalized;
        }

        /// <summary>The slot holding the arrow that does the most damage, or -1 when there are none.</summary>
        public static int BestArrowSlot(Inventory inventory)
        {
            int best = -1;
            float bestDamage = float.NegativeInfinity;
            for (int slot = 0; slot < inventory.SlotCount; slot++)
            {
                if (inventory[slot].Item is ArrowDefinition arrow && inventory[slot].Count > 0 && arrow.Damage > bestDamage)
                {
                    best = slot;
                    bestDamage = arrow.Damage;
                }
            }
            return best;
        }

        /// <summary>Whether a killing arrow comes back in the carcass, from a random number in [0, 1).</summary>
        public static bool Returns(double roll)
        {
            return roll < ReturnChance;
        }
    }
}
