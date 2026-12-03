using Clube.Core;
using UnityEngine;

namespace Clube.Game
{
    /// <summary>
    /// A water wheel (GL982, the first piece of DV2): a power source that stands only in running river water, its paddles
    /// across the current, and turns while the river flows past it. Drive shaft sections laid in a line from either end of
    /// its axle (its forward) carry the power to machines (<see cref="PowerPart"/>, <see cref="PowerGrid"/>).
    /// </summary>
    /// <remarks>
    /// The river is the generated water map's (<see cref="RiverCurrent"/>); the wheel also needs water in the world at its
    /// paddles, so a river emptied there stops it.
    /// </remarks>
    [RequireComponent(typeof(PowerPart))]
    public class WaterWheel : MonoBehaviour, IPowerSource, IPlacementRule
    {
        [Tooltip("Seconds between looks at the river.")]
        [SerializeField, Min(0.05f)]
        private float checkSeconds = 0.5f;

        [Tooltip("How full of water (0-1) the sample just under the river's surface must be for the paddles to catch it.")]
        [SerializeField, Range(0f, 1f)]
        private float minWater = 0.25f;

        [Tooltip("The current, in metres a second, that turns the wheel at full speed.")]
        [SerializeField, Min(0.1f)]
        private float fullSpeedCurrent = 1f;

        private WorldView world;
        private PowerSpinner spinner;
        private float nextCheck;

        /// <summary>True while the river turns it.</summary>
        public bool IsTurning { get; private set; }

        /// <summary>
        /// Why a wheel can't stand at a place turned that way: not in a running river, or along the current; null when the
        /// current there turns it. <paramref name="push"/> is the current on its paddles (signed), <paramref name="surface"/>
        /// the river's surface height in world-local metres.
        /// </summary>
        public static string Site(WorldView world, Vector3 position, Quaternion rotation, out float push, out float surface)
        {
            push = 0f;
            surface = 0f;
            if (world == null || !(world.Generator is HeightfieldGenerator ground))
            {
                return "A water wheel needs a running river";
            }
            Vector3 local = world.transform.InverseTransformPoint(position);
            if (!RiverCurrent.TryAt(ground.Water, local.x, local.z, out surface, out Vector2 flow))
            {
                return "A water wheel must stand in a running river";
            }
            // The paddles swing across the axle: along the wheel's right.
            Vector3 paddles = world.transform.InverseTransformDirection(rotation * Vector3.right);
            push = RiverCurrent.Push(flow, new Vector2(paddles.x, paddles.z));
            return push == 0f ? "Turn the water wheel across the current (R)" : null;
        }

        string IPlacementRule.Refusal(WorldView view, Vector3 position, Quaternion rotation)
        {
            return Site(view, position, rotation, out _, out _);
        }

        private void Awake()
        {
            spinner = GetComponent<PowerSpinner>();
        }

        private void Update()
        {
            if (Time.time < nextCheck)
            {
                return;
            }
            nextCheck = Time.time + checkSeconds;
            if (world == null)
            {
                world = FindAnyObjectByType<WorldView>();
            }
            bool turning = Site(world, transform.position, transform.rotation, out float push, out float surface) == null
                && Wet(surface);
            if (spinner != null && push != 0f)
            {
                spinner.Drive = Mathf.Clamp(push / fullSpeedCurrent, -1f, 1f);
            }
            if (turning != IsTurning)
            {
                IsTurning = turning;
                PowerGrid.MarkChanged();
            }
        }

        // Water in the world just under the river's surface at the wheel: a river bailed out there doesn't turn it.
        private bool Wet(float surface)
        {
            if (world == null || world.World == null)
            {
                return false;
            }
            Vector3 local = world.transform.InverseTransformPoint(transform.position);
            WorldGrid grid = world.World.Grid;
            Vector3Int sample = grid.WorldToNearestSample(new Vector3(local.x, surface - grid.VoxelSize, local.z));
            return world.World.GetWater(sample) >= minWater;
        }
    }
}
