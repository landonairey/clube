using Unity.Mathematics;
using UnityEngine;

namespace Clube.Core
{
    /// <summary>
    /// Running river water from the water map (GL982): where a water wheel may stand and whether the current turns it. Lakes,
    /// ponds and the sea are still water; only river cells carry a current (<see cref="WaterMap.Flow"/>, 0.4-1.4 m/s).
    /// </summary>
    public static class RiverCurrent
    {
        /// <summary>The least current that counts as running, in metres a second.</summary>
        public const float MinSpeed = 0.1f;

        /// <summary>How square to the current a wheel's paddles must swing (the cosine of the angle between them): 0.7, within 45°.</summary>
        public const float MinAcross = 0.7f;

        /// <summary>
        /// The current at (x, z) in world-local metres when it is a running river cell, with the water's surface there;
        /// false on dry land, still water, or past the map.
        /// </summary>
        public static bool TryAt(in WaterMap map, float x, float z, out float surface, out Vector2 flow)
        {
            surface = 0f;
            flow = default;
            if (!map.IsCreated || !map.TrySurfaceAt(new float2(x, z), out surface, out int cell)
                || map.Kind[cell] != (byte)WaterKind.River)
            {
                return false;
            }
            float2 f = map.Flow[cell];
            flow = new Vector2(f.x, f.y);
            return flow.magnitude >= MinSpeed;
        }

        /// <summary>
        /// How fast the current pushes paddles that swing along <paramref name="paddles"/> (x, z), in metres a second, signed by
        /// which way; 0 when the wheel stands too far along the current for it to turn (<see cref="MinAcross"/>).
        /// </summary>
        public static float Push(Vector2 flow, Vector2 paddles)
        {
            float speed = flow.magnitude;
            if (speed < MinSpeed || paddles.sqrMagnitude < 1e-6f)
            {
                return 0f;
            }
            float across = Vector2.Dot(flow / speed, paddles.normalized);
            return Mathf.Abs(across) >= MinAcross ? across * speed : 0f;
        }
    }
}
