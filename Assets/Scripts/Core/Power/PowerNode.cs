using UnityEngine;

namespace Clube.Core
{
    /// <summary>What a part of a power network does (GL982, DV2).</summary>
    public enum PowerRole
    {
        /// <summary>Makes power while it turns: a water wheel, later a working animal at a capstan.</summary>
        Source,

        /// <summary>Carries power along its axis to the parts at either end: a drive shaft section.</summary>
        Shaft,

        /// <summary>Uses power from any side a shaft or source meets it: a grind wheel (GL983).</summary>
        Machine,
    }

    /// <summary>
    /// One part of a power network as <see cref="PowerNetwork"/> sees it (GL982): where it stands, which way its axle runs
    /// on the ground, what it does, and for a source whether it turns now. Plain data, so the network is worked out and
    /// tested without the scene.
    /// </summary>
    public struct PowerNode
    {
        /// <summary>The centre of its base, in metres; parts stand on the centres of 1 m build cells.</summary>
        public Vector3 Position;

        /// <summary>Its axle's direction on the ground (x, z), either way along it; unused for a machine.</summary>
        public Vector2 Axis;

        public PowerRole Role;

        /// <summary>A source that turns now; ignored for shafts and machines.</summary>
        public bool Running;

        public PowerNode(PowerRole role, Vector3 position, Vector2 axis, bool running = false)
        {
            Role = role;
            Position = position;
            Axis = axis;
            Running = running;
        }

        /// <summary>A shaft section or source with its axle along a quarter turn of yaw (0: along z).</summary>
        public static Vector2 AxisOfYaw(float yawDegrees)
        {
            float rad = yawDegrees * Mathf.Deg2Rad;
            return new Vector2(Mathf.Sin(rad), Mathf.Cos(rad));
        }
    }
}
